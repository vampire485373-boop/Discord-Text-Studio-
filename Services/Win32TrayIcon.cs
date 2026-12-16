using System.Runtime.InteropServices;
using System.Windows.Interop;
using DiscordTextStudio.Native;

namespace DiscordTextStudio.Services;

public sealed class Win32TrayIcon : IDisposable
{
    private const int WM_USER = 0x0400;
    private const int WM_TRAYICON = WM_USER + 101;
    private const int WM_LBUTTONUP = 0x0202;
    private const int WM_LBUTTONDBLCLK = 0x0203;
    private const int WM_RBUTTONUP = 0x0205;

    private const uint NIM_ADD = 0x00000000;
    private const uint NIM_MODIFY = 0x00000001;
    private const uint NIM_DELETE = 0x00000002;
    private const uint NIM_SETVERSION = 0x00000004;

    private const uint NIF_MESSAGE = 0x00000001;
    private const uint NIF_ICON = 0x00000002;
    private const uint NIF_TIP = 0x00000004;
    private const uint NIF_INFO = 0x00000010;
    private const uint NIIF_INFO = 0x00000001;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATA
    {
        public uint cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szTip;
        public uint dwState;
        public uint dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string szInfo;
        public uint uVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string szInfoTitle;
        public uint dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Shell_NotifyIcon(uint dwMessage, ref NOTIFYICONDATA lpData);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string lpString);

    private readonly HwndSource _hwndSource;
    private readonly IntPtr _hIcon;
    private readonly uint _taskbarCreatedMsg;
    private string _tooltip;
    private bool _added;
    private bool _disposed;

    public event Action<bool>? TrayClicked; // true = right click, false = left click
    public event Action? TrayDoubleClicked;

    public Win32TrayIcon(IntPtr hIcon, string tooltip)
    {
        _hIcon = hIcon;
        _tooltip = tooltip.Length > 127 ? tooltip[..127] : tooltip;
        _taskbarCreatedMsg = RegisterWindowMessage("TaskbarCreated");

        var parameters = new HwndSourceParameters("DiscordTextStudioTrayHost")
        {
            Width = 0,
            Height = 0,
            PositionX = 0,
            PositionY = 0,
            WindowStyle = unchecked((int)0x80000000) // WS_POPUP (top-level invisible so TaskbarCreated works)
        };
        _hwndSource = new HwndSource(parameters);
        _hwndSource.AddHook(WndProc);

        AddIcon();
    }

    private NOTIFYICONDATA CreateBaseData() => new()
    {
        cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATA>(),
        hWnd = _hwndSource.Handle,
        uID = 1,
        uCallbackMessage = WM_TRAYICON,
        hIcon = _hIcon,
        szTip = _tooltip,
        uVersion = 3
    };

    private void AddIcon()
    {
        var data = CreateBaseData();
        data.uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP;
        _added = Shell_NotifyIcon(NIM_ADD, ref data);
        if (_added)
        {
            Shell_NotifyIcon(NIM_SETVERSION, ref data);
        }
    }

    public void ShowBalloon(string title, string message)
    {
        if (_disposed || !_added) return;
        var data = CreateBaseData();
        data.uFlags = NIF_INFO;
        data.szInfoTitle = title.Length > 63 ? title[..63] : title;
        data.szInfo = message.Length > 255 ? message[..255] : message;
        data.dwInfoFlags = NIIF_INFO;
        Shell_NotifyIcon(NIM_MODIFY, ref data);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (_taskbarCreatedMsg != 0 && (uint)msg == _taskbarCreatedMsg)
        {
            AddIcon();
            handled = true;
            return IntPtr.Zero;
        }

        if (msg == WM_TRAYICON)
        {
            int mouseMsg = unchecked((int)(lParam.ToInt64() & 0xFFFF));
            switch (mouseMsg)
            {
                case WM_LBUTTONUP:
                    TrayClicked?.Invoke(false);
                    break;
                case WM_RBUTTONUP:
                    TrayClicked?.Invoke(true);
                    break;
                case WM_LBUTTONDBLCLK:
                    TrayDoubleClicked?.Invoke();
                    break;
            }
            handled = true;
        }

        return IntPtr.Zero;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        if (_added)
        {
            var data = CreateBaseData();
            Shell_NotifyIcon(NIM_DELETE, ref data);
            _added = false;
        }

        _hwndSource.RemoveHook(WndProc);
        _hwndSource.Dispose();
        if (_hIcon != IntPtr.Zero)
        {
            Win32.DestroyIcon(_hIcon);
        }
    }
}
