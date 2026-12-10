using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using DiscordTextStudio.Native;
using WpfPoint = System.Windows.Point;

namespace DiscordTextStudio.UI.Mascot3D;

public partial class PaperPlaneFlightWindow : Window
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const int WS_EX_NOACTIVATE = 0x08000000;

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    private readonly TranslateTransform3D _pos = new();
    private readonly AxisAngleRotation3D _yaw = new(new Vector3D(0, 1, 0), 0);
    private readonly AxisAngleRotation3D _pitch = new(new Vector3D(1, 0, 0), 0);
    private readonly AxisAngleRotation3D _roll = new(new Vector3D(0, 0, 1), 0);
    private readonly ScaleTransform3D _scale = new(1, 1, 1);

    private Vector3D _p0, _p1, _p2, _p3;
    private readonly Stopwatch _sw = new();
    private readonly TaskCompletionSource _tcs = new();
    private const double DurationSec = 0.54;

    private PaperPlaneFlightWindow()
    {
        InitializeComponent();

        Left = SystemParameters.VirtualScreenLeft;
        Top = SystemParameters.VirtualScreenTop;
        Width = SystemParameters.VirtualScreenWidth;
        Height = SystemParameters.VirtualScreenHeight;

        var plane = MascotMeshBuilder.BuildStandalonePaperAirplane(0.85);
        var tx = new Transform3DGroup();
        tx.Children.Add(_scale);
        tx.Children.Add(new RotateTransform3D(_roll));
        tx.Children.Add(new RotateTransform3D(_pitch));
        tx.Children.Add(new RotateTransform3D(_yaw));
        tx.Children.Add(_pos);
        plane.Transform = tx;

        PlaneVisual.Content = plane;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        SetWindowLong(hwnd, GWL_EXSTYLE, GetWindowLong(hwnd, GWL_EXSTYLE) | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE);
    }

    public static async Task FlyToDiscordAsync(WpfPoint startScreenDip, IntPtr discordHwnd)
    {
        var flight = new PaperPlaneFlightWindow();
        var dpi = VisualTreeHelper.GetDpi(flight);
        double sx = dpi.DpiScaleX > 0 ? dpi.DpiScaleX : 1.0;
        double sy = dpi.DpiScaleY > 0 ? dpi.DpiScaleY : 1.0;

        WpfPoint endScreenDip = new(startScreenDip.X + 260, startScreenDip.Y - 120);
        if (Win32.GetWindowRect(discordHwnd, out var rect))
        {
            endScreenDip = new WpfPoint(
                ((rect.Left + rect.Right) / 2.0) / sx,
                ((rect.Top + rect.Bottom) / 2.0) / sy);
        }

        flight.StartFlight(startScreenDip, endScreenDip);
        await flight._tcs.Task;
    }

    private Vector3D DipToWorld(WpfPoint dip)
    {
        // Map virtual screen DIPs to 3D world plane at z=0 with PerspectiveCamera(z=12, fov=45)
        double aspect = Width / Math.Max(1.0, Height);
        double halfH = Math.Tan(45.0 * Math.PI / 360.0) * 12.0;
        double halfW = halfH * aspect;

        double nx = ((dip.X - Left) / Math.Max(1.0, Width)) * 2.0 - 1.0;
        double ny = 1.0 - ((dip.Y - Top) / Math.Max(1.0, Height)) * 2.0;

        return new Vector3D(nx * halfW, ny * halfH, 0);
    }

    private void StartFlight(WpfPoint startDip, WpfPoint endDip)
    {
        _p0 = DipToWorld(startDip);
        _p3 = DipToWorld(endDip);

        double arcLift = 2.2;
        _p1 = new Vector3D(
            _p0.X + (_p3.X - _p0.X) * 0.25,
            Math.Max(_p0.Y, _p3.Y) + arcLift,
            1.8);
        _p2 = new Vector3D(
            _p0.X + (_p3.X - _p0.X) * 0.75,
            Math.Max(_p0.Y, _p3.Y) + arcLift * 0.5,
            1.0);

        Show();
        _sw.Start();
        CompositionTarget.Rendering += OnFrame;
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        double u = Math.Clamp(_sw.Elapsed.TotalSeconds / DurationSec, 0.0, 1.0);
        // Smooth ease-in-out cubic
        double t = u < 0.5 ? 4 * u * u * u : 1 - Math.Pow(-2 * u + 2, 3) / 2;

        var pos = EvalBezier(t);
        var nextPos = EvalBezier(Math.Min(1.0, t + 0.02));
        var dir = nextPos - pos;

        _pos.OffsetX = pos.X;
        _pos.OffsetY = pos.Y;
        _pos.OffsetZ = pos.Z;

        if (dir.LengthSquared > 1e-6)
        {
            dir.Normalize();
            _yaw.Angle = Math.Atan2(dir.X, dir.Z) * 180.0 / Math.PI;
            _pitch.Angle = -Math.Asin(Math.Clamp(dir.Y, -1.0, 1.0)) * 180.0 / Math.PI;
        }

        // Stylish bank/roll in mid-air
        _roll.Angle = Math.Sin(t * Math.PI * 2.0) * 28.0;

        double s = t > 0.85 ? 1.0 - (t - 0.85) / 0.15 * 0.45 : (t < 0.15 ? 0.5 + t / 0.15 * 0.5 : 1.0);
        _scale.ScaleX = s;
        _scale.ScaleY = s;
        _scale.ScaleZ = s;

        if (u >= 1.0)
        {
            CompositionTarget.Rendering -= OnFrame;
            Close();
            _tcs.TrySetResult();
        }
    }

    private Vector3D EvalBezier(double t)
    {
        double inv = 1.0 - t;
        return (inv * inv * inv) * _p0
             + (3 * inv * inv * t) * _p1
             + (3 * inv * t * t) * _p2
             + (t * t * t) * _p3;
    }
}
