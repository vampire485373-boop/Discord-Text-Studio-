using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows;
using DiscordTextStudio.Native;
using DiscordTextStudio.Services;
using DiscordTextStudio.UI;
using WinForms = System.Windows.Forms;

namespace DiscordTextStudio;

public partial class App : System.Windows.Application
{
    private Mutex? _instanceMutex;
    private EventWaitHandle? _showWindowEvent;
    private WinForms.NotifyIcon? _trayIcon;
    private IntPtr _trayIconHandle = IntPtr.Zero;
    private TrayPopupWindow? _trayPopup;
    private StudioWindow? _studioWindow;
    private FloatingToolbarWindow? _floatingToolbar;

    private IntPtr _mouseHook = IntPtr.Zero;
    private IntPtr _keyboardHook = IntPtr.Zero;
    private Win32.LowLevelMouseProc? _mouseProc;
    private Win32.LowLevelKeyboardProc? _kbProc;

    private bool _isDraggingInDiscord;
    private Win32.POINT _dragStart;
    private DateTime _lastClickTime = DateTime.MinValue;
    private Win32.POINT _lastClickPos;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _instanceMutex = new Mutex(true, "DiscordTextStudio_SingleInstance_Mutex", out bool isNew);
        if (!isNew)
        {
            try
            {
                using var ev = EventWaitHandle.OpenExisting("DiscordTextStudio_ShowWindow_Event");
                ev.Set();
            }
            catch
            {
                // Ignore if event not found
            }
            Shutdown();
            return;
        }

