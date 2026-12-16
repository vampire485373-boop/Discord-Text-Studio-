using System.Runtime.InteropServices;

namespace DiscordTextStudio.Native;

internal static class Win32
{
    public static readonly IntPtr INJECTED_SIGNATURE = new(0x5D75);

    public const int WM_HOTKEY = 0x0312;
    public const int WH_KEYBOARD_LL = 13;
    public const int WH_MOUSE_LL = 14;
    public const int WM_KEYDOWN = 0x0100;
    public const int WM_SYSKEYDOWN = 0x0104;
    public const int WM_LBUTTONDOWN = 0x0201;
    public const int WM_LBUTTONUP = 0x0202;
    public const int WM_RBUTTONDOWN = 0x0204;
    public const int WM_MBUTTONDOWN = 0x0207;

    public const uint LLKHF_INJECTED = 0x00000010;

    public const uint MOD_ALT = 0x0001;
    public const uint MOD_CONTROL = 0x0002;
    public const uint MOD_SHIFT = 0x0004;
    public const uint MOD_NOREPEAT = 0x4000;

    public const uint INPUT_KEYBOARD = 1;
    public const uint KEYEVENTF_KEYUP = 0x0002;

    public const ushort VK_CONTROL = 0x11;
    public const ushort VK_LCONTROL = 0xA2;
    public const ushort VK_RCONTROL = 0xA3;
    public const ushort VK_SHIFT = 0x10;
    public const ushort VK_LSHIFT = 0xA0;
    public const ushort VK_RSHIFT = 0xA1;
    public const ushort VK_MENU = 0x12; // Alt
    public const ushort VK_LMENU = 0xA4;
    public const ushort VK_RMENU = 0xA5;
    public const ushort VK_C = 0x43;
    public const ushort VK_V = 0x56;

