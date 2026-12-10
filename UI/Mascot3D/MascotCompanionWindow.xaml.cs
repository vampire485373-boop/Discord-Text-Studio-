using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using DiscordTextStudio.Services;
using WpfMouseEventArgs = System.Windows.Input.MouseEventArgs;

namespace DiscordTextStudio.UI.Mascot3D;

public enum MascotAnimState
{
    Idle,
    Wave,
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

    private readonly MascotRig _rig;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private MascotAnimState _state = MascotAnimState.Idle;
    private double _stateStartTime;
    private double _nextBlinkTime = 2.5;
    private double _lastActivityTime;
    private bool _wasDiscordActive;

    private bool _isDragging;
    private System.Windows.Point _dragAnchor;

    public MascotCompanionWindow()
    {
        InitializeComponent();
        _rig = MascotMeshBuilder.BuildVampireChibi();
        MascotVisual.Content = _rig.RootGroup;
        RestorePosition();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        SetWindowLong(hwnd, GWL_EXSTYLE, GetWindowLong(hwnd, GWL_EXSTYLE) | WS_EX_NOACTIVATE);
    }

    public void StartCompanion()
    {
        if (!IsVisible)
        {
            Show();
            CompositionTarget.Rendering += OnFrame;
        }
    }

    public void StopCompanion()
    {
        if (IsVisible)
        {
            CompositionTarget.Rendering -= OnFrame;
            Hide();
        }
    }

    public void TriggerWave()
    {
        _lastActivityTime = _clock.Elapsed.TotalSeconds;
        if (_state is MascotAnimState.Throw or MascotAnimState.Celebrate) return;
        _state = MascotAnimState.Wave;
        _stateStartTime = _clock.Elapsed.TotalSeconds;
    }

    public void TriggerThrowAnimation()
    {
        _lastActivityTime = _clock.Elapsed.TotalSeconds;
        _state = MascotAnimState.Throw;
        _stateStartTime = _clock.Elapsed.TotalSeconds;
    }

    public void TriggerCelebrate()
    {
        _lastActivityTime = _clock.Elapsed.TotalSeconds;
        _state = MascotAnimState.Celebrate;
        _stateStartTime = _clock.Elapsed.TotalSeconds;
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
            Left = work.Right - Width - 18;
            Top = work.Bottom - Height - 8;
        }
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        double t = _clock.Elapsed.TotalSeconds;
        double stateElapsed = t - _stateStartTime;

        // Detect Discord becoming foreground -> friendly wave!
        bool discordNow = DiscordDetector.IsDiscordForeground();
        if (discordNow && !_wasDiscordActive && _state == MascotAnimState.Idle)
        {
            TriggerWave();
        }
        _wasDiscordActive = discordNow;

        // Auto-sleepy after 28s of no interaction
        if (_state == MascotAnimState.Idle && t - _lastActivityTime > 28.0)
        {
            _state = MascotAnimState.Sleepy;
            _stateStartTime = t;
        }

        // Base idle breathing + swaying twintails & bat wings
        double floatY = Math.Sin(t * 2.3) * 0.045;
        double sway = Math.Sin(t * 1.4) * 2.5;
        double tailSway = Math.Sin(t * 2.3 - 0.6) * 7.5;
        double wingFlap = Math.Sin(t * 3.1) * 9.0;

        _rig.RootTranslate.OffsetX = 0;
        _rig.RootTranslate.OffsetY = floatY;
        _rig.RootTranslate.OffsetZ = 0;
        _rig.RootYaw.Angle = Math.Sin(t * 0.85) * 6.0;
        _rig.RootTilt.Angle = sway * 0.4;

        _rig.HeadNod.Angle = Math.Sin(t * 1.8) * 3.0;
        _rig.HeadTurn.Angle = Math.Sin(t * 0.7) * 5.0;
        _rig.HeadTilt.Angle = Math.Sin(t * 1.1) * 3.5;

        _rig.LeftTailSwing.Angle = -14 + tailSway;
        _rig.RightTailSwing.Angle = 14 - tailSway;
        _rig.LeftWingFlap.Angle = 22 + wingFlap;
        _rig.RightWingFlap.Angle = -22 - wingFlap;

        _rig.LeftArmPitch.Angle = Math.Sin(t * 2.1) * 5.0;
        _rig.LeftArmRoll.Angle = 18 + Math.Sin(t * 1.9) * 3.0;
        _rig.RightArmPitch.Angle = -Math.Sin(t * 2.1) * 5.0;
        _rig.RightArmRoll.Angle = -18 - Math.Sin(t * 1.9) * 3.0;
        _rig.LeftLegPitch.Angle = Math.Sin(t * 2.3) * 4.0;
        _rig.RightLegPitch.Angle = -Math.Sin(t * 2.3) * 4.0;
        SetPlaneScale(0);

