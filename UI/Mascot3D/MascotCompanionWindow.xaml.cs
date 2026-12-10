using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using DiscordTextStudio.Services;
using WpfMouseEventArgs = System.Windows.Input.MouseEventArgs;

namespace DiscordTextStudio.UI.Mascot3D;

public enum MascotAnimState
{
    Idle,
    Wave,
    HeadPat,
    Dance,
    Sleepy,
    Throw,
    Celebrate
}

public partial class MascotCompanionWindow : Window
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_NOACTIVATE = 0x08000000;

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    private sealed class BatInstance
    {
        public TranslateTransform3D Pos { get; init; } = new();
        public AxisAngleRotation3D Yaw { get; init; } = new(new Vector3D(0, 1, 0), 0);
        public AxisAngleRotation3D LeftWing { get; init; } = new();
        public AxisAngleRotation3D RightWing { get; init; } = new();
        public double Phase { get; init; }
        public double RadiusX { get; init; }
        public double RadiusZ { get; init; }
        public double BaseY { get; init; }
        public double Speed { get; init; }
    }

    private static readonly string[] HeadPatLines =
    [
        "Мм~ не гладь по голове... ♡",
        "Я вообще-то грозный вампир! >.<",
        "Ушки чувствительные, аккуратнее~",
        "Ладно, ещё чуть-чуть можно ♡"
    ];

    private static readonly string[] PokeLines =
    [
        "Выдели текст в Discord — сразу оформлю!",
        "Нажми ПКМ по мне, чтобы открыть меню ✦",
        "Готова отправить самолётик прямо в чат!",
        "Могу поставить любой свой спрайт по ПКМ~"
    ];

    private readonly List<BatInstance> _bats = [];
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly Action _openStudioCallback;
    private readonly Action<bool> _visibilityChangedCallback;

    private MascotAnimState _state = MascotAnimState.Idle;
    private double _stateStartTime;
    private double _lastActivityTime;
    private bool _wasDiscordActive;
    private int _lineIndex;

    private bool _isDragging;
    private bool _movedDuringDrag;
    private System.Windows.Point _dragAnchor;
    private bool _isHovered;
    private double _hoverNormX;
    private double _hoverNormY;

    private CancellationTokenSource? _bubbleCts;

    public MascotCompanionWindow(Action? openStudioCallback = null, Action<bool>? visibilityChangedCallback = null)
    {
        _openStudioCallback = openStudioCallback ?? (() => { });
        _visibilityChangedCallback = visibilityChangedCallback ?? (_ => { });

        InitializeComponent();
        LoadMascotSprite();
        BuildOrbitingBats();
        RestorePosition();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        SetWindowLong(hwnd, GWL_EXSTYLE, GetWindowLong(hwnd, GWL_EXSTYLE) | WS_EX_NOACTIVATE);
    }

    private void LoadMascotSprite()
    {
        try
        {
            var custom = SettingsService.Current.CustomMascotPath;
            if (!string.IsNullOrWhiteSpace(custom) && File.Exists(custom))
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.UriSource = new Uri(custom, UriKind.Absolute);
                bmp.EndInit();
                bmp.Freeze();
                MascotSpriteImage.Source = bmp;
                return;
            }

            var embedded = new BitmapImage(new Uri("pack://application:,,,/assets/vampire_mascot.png", UriKind.Absolute));
            embedded.Freeze();
            MascotSpriteImage.Source = embedded;
        }
        catch
        {
            // Keep empty safely if resource missing
        }
    }

    private void BuildOrbitingBats()
    {
        var batGroup = new Model3DGroup();
        (double phase, double rx, double rz, double y, double speed)[] configs =
        [
            (0.0, 0.92, 0.42, 0.55, 1.35),
            (2.2, 0.85, 0.36, -0.15, -1.55),
            (4.3, 0.78, 0.45, 0.25, 1.15)
        ];

        foreach (var cfg in configs)
        {
            var (group, lw, rw) = MascotMeshBuilder.BuildShadowBat(0.24);
            var pos = new TranslateTransform3D();
            var yaw = new AxisAngleRotation3D(new Vector3D(0, 1, 0), 0);
            group.Transform = new Transform3DGroup
            {
                Children = { new RotateTransform3D(yaw), pos }
            };
            batGroup.Children.Add(group);

            _bats.Add(new BatInstance
            {
                Pos = pos,
                Yaw = yaw,
                LeftWing = lw,
                RightWing = rw,
                Phase = cfg.phase,
                RadiusX = cfg.rx,
                RadiusZ = cfg.rz,
                BaseY = cfg.y,
                Speed = cfg.speed
            });
        }

        Bats3DVisual.Content = batGroup;
    }

    public void StartCompanion()
    {
        if (!IsVisible)
        {
            _lastActivityTime = _clock.Elapsed.TotalSeconds;
            Show();
            CompositionTarget.Rendering += OnFrame;
            Say("Я здесь~ Готова к оформлению!");
        }
    }

    public void StopCompanion()
    {
        if (IsVisible)
        {
            CompositionTarget.Rendering -= OnFrame;
            _bubbleCts?.Cancel();
            Hide();
        }
    }

    public void TriggerWave(string? line = null)
    {
        _lastActivityTime = _clock.Elapsed.TotalSeconds;
        if (_state is MascotAnimState.Throw or MascotAnimState.Celebrate) return;
        _state = MascotAnimState.Wave;
        _stateStartTime = _clock.Elapsed.TotalSeconds;
        if (!string.IsNullOrEmpty(line)) Say(line);
    }

    public void TriggerThrowAnimation()
    {
        _lastActivityTime = _clock.Elapsed.TotalSeconds;
        _state = MascotAnimState.Throw;
        _stateStartTime = _clock.Elapsed.TotalSeconds;
        Say("Самолётик полетел в Discord! ✦");
    }

    public void TriggerCelebrate()
    {
        _lastActivityTime = _clock.Elapsed.TotalSeconds;
        _state = MascotAnimState.Celebrate;
        _stateStartTime = _clock.Elapsed.TotalSeconds;
        ShowReaction("✦", "#E11D48");
    }

    private void RestorePosition()
    {
        var work = SystemParameters.WorkArea;
        if (!double.IsNaN(SettingsService.Current.MascotLeft) &&
            !double.IsNaN(SettingsService.Current.MascotTop))
        {
            Left = Math.Clamp(SettingsService.Current.MascotLeft, work.Left, work.Right - Width);
            Top = Math.Clamp(SettingsService.Current.MascotTop, work.Top, work.Bottom - Height);
        }
        else
        {
            Left = work.Right - Width - 16;
            Top = work.Bottom - Height - 6;
        }
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        double t = _clock.Elapsed.TotalSeconds;
        double stateElapsed = t - _stateStartTime;

        bool discordNow = DiscordDetector.IsDiscordForeground();
        if (discordNow && !_wasDiscordActive && _state is MascotAnimState.Idle or MascotAnimState.Sleepy)
        {
            TriggerWave("Discord открыт — выделяй текст!");
        }
        _wasDiscordActive = discordNow;

        if (_state == MascotAnimState.Idle && t - _lastActivityTime > 32.0)
        {
            _state = MascotAnimState.Sleepy;
            _stateStartTime = t;
            Say("Zzz...");
        }

        // Orbiting 3D Shadow Bats
        double batBoost = _state is MascotAnimState.Throw or MascotAnimState.Celebrate or MascotAnimState.Dance ? 2.2 : 1.0;
        foreach (var bat in _bats)
        {
            double ang = t * bat.Speed * batBoost + bat.Phase;
            bat.Pos.OffsetX = Math.Cos(ang) * bat.RadiusX;
            bat.Pos.OffsetZ = Math.Sin(ang) * bat.RadiusZ;
            bat.Pos.OffsetY = bat.BaseY + Math.Sin(t * 2.8 + bat.Phase) * 0.08;
            bat.Yaw.Angle = -ang * 180.0 / Math.PI;
            double flap = Math.Sin(t * 14.0 * batBoost + bat.Phase) * 38.0;
            bat.LeftWing.Angle = 20 + flap;
            bat.RightWing.Angle = -20 - flap;
        }

        // Live2D-style 2.5D breathing, floating & mouse parallax
        double floatY = Math.Sin(t * 2.1) * 0.045;
        double breatheY = 1.0 + Math.Sin(t * 2.6) * 0.018;
        double breatheX = 1.0 - Math.Sin(t * 2.6) * 0.010;
        double baseYaw = Math.Sin(t * 0.9) * 5.5 + (_isHovered ? _hoverNormX * 14.0 : 0);
        double basePitch = _isHovered ? -_hoverNormY * 10.0 : Math.Sin(t * 1.3) * 2.0;
        double baseRoll = Math.Sin(t * 1.1) * 2.2;

        CharTranslate.OffsetX = 0;
        CharTranslate.OffsetY = floatY;
        CharTranslate.OffsetZ = 0;
        CharScale.ScaleX = breatheX;
        CharScale.ScaleY = breatheY;
        CharScale.ScaleZ = 1.0;
        CharYaw.Angle = baseYaw;
        CharPitch.Angle = basePitch;
        CharRoll.Angle = baseRoll;

        switch (_state)
        {
            case MascotAnimState.Wave:
                CharRoll.Angle = Math.Sin(stateElapsed * 8.0) * 7.5;
                CharTranslate.OffsetY = floatY + Math.Abs(Math.Sin(stateElapsed * 4.5)) * 0.06;
                if (stateElapsed > 1.5) _state = MascotAnimState.Idle;
                break;

            case MascotAnimState.HeadPat:
                double squish = Math.Sin(stateElapsed * 14.0) * Math.Exp(-stateElapsed * 2.8) * 0.07;
                CharScale.ScaleY = 1.0 - squish;
                CharScale.ScaleX = 1.0 + squish * 0.6;
                CharRoll.Angle = Math.Sin(stateElapsed * 10.0) * 6.0;
                if (stateElapsed > 1.2) _state = MascotAnimState.Idle;
                break;

            case MascotAnimState.Dance:
                CharYaw.Angle = Math.Sin(stateElapsed * 5.0) * 22.0;
                CharRoll.Angle = Math.Sin(stateElapsed * 5.0) * 9.0;
                CharTranslate.OffsetY = Math.Abs(Math.Sin(stateElapsed * 6.5)) * 0.14;
                if (stateElapsed > 2.0) _state = MascotAnimState.Idle;
                break;

            case MascotAnimState.Sleepy:
                CharTranslate.OffsetY = Math.Sin(t * 1.0) * 0.02;
                CharRoll.Angle = 5.5 + Math.Sin(t * 0.9) * 2.5;
                CharPitch.Angle = 7.0;
                CharScale.ScaleY = 1.0 + Math.Sin(t * 1.4) * 0.012;
                break;

            case MascotAnimState.Throw:
                if (stateElapsed < 0.22)
                {
                    double p = stateElapsed / 0.22;
                    CharYaw.Angle = -24 * p;
                    CharRoll.Angle = 10 * p;
                }
                else if (stateElapsed < 0.55)
                {
                    double p = (stateElapsed - 0.22) / 0.33;
                    CharYaw.Angle = -24 + 48 * p;
                    CharRoll.Angle = 10 - 20 * p;
                    CharTranslate.OffsetY = Math.Sin(p * Math.PI) * 0.14;
                }
                else
                {
                    TriggerCelebrate();
                }
                break;

            case MascotAnimState.Celebrate:
                CharTranslate.OffsetY = Math.Abs(Math.Sin(stateElapsed * 8.0)) * 0.18;
                CharRoll.Angle = Math.Sin(stateElapsed * 12.0) * 8.0;
                if (stateElapsed > 1.3) _state = MascotAnimState.Idle;
                break;
        }
    }

    private async void Say(string text)
    {
        _bubbleCts?.Cancel();
        var cts = new CancellationTokenSource();
        _bubbleCts = cts;

        try
        {
            SpeechText.Text = text;
            SpeechBubble.Visibility = Visibility.Visible;
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            SpeechBubble.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)) { EasingFunction = ease });
            BubbleSlide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(8, 0, TimeSpan.FromMilliseconds(170)) { EasingFunction = ease });

            await Task.Delay(3000, cts.Token);
            SpeechBubble.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(260)));
            await Task.Delay(270, cts.Token);
            SpeechBubble.Visibility = Visibility.Collapsed;
        }
        catch (TaskCanceledException)
        {
            // Replaced by newer bubble
        }
    }

    private async void ShowReaction(string glyph, string colorHex)
    {
        try
        {
            ReactionGlyph.Text = glyph;
            ReactionGlyph.Foreground = new SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(colorHex));
            ReactionGlyph.Visibility = Visibility.Visible;
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            ReactionGlyph.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(850)));
            ReactionSlide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, -34, TimeSpan.FromMilliseconds(850)) { EasingFunction = ease });
            await Task.Delay(860);
            ReactionGlyph.Visibility = Visibility.Collapsed;
        }
        catch { }
    }

    private void OnMouseEnterStage(object sender, WpfMouseEventArgs e) => _isHovered = true;
    private void OnMouseLeaveStage(object sender, WpfMouseEventArgs e)
    {
        _isHovered = false;
        _hoverNormX = 0;
        _hoverNormY = 0;
    }

    private void OnMouseLeftDown(object sender, MouseButtonEventArgs e)
    {
        _isDragging = true;
        _movedDuringDrag = false;
        _dragAnchor = e.GetPosition(this);
        ((UIElement)sender).CaptureMouse();
        _lastActivityTime = _clock.Elapsed.TotalSeconds;
        if (_state == MascotAnimState.Sleepy) _state = MascotAnimState.Idle;
    }

    private void OnMouseMove(object sender, WpfMouseEventArgs e)
    {
        var pos = e.GetPosition(this);
        _hoverNormX = Math.Clamp((pos.X / Width) * 2.0 - 1.0, -1.0, 1.0);
        _hoverNormY = Math.Clamp((pos.Y / Height) * 2.0 - 1.0, -1.0, 1.0);

        if (!_isDragging) return;
        if (Math.Abs(pos.X - _dragAnchor.X) > 4 || Math.Abs(pos.Y - _dragAnchor.Y) > 4)
            _movedDuringDrag = true;

        Left += pos.X - _dragAnchor.X;
        Top += pos.Y - _dragAnchor.Y;
    }

    private void OnMouseLeftUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDragging) return;
        _isDragging = false;
        ((UIElement)sender).ReleaseMouseCapture();

        if (_movedDuringDrag)
        {
            var work = SystemParameters.WorkArea;
            Left = Math.Clamp(Left, work.Left, work.Right - Width);
            Top = Math.Clamp(Top, work.Top, work.Bottom - Height);
            SettingsService.Current.MascotLeft = Left;
            SettingsService.Current.MascotTop = Top;
            SettingsService.Save();
            return;
        }

        // Click reaction based on hit zone (head-pat vs body poke)
        var clickPos = e.GetPosition((UIElement)sender);
        double relY = clickPos.Y / Math.Max(1.0, ((FrameworkElement)sender).ActualHeight);
        _lastActivityTime = _clock.Elapsed.TotalSeconds;

        if (relY < 0.44)
        {
            _state = MascotAnimState.HeadPat;
            _stateStartTime = _clock.Elapsed.TotalSeconds;
            Say(HeadPatLines[_lineIndex++ % HeadPatLines.Length]);
            ShowReaction("♡", "#FB7185");
        }
        else
        {
            _state = MascotAnimState.Dance;
            _stateStartTime = _clock.Elapsed.TotalSeconds;
            Say(PokeLines[_lineIndex++ % PokeLines.Length]);
            ShowReaction("✦", "#A5B4FC");
        }
    }

    private void OnMenuOpenStudio(object sender, RoutedEventArgs e) => _openStudioCallback();

    private void OnMenuDance(object sender, RoutedEventArgs e)
    {
        _lastActivityTime = _clock.Elapsed.TotalSeconds;
        _state = MascotAnimState.Dance;
        _stateStartTime = _clock.Elapsed.TotalSeconds;
        ShowReaction("✦", "#E11D48");
    }

    private void OnMenuSleepToggle(object sender, RoutedEventArgs e)
    {
        if (_state == MascotAnimState.Sleepy)
        {
            _state = MascotAnimState.Wave;
            _stateStartTime = _clock.Elapsed.TotalSeconds;
            _lastActivityTime = _clock.Elapsed.TotalSeconds;
            Say("Проснулась! ✦");
        }
        else
        {
            _state = MascotAnimState.Sleepy;
            _stateStartTime = _clock.Elapsed.TotalSeconds;
            Say("Zzz...");
        }
    }

    private void OnMenuPickSprite(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Выбери PNG-спрайт маскота (с прозрачным фоном)",
            Filter = "Изображения PNG/WebP|*.png;*.webp;*.jpg"
        };
        if (dlg.ShowDialog() == true)
        {
            SettingsService.Current.CustomMascotPath = dlg.FileName;
            SettingsService.Save();
            LoadMascotSprite();
            Say("Новый облик применён! ✦");
        }
    }

    private void OnMenuResetSprite(object sender, RoutedEventArgs e)
    {
        SettingsService.Current.CustomMascotPath = string.Empty;
        SettingsService.Save();
        LoadMascotSprite();
        Say("Вернула оригинальный облик!");
    }

    private void OnMenuHide(object sender, RoutedEventArgs e)
    {
        SettingsService.Current.EnableMascotCompanion = false;
        SettingsService.Save();
        StopCompanion();
        _visibilityChangedCallback(false);
    }
}
