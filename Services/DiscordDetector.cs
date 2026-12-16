using System.Diagnostics;
using DiscordTextStudio.Native;

namespace DiscordTextStudio.Services;

public static class DiscordDetector
{
    private static readonly HashSet<string> DiscordProcessNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Discord",
        "DiscordPTB",
        "DiscordCanary",
        "Vesktop"
    };

    private static IntPtr _cachedHwnd;
    private static bool _cachedIsDiscord;
    private static long _cachedTick;
    private static long _lastScanTick;

    public static IntPtr LastDiscordHwnd { get; private set; }

    public static bool IsDiscordForeground(out IntPtr hwnd)
    {
        hwnd = Win32.GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return false;

        long now = Environment.TickCount64;
        if (hwnd == _cachedHwnd && now - _cachedTick < 250)
        {
            if (_cachedIsDiscord) LastDiscordHwnd = hwnd;
            return _cachedIsDiscord;
        }

        bool result = IsWindowDiscord(hwnd);
        _cachedHwnd = hwnd;
        _cachedIsDiscord = result;
        _cachedTick = now;

        if (result) LastDiscordHwnd = hwnd;
        return result;
    }

    public static bool IsDiscordForeground() => IsDiscordForeground(out _);

    public static IntPtr? FindAnyDiscordWindow()
    {
        if (LastDiscordHwnd != IntPtr.Zero && Win32.IsWindow(LastDiscordHwnd) && IsWindowDiscord(LastDiscordHwnd))
            return LastDiscordHwnd;

        long now = Environment.TickCount64;
        if (now - _lastScanTick < 1500)
            return null;
        _lastScanTick = now;

        foreach (var name in DiscordProcessNames)
        {
            Process[]? procs = null;
            try
            {
                procs = Process.GetProcessesByName(name);
                foreach (var p in procs)
                {
                    if (p.MainWindowHandle != IntPtr.Zero)
                    {
                        LastDiscordHwnd = p.MainWindowHandle;
                        return p.MainWindowHandle;
                    }
                }
            }
            catch
            {
                // Ignore inaccessible processes
            }
            finally
            {
                if (procs != null)
                {
                    foreach (var p in procs) p.Dispose();
                }
            }
        }

        LastDiscordHwnd = IntPtr.Zero;
        return null;
    }

    private static bool IsWindowDiscord(IntPtr hwnd)
    {
        try
        {
            Win32.GetWindowThreadProcessId(hwnd, out var pid);
            if (pid == 0) return false;

            IntPtr hProc = Win32.OpenProcess(Win32.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (hProc != IntPtr.Zero)
            {
                try
                {
                    var sb = new System.Text.StringBuilder(260);
                    uint len = (uint)sb.Capacity;
                    if (Win32.QueryFullProcessImageName(hProc, 0, sb, ref len) && len > 0)
                    {
                        var exeName = System.IO.Path.GetFileNameWithoutExtension(sb.ToString(0, (int)len));
                        return DiscordProcessNames.Contains(exeName);
                    }
                }
                finally
                {
                    Win32.CloseHandle(hProc);
                }
            }

            using var proc = Process.GetProcessById((int)pid);
            return DiscordProcessNames.Contains(proc.ProcessName);
        }
        catch
        {
            return false;
        }
    }
}
