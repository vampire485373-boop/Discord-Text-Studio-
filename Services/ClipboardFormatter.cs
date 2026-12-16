using DiscordTextStudio.Native;
using WpfClipboard = System.Windows.Clipboard;

namespace DiscordTextStudio.Services;

public static class ClipboardFormatter
{
    private static readonly SemaphoreSlim OpLock = new(1, 1);

    public static Task<bool> TransformSelectionInDiscordAsync(
        IntPtr discordHwnd,
        Func<string, string> transform,
        bool restoreOriginalClipboard = true) =>
        TransformSelectionInDiscordAsync(discordHwnd, (sel, _) => transform(sel), restoreOriginalClipboard);

    public static async Task<bool> TransformSelectionInDiscordAsync(
        IntPtr discordHwnd,
        Func<string, string?, string> transform,
        bool restoreOriginalClipboard = true)
    {
        if (discordHwnd == IntPtr.Zero) return false;
        if (!await OpLock.WaitAsync(0)) return false;

        try
        {
            string? originalClipboard = await TryGetClipboardTextAsync();
            bool hadOriginalText = originalClipboard != null;

            if (Win32.GetForegroundWindow() != discordHwnd)
            {
                Win32.SetForegroundWindow(discordHwnd);
                await Task.Delay(50);
            }

            uint seqBefore = Win32.GetClipboardSequenceNumber();
            await Win32.SendCtrlKeyAsync(Win32.VK_C);

            bool copied = false;
            for (int i = 0; i < 30; i++)
            {
                await Task.Delay(12);
                if (Win32.GetClipboardSequenceNumber() != seqBefore)
                {
                    copied = true;
                    break;
                }
            }

            string selectedText = string.Empty;
            if (copied)
            {
                selectedText = await TryGetClipboardTextAsync() ?? string.Empty;
            }

            string formatted = transform(selectedText, originalClipboard);
            if (string.IsNullOrEmpty(formatted)) return false;

            if (!await TrySetClipboardTextAsync(formatted))
                return false;

            await Task.Delay(35);
            if (formatted.IndexOf('\u001b') >= 0)
                await Win32.SendCtrlShiftKeyAsync(Win32.VK_V);
            else
                await Win32.SendCtrlKeyAsync(Win32.VK_V);

            if (restoreOriginalClipboard && hadOriginalText && originalClipboard != null)
            {
                await Task.Delay(450);
                await TrySetClipboardTextAsync(originalClipboard);
            }

            return true;
        }
        finally
        {
            OpLock.Release();
        }
    }

    public static async Task<string> CaptureSelectionFromDiscordAsync(
        IntPtr discordHwnd,
        bool restoreOriginalClipboard = true)
    {
        if (discordHwnd == IntPtr.Zero) return string.Empty;
        if (!await OpLock.WaitAsync(0)) return string.Empty;

        try
        {
            string? originalClipboard = null;
            bool hadOriginalText = false;

            if (restoreOriginalClipboard)
            {
                originalClipboard = await TryGetClipboardTextAsync();
                hadOriginalText = originalClipboard != null;
            }

            if (Win32.GetForegroundWindow() != discordHwnd)
            {
                Win32.SetForegroundWindow(discordHwnd);
                await Task.Delay(50);
            }

            uint seqBefore = Win32.GetClipboardSequenceNumber();
            await Win32.SendCtrlKeyAsync(Win32.VK_C);

            bool copied = false;
            for (int i = 0; i < 25; i++)
            {
                await Task.Delay(12);
                if (Win32.GetClipboardSequenceNumber() != seqBefore)
                {
                    copied = true;
                    break;
                }
            }

            string captured = copied ? (await TryGetClipboardTextAsync() ?? string.Empty) : string.Empty;

            if (restoreOriginalClipboard && hadOriginalText && originalClipboard != null)
            {
                await TrySetClipboardTextAsync(originalClipboard);
            }

            return captured;
        }
        finally
        {
            OpLock.Release();
        }
    }

    public static async Task<bool> PasteTextIntoDiscordAsync(IntPtr discordHwnd, string text)
    {
        if (discordHwnd == IntPtr.Zero || string.IsNullOrEmpty(text)) return false;
        if (!await OpLock.WaitAsync(0)) return false;

        try
        {
            if (!await TrySetClipboardTextAsync(text))
                return false;

            if (Win32.GetForegroundWindow() != discordHwnd)
            {
                Win32.SetForegroundWindow(discordHwnd);
                await Task.Delay(80);
            }

            if (text.IndexOf('\u001b') >= 0)
                await Win32.SendCtrlShiftKeyAsync(Win32.VK_V);
            else
                await Win32.SendCtrlKeyAsync(Win32.VK_V);
            return true;
        }
        finally
        {
            OpLock.Release();
        }
    }

    private static async Task<string?> TryGetClipboardTextAsync()
    {
        for (int i = 0; i < 6; i++)
        {
            try
            {
                return WpfClipboard.ContainsText() ? WpfClipboard.GetText() : null;
            }
            catch
            {
                await Task.Delay(15);
            }
        }
        return null;
    }

    public static async Task<bool> TrySetClipboardTextAsync(string text)
    {
        for (int i = 0; i < 10; i++)
        {
            try
            {
                var data = new System.Windows.DataObject();
                data.SetText(text, System.Windows.TextDataFormat.UnicodeText);
                WpfClipboard.SetDataObject(data, true);
                return true;
            }
            catch
            {
                await Task.Delay(15);
            }
        }
        return false;
    }

    public static async Task<bool> TrySetClipboardFileAsync(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !System.IO.File.Exists(filePath))
            return false;

        var files = new System.Collections.Specialized.StringCollection { filePath };
        for (int i = 0; i < 10; i++)
        {
            try
            {
                WpfClipboard.SetFileDropList(files);
                return true;
            }
            catch
            {
                await Task.Delay(15);
            }
        }
        return false;
    }

    public static async Task<bool> PasteFileIntoDiscordAsync(IntPtr discordHwnd, string filePath)
    {
        if (discordHwnd == IntPtr.Zero || string.IsNullOrWhiteSpace(filePath)) return false;
        if (!await OpLock.WaitAsync(0)) return false;

        try
        {
            if (!await TrySetClipboardFileAsync(filePath))
                return false;

            if (Win32.GetForegroundWindow() != discordHwnd)
            {
                Win32.SetForegroundWindow(discordHwnd);
                await Task.Delay(80);
            }

            await Win32.SendCtrlKeyAsync(Win32.VK_V);
            return true;
        }
        finally
        {
            OpLock.Release();
        }
    }
}