    public delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);
    public delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MSLLHOOKSTRUCT
    {
        public POINT pt;
        public uint mouseData;
        public uint flags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct KBDLLHOOKSTRUCT
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct INPUT
    {
        public uint type;
        public InputUnion U;
    }

    [StructLayout(LayoutKind.Explicit)]
    public struct InputUnion
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    public static extern uint MapVirtualKey(uint uCode, uint uMapType);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    public static extern IntPtr GetModuleHandle(string? lpModuleName);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    [DllImport("user32.dll")]
    public static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    public static extern uint GetClipboardSequenceNumber();

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsWindow(IntPtr hWnd);

    public const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern IntPtr OpenProcess(uint dwDesiredAccess, [MarshalAs(UnmanagedType.Bool)] bool bInheritHandle, uint dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool CloseHandle(IntPtr hObject);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool QueryFullProcessImageName(IntPtr hProcess, uint dwFlags, System.Text.StringBuilder lpExeName, ref uint lpdwSize);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetProcessWorkingSetSize(IntPtr hProcess, IntPtr dwMinimumWorkingSetSize, IntPtr dwMaximumWorkingSetSize);

    public const uint MONITOR_DEFAULTTONEAREST = 0x00000002;

    [StructLayout(LayoutKind.Sequential)]
    public struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    [DllImport("user32.dll")]
    public static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    public static RECT GetWorkingAreaFromPoint(int x, int y)
    {
        IntPtr hMon = MonitorFromPoint(new POINT { X = x, Y = y }, MONITOR_DEFAULTTONEAREST);
        var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (hMon != IntPtr.Zero && GetMonitorInfo(hMon, ref mi))
        {
            return mi.rcWork;
        }
        return new RECT { Left = 0, Top = 0, Right = 1920, Bottom = 1040 };
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ICONINFO
    {
        public bool fIcon;
        public int xHotspot;
        public int yHotspot;
        public IntPtr hbmMask;
        public IntPtr hbmColor;
    }

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateBitmap(int nWidth, int nHeight, uint cPlanes, uint cBitsPerPel, IntPtr lpvBits);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(IntPtr hObject);

    [DllImport("user32.dll")]
    private static extern IntPtr CreateIconIndirect(ref ICONINFO piconinfo);

    public static IntPtr CreateIconFromBgra(byte[] bgra, int width, int height)
    {
        IntPtr hColor = IntPtr.Zero;
        IntPtr hMask = IntPtr.Zero;
        try
        {
            var handle = GCHandle.Alloc(bgra, GCHandleType.Pinned);
            try
            {
                hColor = CreateBitmap(width, height, 1, 32, handle.AddrOfPinnedObject());
            }
            finally
            {
                handle.Free();
            }

            byte[] maskBytes = new byte[((width + 15) / 16) * 2 * height];
            var maskHandle = GCHandle.Alloc(maskBytes, GCHandleType.Pinned);
            try
            {
                hMask = CreateBitmap(width, height, 1, 1, maskHandle.AddrOfPinnedObject());
            }
            finally
            {
                maskHandle.Free();
            }

            var ii = new ICONINFO
            {
                fIcon = true,
                hbmColor = hColor,
                hbmMask = hMask
            };
            return CreateIconIndirect(ref ii);
        }
        finally
        {
            if (hColor != IntPtr.Zero) DeleteObject(hColor);
            if (hMask != IntPtr.Zero) DeleteObject(hMask);
        }
    }

    private static INPUT MakeKey(ushort vk, bool keyUp) => new()
    {
        type = INPUT_KEYBOARD,
        U = new InputUnion
        {
            ki = new KEYBDINPUT
            {
                wVk = vk,
                wScan = (ushort)MapVirtualKey(vk, 0),
                dwFlags = keyUp ? KEYEVENTF_KEYUP : 0,
                dwExtraInfo = INJECTED_SIGNATURE
            }
        }
    };

    private static void SendInputs(params INPUT[] inputs)
    {
        if (inputs.Length == 0) return;
        SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
    }

    public static void ReleaseModifiers()
    {
        ushort[] modifiers =
        [
            VK_LCONTROL, VK_RCONTROL, VK_CONTROL,
            VK_LSHIFT, VK_RSHIFT, VK_SHIFT,
            VK_LMENU, VK_RMENU, VK_MENU
        ];

        var inputs = new List<INPUT>();
        foreach (var vk in modifiers)
        {
            if ((GetAsyncKeyState(vk) & 0x8000) != 0)
            {
                inputs.Add(MakeKey(vk, keyUp: true));
            }
        }

        if (inputs.Count > 0)
        {
            SendInputs([.. inputs]);
        }
    }

    public static async Task SendCtrlKeyAsync(ushort vk)
    {
        ReleaseModifiers();
        await Task.Delay(15);

        try
        {
            SendInputs(MakeKey(VK_LCONTROL, keyUp: false));
            await Task.Delay(15);
            SendInputs(MakeKey(vk, keyUp: false));
            await Task.Delay(15);
            SendInputs(MakeKey(vk, keyUp: true));
            await Task.Delay(12);
        }
        finally
        {
            SendInputs(MakeKey(VK_LCONTROL, keyUp: true));
            ReleaseModifiers();
        }
    }

    public static async Task SendCtrlShiftKeyAsync(ushort vk)
    {
        ReleaseModifiers();
        await Task.Delay(15);

        try
        {
            SendInputs(MakeKey(VK_LCONTROL, keyUp: false), MakeKey(VK_LSHIFT, keyUp: false));
            await Task.Delay(18);
            SendInputs(MakeKey(vk, keyUp: false));
            await Task.Delay(18);
            SendInputs(MakeKey(vk, keyUp: true));
            await Task.Delay(14);
        }
        finally
        {
            SendInputs(MakeKey(VK_LSHIFT, keyUp: true), MakeKey(VK_LCONTROL, keyUp: true));
            ReleaseModifiers();
        }
    }

    public static void TrimWorkingSet()
    {
        try
        {
            GC.Collect(1, GCCollectionMode.Optimized, blocking: false);
            using var proc = System.Diagnostics.Process.GetCurrentProcess();
            SetProcessWorkingSetSize(proc.Handle, new IntPtr(-1), new IntPtr(-1));
        }
        catch { }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DATA_BLOB
    {
        public int cbData;
        public IntPtr pbData;
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptProtectData(
        ref DATA_BLOB pDataIn,
        string? szDataDescr,
        IntPtr pOptionalEntropy,
        IntPtr pvReserved,
        IntPtr pPromptStruct,
        uint dwFlags,
        out DATA_BLOB pDataOut);

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptUnprotectData(
        ref DATA_BLOB pDataIn,
        IntPtr ppszDataDescr,
        IntPtr pOptionalEntropy,
        IntPtr pvReserved,
        IntPtr pPromptStruct,
        uint dwFlags,
        out DATA_BLOB pDataOut);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr hMem);

    public static string ProtectString(string plain)
    {
        if (string.IsNullOrEmpty(plain)) return string.Empty;
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(plain);
        var inHandle = GCHandle.Alloc(bytes, GCHandleType.Pinned);
        var inBlob = new DATA_BLOB { cbData = bytes.Length, pbData = inHandle.AddrOfPinnedObject() };
        var outBlob = default(DATA_BLOB);
        try
        {
            if (!CryptProtectData(ref inBlob, null, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0x1, out outBlob))
                return string.Empty;
            byte[] cipher = new byte[outBlob.cbData];
            Marshal.Copy(outBlob.pbData, cipher, 0, cipher.Length);
            return Convert.ToBase64String(cipher);
        }
        finally
        {
            inHandle.Free();
            if (outBlob.pbData != IntPtr.Zero) LocalFree(outBlob.pbData);
        }
    }

    public static string UnprotectString(string cipherBase64)
    {
        if (string.IsNullOrWhiteSpace(cipherBase64)) return string.Empty;
        try
        {
            byte[] cipher = Convert.FromBase64String(cipherBase64);
            var inHandle = GCHandle.Alloc(cipher, GCHandleType.Pinned);
            var inBlob = new DATA_BLOB { cbData = cipher.Length, pbData = inHandle.AddrOfPinnedObject() };
            var outBlob = default(DATA_BLOB);
            try
            {
                if (!CryptUnprotectData(ref inBlob, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0x1, out outBlob))
                    return string.Empty;
                byte[] plain = new byte[outBlob.cbData];
                Marshal.Copy(outBlob.pbData, plain, 0, plain.Length);
                return System.Text.Encoding.UTF8.GetString(plain);
            }
            finally
            {
                inHandle.Free();
                if (outBlob.pbData != IntPtr.Zero) LocalFree(outBlob.pbData);
            }
        }
        catch
        {
            return string.Empty;
        }
    }
}