        _showWindowEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "DiscordTextStudio_ShowWindow_Event");
        ThreadPool.RegisterWaitForSingleObject(_showWindowEvent, (_, _) =>
        {
            Dispatcher.BeginInvoke(() => OpenStudio());
        }, null, -1, false);

        SettingsService.Load();

        _floatingToolbar = new FloatingToolbarWindow(text => OpenStudio(text));
        _trayPopup = new TrayPopupWindow(openProfile => OpenStudio(openProfile: openProfile), CheckUpdatesFromTrayAsync, ExitApp);

        SetupTrayIcon();
        InstallHooks();

        _trayIcon?.ShowBalloonTip(
            3500,
            $"Discord Text Studio v{UpdateService.CurrentVersionString}",
            "Выдели любой текст в Discord мышкой — панель оформления появится сама.",
            WinForms.ToolTipIcon.Info);

        bool startInTray = e.Args.Any(a => string.Equals(a, "--tray", StringComparison.OrdinalIgnoreCase));
        if (!startInTray)
        {
            OpenStudio();
        }
        else
        {
            Win32.TrimWorkingSet();
        }

        _ = CheckUpdatesInBackgroundAsync();
    }

    private async Task CheckUpdatesInBackgroundAsync()
    {
        await Task.Delay(5000);
        var res = await UpdateService.CheckForUpdatesAsync();
        if (res.IsSuccess && res.UpdateAvailable)
        {
            _trayIcon?.ShowBalloonTip(
                5000,
                $"Доступно обновление v{res.LatestVersion}!",
                "Открой Студию или меню в трее → «Проверить обновления», чтобы обновиться по воздуху.",
                WinForms.ToolTipIcon.Info);
        }
    }

    private void SetupTrayIcon()
    {
        var customIcon = CreateCustomTrayIcon(out _trayIconHandle);

        _trayIcon = new WinForms.NotifyIcon
        {
            Icon = customIcon,
            Visible = true,
            Text = $"Discord Text Studio v{UpdateService.CurrentVersionString} (Alt+D в Discord)"
        };
        _trayIcon.MouseUp += (_, args) =>
        {
            if (args.Button is WinForms.MouseButtons.Right or WinForms.MouseButtons.Left)
            {
                Dispatcher.BeginInvoke(() =>
                {
                    if (_trayPopup == null) return;
                    if (_trayPopup.IsVisible && args.Button == WinForms.MouseButtons.Left)
                    {
                        _trayPopup.Hide();
                        return;
                    }
                    Win32.GetCursorPos(out var pt);
                    _trayPopup.ShowAtCursor(pt.X, pt.Y);
                });
            }
        };
        _trayIcon.DoubleClick += (_, _) =>
        {
            Dispatcher.BeginInvoke(() =>
            {
                _trayPopup?.Hide();
                OpenStudio();
            });
        };
    }

    private static Icon CreateCustomTrayIcon(out IntPtr hIcon)
    {
        using var bmp = new Bitmap(32, 32, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            using var path = new System.Drawing.Drawing2D.GraphicsPath();
            int r = 9;
            var rect = new Rectangle(1, 1, 30, 30);
            path.AddArc(rect.X, rect.Y, r * 2, r * 2, 180, 90);
            path.AddArc(rect.Right - r * 2, rect.Y, r * 2, r * 2, 270, 90);
            path.AddArc(rect.Right - r * 2, rect.Bottom - r * 2, r * 2, r * 2, 0, 90);
            path.AddArc(rect.X, rect.Bottom - r * 2, r * 2, r * 2, 90, 90);
            path.CloseFigure();

            using var grad = new System.Drawing.Drawing2D.LinearGradientBrush(
                rect,
                Color.FromArgb(255, 88, 101, 242),
                Color.FromArgb(255, 42, 161, 152),
                45f);
            g.FillPath(grad, path);

            using var border = new Pen(Color.FromArgb(95, 255, 255, 255), 1.2f);
            g.DrawPath(border, path);

            // 4-point sparkle in center
            using var star = new System.Drawing.Drawing2D.GraphicsPath();
            float cx = 16f, cy = 16f, outer = 9.5f, inner = 2.8f;
            PointF[] pts =
            [
                new(cx, cy - outer),
                new(cx + inner, cy - inner),
                new(cx + outer, cy),
                new(cx + inner, cy + inner),
                new(cx, cy + outer),
                new(cx - inner, cy + inner),
                new(cx - outer, cy),
                new(cx - inner, cy - inner)
            ];
            star.AddPolygon(pts);
            g.FillPath(Brushes.White, star);
        }

        hIcon = bmp.GetHicon();
        return Icon.FromHandle(hIcon);
    }

    private void InstallHooks()
    {
        using var curProc = Process.GetCurrentProcess();
        using var curMod = curProc.MainModule;
        IntPtr hMod = Win32.GetModuleHandle(curMod?.ModuleName);

        _mouseProc = MouseHookCallback;
        _mouseHook = Win32.SetWindowsHookEx(Win32.WH_MOUSE_LL, _mouseProc, hMod, 0);

        _kbProc = KeyboardHookCallback;
        _keyboardHook = Win32.SetWindowsHookEx(Win32.WH_KEYBOARD_LL, _kbProc, hMod, 0);
    }

    private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int msg = wParam.ToInt32();
            var info = Marshal.PtrToStructure<Win32.MSLLHOOKSTRUCT>(lParam);

            if (msg == Win32.WM_RBUTTONDOWN || msg == Win32.WM_MBUTTONDOWN)
            {
                if (_floatingToolbar != null && _floatingToolbar.IsVisible && !_floatingToolbar.IsPointInside(info.pt.X, info.pt.Y))
                {
                    Dispatcher.BeginInvoke(() => _floatingToolbar.HideToolbar());
                }
            }
            else if (msg == Win32.WM_LBUTTONDOWN)
            {
                if (_floatingToolbar != null && _floatingToolbar.IsVisible)
                {
                    if (_floatingToolbar.IsPointInside(info.pt.X, info.pt.Y))
                    {
                        // User is clicking a button on the floating toolbar; do not start a Discord drag
                        _isDraggingInDiscord = false;
                        return Win32.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
                    }
                    Dispatcher.BeginInvoke(() => _floatingToolbar.HideToolbar());
                }

                if (DiscordDetector.IsDiscordForeground(out var discordHwnd))
                {
                    bool allowDrag = true;
                    if (Win32.GetWindowRect(discordHwnd, out var rect))
                    {
                        int relX = info.pt.X - rect.Left;
                        int relY = info.pt.Y - rect.Top;
                        // Ignore titlebar (window drag) and far-left 72px server icon strip
                        if (relY < 36 || relX < 72)
                        {
                            allowDrag = false;
                        }
                    }

                    _isDraggingInDiscord = allowDrag;
                    _dragStart = info.pt;
                }
                else
                {
                    _isDraggingInDiscord = false;
                }
            }
            else if (msg == Win32.WM_LBUTTONUP && _isDraggingInDiscord)
            {
                _isDraggingInDiscord = false;
                int dx = Math.Abs(info.pt.X - _dragStart.X);
                int dy = Math.Abs(info.pt.Y - _dragStart.Y);

                // Vertical-only movement is likely scrollbar dragging, not text selection
                bool isVerticalScroll = dx < 6 && dy >= 10;
                bool isDragSelect = !isVerticalScroll && dx >= 6;

                var now = DateTime.UtcNow;
                bool isDoubleClick = dx < 6 && dy < 6 &&
                    (now - _lastClickTime).TotalMilliseconds <= 420 &&
                    Math.Abs(info.pt.X - _lastClickPos.X) <= 6 &&
                    Math.Abs(info.pt.Y - _lastClickPos.Y) <= 6;

                _lastClickTime = isDoubleClick ? DateTime.MinValue : now;
                _lastClickPos = info.pt;

                if (SettingsService.Current.AutoPopupOnSelection && (isDragSelect || isDoubleClick))
                {
                    if (DiscordDetector.IsDiscordForeground(out var hwnd))
                    {
                        var pt = info.pt;
                        Dispatcher.BeginInvoke(async () =>
                        {
                            await Task.Delay(75);
                            if (DiscordDetector.IsDiscordForeground(out var currentHwnd) && currentHwnd == hwnd)
                            {
                                _floatingToolbar?.ShowAtCursor(hwnd, pt.X, pt.Y);
                            }
                        });
                    }
                }
            }
        }

        return Win32.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
    }

    private IntPtr KeyboardHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && (wParam.ToInt32() == Win32.WM_KEYDOWN || wParam.ToInt32() == Win32.WM_SYSKEYDOWN))
        {
            var kb = Marshal.PtrToStructure<Win32.KBDLLHOOKSTRUCT>(lParam);

            // Ignore our own SendInput keystrokes
            if ((kb.flags & Win32.LLKHF_INJECTED) != 0 || kb.dwExtraInfo == Win32.INJECTED_SIGNATURE)
            {
                return Win32.CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
            }

            uint vk = kb.vkCode;

            bool alt = (Win32.GetAsyncKeyState(Win32.VK_MENU) & 0x8000) != 0;
            bool ctrl = (Win32.GetAsyncKeyState(Win32.VK_CONTROL) & 0x8000) != 0;
            bool shift = (Win32.GetAsyncKeyState(Win32.VK_SHIFT) & 0x8000) != 0;

            // Escape hides floating toolbar
            if (vk == 0x1B && _floatingToolbar is { IsVisible: true })
            {
                Dispatcher.BeginInvoke(() => _floatingToolbar.HideToolbar());
                return (IntPtr)1;
            }

            // If user types, deletes, sends (Enter), cuts/pastes, or moves caret without Shift, selection is gone -> hide toolbar immediately
            if (_floatingToolbar is { IsVisible: true })
            {
                bool isModifierOnly = vk is 0x10 or 0x11 or 0x12 or 0xA0 or 0xA1 or 0xA2 or 0xA3 or 0xA4 or 0xA5 or 0x5B or 0x5C;
                bool isSelectionExtend = shift && vk is >= 0x21 and <= 0x28;
                bool isOurShortcut = (alt && !ctrl && !shift && vk == 0x44) || (ctrl && shift && !alt);
                bool isCopyOrSelectAll = ctrl && !alt && !shift && (vk == 0x43 || vk == 0x41);

                if (!isModifierOnly && !isSelectionExtend && !isOurShortcut && !isCopyOrSelectAll)
                {
                    Dispatcher.BeginInvoke(() => _floatingToolbar.HideToolbar());
                }
            }

            if (DiscordDetector.IsDiscordForeground(out var discordHwnd))
            {
                // Ctrl+A: let Discord select all, then show floating toolbar
                if (ctrl && !alt && !shift && vk == 0x41 && SettingsService.Current.AutoPopupOnSelection)
                {
                    Dispatcher.BeginInvoke(async () =>
                    {
                        await Task.Delay(85);
                        if (DiscordDetector.IsDiscordForeground(out var currentHwnd) && currentHwnd == discordHwnd)
                        {
                            Win32.GetCursorPos(out var pt);
                            _floatingToolbar?.ShowAtCursor(discordHwnd, pt.X, pt.Y);
                        }
                    });
                }

                // Alt+D: Show floating toolbar at cursor
                if (alt && !ctrl && !shift && vk == 0x44)
                {
                    Dispatcher.BeginInvoke(() =>
                    {
                        Win32.GetCursorPos(out var pt);
                        _floatingToolbar?.ShowAtCursor(discordHwnd, pt.X, pt.Y);
                    });
                    return (IntPtr)1;
                }

                // Ctrl+Shift+<Key> direct formatting in Discord
                if (SettingsService.Current.EnableGlobalHotkeys && ctrl && shift && !alt)
                {
                    FormatAction? action = vk switch
                    {
                        0x42 => FormatAction.Bold,          // B
                        0x49 => FormatAction.Italic,        // I
                        0x55 => FormatAction.Underline,     // U
                        0x53 => FormatAction.Strikethrough, // S
                        0x48 => FormatAction.Spoiler,       // H
                        0x43 => FormatAction.InlineCode,    // C
                        0x51 => FormatAction.Quote,         // Q
                        0x31 => FormatAction.Heading1,      // 1
                        0x32 => FormatAction.Heading2,      // 2
                        0x33 => FormatAction.Subtext,       // 3
                        _ => null
                    };

                    if (action.HasValue)
                    {
                        var act = action.Value;
                        Dispatcher.BeginInvoke(async () =>
                        {
                            _floatingToolbar?.HideToolbar();
                            await ClipboardFormatter.TransformSelectionInDiscordAsync(
                                discordHwnd,
                                (text, clip) => DiscordMarkdown.Apply(text, act, clip),
                                SettingsService.Current.RestoreClipboard);
                        });
                        return (IntPtr)1;
                    }
                }
            }
        }

        return Win32.CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
    }

    private StudioWindow EnsureStudioWindow()
    {
        return _studioWindow ??= new StudioWindow(ExitApp);
    }

    private void OpenStudio(string? prefillText = null, bool openProfile = false)
    {
        var studio = EnsureStudioWindow();
        studio.SyncSettingsState();
        if (openProfile)
        {
            studio.SelectProfileSection();
        }
        if (!string.IsNullOrEmpty(prefillText))
        {
            studio.LoadText(prefillText);
        }
        if (!studio.IsVisible)
            studio.Show();
        if (studio.WindowState == WindowState.Minimized)
            studio.WindowState = WindowState.Normal;
        studio.Activate();
    }

    private async Task CheckUpdatesFromTrayAsync()
    {
        var result = await UpdateService.CheckForUpdatesAsync();
        if (!result.IsSuccess)
        {
            System.Windows.MessageBox.Show(result.Message, "Обновление", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!result.UpdateAvailable)
        {
            System.Windows.MessageBox.Show(result.Message, "Обновление", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var answer = System.Windows.MessageBox.Show(
            $"Доступна новая версия v{result.LatestVersion} (у вас v{result.CurrentVersion}).\nСкачать и установить сейчас?",
            "Доступно обновление",
            MessageBoxButton.YesNo,
            MessageBoxImage.Information);

        if (answer == MessageBoxResult.Yes && !string.IsNullOrEmpty(result.DownloadUrl))
        {
            await UpdateService.DownloadAndApplyUpdateAsync(result.DownloadUrl, null, ExitApp);
        }
    }

    private void ExitApp()
    {
        if (_mouseHook != IntPtr.Zero) Win32.UnhookWindowsHookEx(_mouseHook);
        if (_keyboardHook != IntPtr.Zero) Win32.UnhookWindowsHookEx(_keyboardHook);

        if (_trayIcon != null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
        }
        if (_trayIconHandle != IntPtr.Zero)
        {
            Win32.DestroyIcon(_trayIconHandle);
            _trayIconHandle = IntPtr.Zero;
        }

        _trayPopup?.Close();

        if (_studioWindow != null)
        {
            _studioWindow.AllowClose = true;
            _studioWindow.Close();
        }

        _floatingToolbar?.Close();
        _showWindowEvent?.Dispose();
        _instanceMutex?.ReleaseMutex();
        _instanceMutex?.Dispose();
        Shutdown();
    }
}
