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

    public static IntPtr LastDiscordHwnd { get; private set; }

    public static bool IsDiscordForeground(out IntPtr hwnd)
    {
        hwnd = Win32.GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return false;

        try
        {
            Win32.GetWindowThreadProcessId(hwnd, out var pid);
            if (pid == 0) return false;

            using var proc = Process.GetProcessById((int)pid);
            if (DiscordProcessNames.Contains(proc.ProcessName))
            {
                LastDiscordHwnd = hwnd;
                return true;
            }
        }
        catch
        {
            // Process may have exited or access denied
        }

        return false;
    }

    public static bool IsDiscordForeground() => IsDiscordForeground(out _);

    public static IntPtr? FindAnyDiscordWindow()
    {
        if (LastDiscordHwnd != IntPtr.Zero && IsWindowDiscord(LastDiscordHwnd))
            return LastDiscordHwnd;

        foreach (var name in DiscordProcessNames)
        {
            try
            {
                var procs = Process.GetProcessesByName(name);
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
        }

        return null;
    }

    private static bool IsWindowDiscord(IntPtr hwnd)
    {
        try
        {
            Win32.GetWindowThreadProcessId(hwnd, out var pid);
            if (pid == 0) return false;
            using var proc = Process.GetProcessById((int)pid);
            return DiscordProcessNames.Contains(proc.ProcessName);
        }
        catch
        {
            return false;
        }
    }
}
