using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using DiscordTextStudio.Native;
using DiscordTextStudio.Services;
using WpfMouseEventArgs = System.Windows.Input.MouseEventArgs;
using WpfSize = System.Windows.Size;

namespace DiscordTextStudio.UI;

public partial class FloatingToolbarWindow : Window
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_NOACTIVATE = 0x08000000;

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    private IntPtr _targetDiscordHwnd;
    private readonly Action<string?> _openStudioCallback;
    private readonly DispatcherTimer _focusGuardTimer;
    private readonly DispatcherTimer _idleTimer;
    private double _cachedScaleX = 1.0;
    private double _cachedScaleY = 1.0;

    public FloatingToolbarWindow(Action<string?> openStudioCallback)
    {
        _openStudioCallback = openStudioCallback;
        InitializeComponent();
        new WindowInteropHelper(this).EnsureHandle();

        _focusGuardTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        _focusGuardTimer.Tick += (_, _) =>
        {
            if (IsVisible && !DiscordDetector.IsDiscordForeground())
            {
                HideToolbar();
            }
        };

        _idleTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5.5) };
        _idleTimer.Tick += (_, _) =>
        {
            if (IsVisible && !IsMouseOver)
            {
                HideToolbar();
            }
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        var exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
        SetWindowLong(hwnd, GWL_EXSTYLE, exStyle | WS_EX_NOACTIVATE);
    }

    public void ShowAtCursor(IntPtr discordHwnd, double screenX, double screenY)
    {
        _targetDiscordHwnd = discordHwnd;
        AnsiBar.Visibility = Visibility.Collapsed;
        StyleBar.Visibility = Visibility.Collapsed;
        TemplateBar.Visibility = Visibility.Collapsed;

        var dpi = VisualTreeHelper.GetDpi(this);
        double scaleX = dpi.DpiScaleX > 0 ? dpi.DpiScaleX : 1.0;
        double scaleY = dpi.DpiScaleY > 0 ? dpi.DpiScaleY : 1.0;
        _cachedScaleX = scaleX;
        _cachedScaleY = scaleY;

        double dipX = screenX / scaleX;
        double dipY = screenY / scaleY;

        Measure(new WpfSize(double.PositiveInfinity, double.PositiveInfinity));
        double width = DesiredSize.Width > 0 ? DesiredSize.Width : 640;
        double height = DesiredSize.Height > 0 ? DesiredSize.Height : 60;

        var screen = Win32.GetWorkingAreaFromPoint((int)screenX, (int)screenY);
        double workLeft = screen.Left / scaleX;
        double workTop = screen.Top / scaleY;
        double workRight = screen.Right / scaleX;
        double workBottom = screen.Bottom / scaleY;

        double left = Math.Clamp(dipX - width / 2.0, workLeft + 6, Math.Max(workLeft + 6, workRight - width - 6));
        double top = dipY - height - 12;
        if (top < workTop + 6)
            top = Math.Min(dipY + 18, workBottom - height - 6);

        Left = left;
        Top = top;
        Opacity = 0;
        RootSlideTransform.Y = 10;
        Show();

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(150)) { EasingFunction = ease });
        RootSlideTransform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(10, 0, TimeSpan.FromMilliseconds(160)) { EasingFunction = ease });

        _focusGuardTimer.Start();
        _idleTimer.Stop();
        _idleTimer.Start();
    }

    public void HideToolbar()
    {
        _focusGuardTimer.Stop();
        _idleTimer.Stop();
        AnsiBar.Visibility = Visibility.Collapsed;
        StyleBar.Visibility = Visibility.Collapsed;
        TemplateBar.Visibility = Visibility.Collapsed;
        Hide();
    }

    public bool IsPointInside(int screenX, int screenY)
    {
        if (!IsVisible) return false;
        double x = screenX / _cachedScaleX;
        double y = screenY / _cachedScaleY;

        return x >= Left && x <= Left + ActualWidth && y >= Top && y <= Top + ActualHeight;
    }

    private void OnToolbarMouseEnter(object sender, WpfMouseEventArgs e)
    {
        _idleTimer.Stop();
    }

    private void OnToolbarMouseLeave(object sender, WpfMouseEventArgs e)
    {
        if (IsVisible)
        {
            _idleTimer.Stop();
            _idleTimer.Start();
        }
    }

    private void ReclampVertical()
    {
        UpdateLayout();
        var dpi = VisualTreeHelper.GetDpi(this);
        double scaleY = dpi.DpiScaleY > 0 ? dpi.DpiScaleY : 1.0;
        double scaleX = dpi.DpiScaleX > 0 ? dpi.DpiScaleX : 1.0;
        var screen = Win32.GetWorkingAreaFromPoint((int)(Left * scaleX), (int)(Top * scaleY));
        double workBottom = screen.Bottom / scaleY;
        if (Top + ActualHeight > workBottom - 6)
        {
            Top = Math.Max(screen.Top / scaleY + 6, workBottom - ActualHeight - 6);
        }
    }

    private async void OnFormatClick(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button btn || btn.Tag is not string tag) return;
        if (!Enum.TryParse<FormatAction>(tag, out var action)) return;

        HideToolbar();
        await ClipboardFormatter.TransformSelectionInDiscordAsync(
            _targetDiscordHwnd,
            (text, clip) => DiscordMarkdown.Apply(text, action, clip),
            SettingsService.Current.RestoreClipboard);
    }

    private void OnToggleAnsiBar(object sender, RoutedEventArgs e)
    {
        StyleBar.Visibility = Visibility.Collapsed;
        TemplateBar.Visibility = Visibility.Collapsed;
        bool open = AnsiBar.Visibility != Visibility.Visible;
        AnsiBar.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        if (open) AnimateSubBar(AnsiBar, AnsiBarSlide);
        ReclampVertical();
    }

    private void OnToggleStyleBar(object sender, RoutedEventArgs e)
    {
        AnsiBar.Visibility = Visibility.Collapsed;
        TemplateBar.Visibility = Visibility.Collapsed;
        bool open = StyleBar.Visibility != Visibility.Visible;
        StyleBar.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        if (open) AnimateSubBar(StyleBar, StyleBarSlide);
        ReclampVertical();
    }

    private void OnToggleTemplateBar(object sender, RoutedEventArgs e)
    {
        AnsiBar.Visibility = Visibility.Collapsed;
        StyleBar.Visibility = Visibility.Collapsed;
        bool open = TemplateBar.Visibility != Visibility.Visible;
        if (open)
        {
            PopulateTemplateBar();
            TemplateBar.Visibility = Visibility.Visible;
            AnimateSubBar(TemplateBar, TemplateBarSlide);
        }
        else
        {
            TemplateBar.Visibility = Visibility.Collapsed;
        }
        ReclampVertical();
    }

    private void PopulateTemplateBar()
    {
        TemplateBarItems.Children.Clear();
        var templates = SettingsService.Current.CustomTemplates;
        if (templates.Count == 0)
        {
            TemplateBarItems.Children.Add(new System.Windows.Controls.TextBlock
            {
                Text = "Нет своих шаблонов (создай в Студии)",
                Foreground = System.Windows.Media.Brushes.Gray,
                FontSize = 11,
                Margin = new Thickness(4, 2, 4, 2)
            });
            return;
        }

        var style = (Style)FindResource("PillBtn");
        foreach (var tpl in templates.Take(8))
        {
            var captured = tpl;
            var btn = new System.Windows.Controls.Button
            {
                Style = style,
                Content = captured.Name,
                FontSize = 11,
                ToolTip = "Обернуть выделенный текст в шаблон"
            };
            btn.Click += async (_, _) =>
            {
                HideToolbar();
                await ClipboardFormatter.TransformSelectionInDiscordAsync(
                    _targetDiscordHwnd,
                    text => DiscordMarkdown.ApplyTemplate(captured.Content, string.IsNullOrEmpty(text) ? "текст" : text),
                    SettingsService.Current.RestoreClipboard);
            };
            TemplateBarItems.Children.Add(btn);
        }
    }

    private static void AnimateSubBar(UIElement bar, TranslateTransform slide)
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        bar.Opacity = 0;
        bar.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(130)) { EasingFunction = ease });
        slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-6, 0, TimeSpan.FromMilliseconds(140)) { EasingFunction = ease });
    }

    private async void OnAnsiColorClick(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button btn || btn.Tag is not string tag) return;
        if (!Enum.TryParse<AnsiColor>(tag, out var color)) return;

        HideToolbar();
        await ClipboardFormatter.TransformSelectionInDiscordAsync(
            _targetDiscordHwnd,
            text => DiscordMarkdown.WrapAnsi(string.IsNullOrEmpty(text) ? "текст" : text, color, bold: true),
            SettingsService.Current.RestoreClipboard);
    }

    private async void OnAnsiBgClick(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button btn || btn.Tag is not string tag) return;
        if (!Enum.TryParse<AnsiBgColor>(tag, out var bg)) return;

        HideToolbar();
        await ClipboardFormatter.TransformSelectionInDiscordAsync(
            _targetDiscordHwnd,
            text => DiscordMarkdown.WrapAnsi(string.IsNullOrEmpty(text) ? "текст" : text, AnsiColor.White, bg: bg, bold: true),
            SettingsService.Current.RestoreClipboard);
    }

    private async void OnAnsiRainbowClick(object sender, RoutedEventArgs e)
    {
        HideToolbar();
        await ClipboardFormatter.TransformSelectionInDiscordAsync(
            _targetDiscordHwnd,
            text =>
            {
                var clean = string.IsNullOrEmpty(text) ? "радужный текст" : text;
                bool byWord = clean.Count(c => !char.IsWhiteSpace(c)) > 150;
                return DiscordMarkdown.WrapAnsiRainbow(clean, AnsiRainbowPalette.Rainbow, byWord: byWord, bold: true);
            },
            SettingsService.Current.RestoreClipboard);
    }

    private async void OnRainbowGifClick(object sender, RoutedEventArgs e)
    {
        var hwnd = _targetDiscordHwnd;
        HideToolbar();
        string captured = await ClipboardFormatter.CaptureSelectionFromDiscordAsync(
            hwnd,
            SettingsService.Current.RestoreClipboard);
        var path = RainbowGifService.GenerateRainbowGifToTempFile(
            string.IsNullOrWhiteSpace(captured) ? "Discord Text Studio" : captured,
            AnsiRainbowPalette.Rainbow,
            neonCard: false,
            fast: false);
        await ClipboardFormatter.PasteFileIntoDiscordAsync(hwnd, path);
    }

    private async void OnUnicodeStyleClick(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button btn || btn.Tag is not string tag) return;
        if (!Enum.TryParse<UnicodeTextStyle>(tag, out var style)) return;

        HideToolbar();
        await ClipboardFormatter.TransformSelectionInDiscordAsync(
            _targetDiscordHwnd,
            text => DiscordMarkdown.ApplyUnicodeStyle(text, style),
            SettingsService.Current.RestoreClipboard);
    }

    private async void OnInsertTimestamp(object sender, RoutedEventArgs e)
    {
        HideToolbar();
        var ts = DiscordMarkdown.FormatTimestamp(DateTimeOffset.Now, "R");
        await ClipboardFormatter.PasteTextIntoDiscordAsync(_targetDiscordHwnd, ts);
    }

    private async void OnOpenStudio(object sender, RoutedEventArgs e)
    {
        var hwnd = _targetDiscordHwnd;
        HideToolbar();
        string captured = await ClipboardFormatter.CaptureSelectionFromDiscordAsync(
            hwnd,
            SettingsService.Current.RestoreClipboard);
        _openStudioCallback(string.IsNullOrWhiteSpace(captured) ? null : captured);
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        HideToolbar();
    }
}