        // State overrides
        switch (_state)
        {
            case MascotAnimState.Wave:
                _rig.RightArmRoll.Angle = -135 + Math.Sin(stateElapsed * 12.0) * 18.0;
                _rig.RightArmPitch.Angle = -15;
                _rig.HeadTilt.Angle = -8;
                if (stateElapsed > 1.7) _state = MascotAnimState.Idle;
                break;

            case MascotAnimState.Sleepy:
                _rig.RootTranslate.OffsetY = Math.Sin(t * 1.1) * 0.02;
                _rig.HeadNod.Angle = 12 + Math.Sin(t * 1.1) * 4.0;
                _rig.HeadTilt.Angle = 10;
                _rig.LeftEyeScale.ScaleY = 0.14;
                _rig.RightEyeScale.ScaleY = 0.14;
                if (discordNow) TriggerWave();
                return;

            case MascotAnimState.Throw:
                if (stateElapsed < 0.25)
                {
                    // Wind up holding crimson 3D paper airplane
                    double p = stateElapsed / 0.25;
                    SetPlaneScale(p);
                    _rig.RightArmPitch.Angle = 35 * p;
                    _rig.RightArmRoll.Angle = -55 * p;
                    _rig.RootYaw.Angle = -20 * p;
                }
                else if (stateElapsed < 0.55)
                {
                    // Throw forward!
                    double p = (stateElapsed - 0.25) / 0.30;
                    SetPlaneScale(1.0 - p);
                    _rig.RightArmPitch.Angle = 35 - 115 * p;
                    _rig.RightArmRoll.Angle = -55 + 35 * p;
                    _rig.RootYaw.Angle = -20 + 35 * p;
                    _rig.RootTranslate.OffsetY = Math.Sin(p * Math.PI) * 0.14;
                }
                else
                {
                    TriggerCelebrate();
                }
                break;

            case MascotAnimState.Celebrate:
                double jump = Math.Abs(Math.Sin(stateElapsed * 7.5)) * 0.22;
                _rig.RootTranslate.OffsetY = jump;
                _rig.LeftArmRoll.Angle = 125 + Math.Sin(stateElapsed * 14) * 15;
                _rig.RightArmRoll.Angle = -125 - Math.Sin(stateElapsed * 14) * 15;
                _rig.LeftEyeScale.ScaleY = 0.32;
                _rig.RightEyeScale.ScaleY = 0.32;
                if (stateElapsed > 1.35) _state = MascotAnimState.Idle;
                return;
        }

        // Natural blinking every ~3.4s
        if (t >= _nextBlinkTime)
        {
            double blinkPhase = t - _nextBlinkTime;
            if (blinkPhase < 0.14)
            {
                double eyeY = 1.0 - Math.Sin(blinkPhase / 0.14 * Math.PI) * 0.9;
                _rig.LeftEyeScale.ScaleY = eyeY;
                _rig.RightEyeScale.ScaleY = eyeY;
            }
            else
            {
                _rig.LeftEyeScale.ScaleY = 1.0;
                _rig.RightEyeScale.ScaleY = 1.0;
                _nextBlinkTime = t + 2.6 + (t % 2.1);
            }
        }
        else
        {
            _rig.LeftEyeScale.ScaleY = 1.0;
            _rig.RightEyeScale.ScaleY = 1.0;
        }
    }

    private void SetPlaneScale(double s)
    {
        _rig.HeldPlaneScale.ScaleX = s;
        _rig.HeldPlaneScale.ScaleY = s;
        _rig.HeldPlaneScale.ScaleZ = s;
    }

    private void OnMouseLeftDown(object sender, MouseButtonEventArgs e)
    {
        _isDragging = true;
        _dragAnchor = e.GetPosition(this);
        ((UIElement)sender).CaptureMouse();
        _lastActivityTime = _clock.Elapsed.TotalSeconds;
        if (_state == MascotAnimState.Sleepy) _state = MascotAnimState.Idle;
    }

    private void OnMouseMove(object sender, WpfMouseEventArgs e)
    {
        if (!_isDragging) return;
        var pos = e.GetPosition(this);
        Left += pos.X - _dragAnchor.X;
        Top += pos.Y - _dragAnchor.Y;
    }

    private void OnMouseLeftUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDragging) return;
        _isDragging = false;
        ((UIElement)sender).ReleaseMouseCapture();

        var work = SystemParameters.WorkArea;
        Left = Math.Clamp(Left, work.Left, work.Right - Width);
        Top = Math.Clamp(Top, work.Top, work.Bottom - Height);

        SettingsService.Current.MascotLeft = Left;
        SettingsService.Current.MascotTop = Top;
        SettingsService.Save();

        TriggerWave();
    }
}
