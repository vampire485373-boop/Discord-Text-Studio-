using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using DiscordTextStudio.Services;
using WinForms = System.Windows.Forms;
using WpfColor = System.Windows.Media.Color;

namespace DiscordTextStudio.UI;

public partial class TrayPopupWindow : Window
{
    private static readonly SolidColorBrush OnlineGreen = Freeze("#57F287");
    private static readonly SolidColorBrush MutedGray = Freeze("#6D727B");
    private static readonly SolidColorBrush MutedText = Freeze("#949BA4");

    private readonly Action<bool> _openStudio;
    private readonly Func<Task> _checkUpdates;
    private readonly Action _exitApp;
    private bool _updatingUi;

    public TrayPopupWindow(Action<bool> openStudio, Func<Task> checkUpdates, Action exitApp)
    {
        _openStudio = openStudio;
        _checkUpdates = checkUpdates;
        _exitApp = exitApp;
        InitializeComponent();
        TrayVersionText.Text = $"v{UpdateService.CurrentVersionString}";
    }

    private static SolidColorBrush Freeze(string hex)
    {
        var b = new SolidColorBrush((WpfColor)System.Windows.Media.ColorConverter.ConvertFromString(hex));
        b.Freeze();
        return b;
    }

    public void ShowAtCursor(int screenX, int screenY)
    {
        RefreshState();

        if (!IsVisible)
        {
            Opacity = 0;
            Show();
        }
        UpdateLayout();

        var dpi = VisualTreeHelper.GetDpi(this);
        double scaleX = dpi.DpiScaleX > 0 ? dpi.DpiScaleX : 1.0;
        double scaleY = dpi.DpiScaleY > 0 ? dpi.DpiScaleY : 1.0;

        var work = WinForms.Screen.FromPoint(new System.Drawing.Point(screenX, screenY)).WorkingArea;
        double workLeft = work.Left / scaleX;
        double workTop = work.Top / scaleY;
        double workRight = work.Right / scaleX;
        double workBottom = work.Bottom / scaleY;

        double w = ActualWidth > 0 ? ActualWidth : 276;
        double h = ActualHeight > 0 ? ActualHeight : 320;

        double targetLeft = (screenX / scaleX) - w + 28;
        double targetTop = (screenY / scaleY) - h + 8;

        Left = Math.Clamp(targetLeft, workLeft + 6, Math.Max(workLeft + 6, workRight - w - 6));
        Top = Math.Clamp(targetTop, workTop + 6, Math.Max(workTop + 6, workBottom - h - 6));

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(120)) { EasingFunction = ease });
        PopupSlide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(8, 0, TimeSpan.FromMilliseconds(130)) { EasingFunction = ease });

        Activate();
    }

    private void RefreshState()
    {
        _updatingUi = true;
        try
        {
            var settings = SettingsService.Current;
            var name = string.IsNullOrWhiteSpace(settings.ProfileName) ? "Ты" : settings.ProfileName.Trim();
            TrayUserName.Text = name;
            TrayAvatarInitials.Text = name.Length >= 2 ? name[..2].ToUpperInvariant() : name.ToUpperInvariant();

            TrayAutoPopupCheck.IsChecked = settings.AutoPopupOnSelection;
            TrayAutoStartCheck.IsChecked = settings.AutoStartWithWindows;

            bool discordOnline = DiscordDetector.FindAnyDiscordWindow() != null;
            TrayDiscordDot.Fill = discordOnline ? OnlineGreen : MutedGray;
            TrayStatusText.Text = discordOnline ? "Discord подключён" : "Ожидание Discord";
            TrayStatusText.Foreground = discordOnline ? OnlineGreen : MutedText;

            bool hasAvatar = false;
            if (!string.IsNullOrWhiteSpace(settings.ProfileAvatarPath) && File.Exists(settings.ProfileAvatarPath))
            {
                try
                {
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.DecodePixelWidth = 96;
                    bmp.UriSource = new Uri(settings.ProfileAvatarPath, UriKind.Absolute);
                    bmp.EndInit();
                    bmp.Freeze();

                    TrayAvatarBrush.ImageSource = bmp;
                    TrayAvatarImageEllipse.Visibility = Visibility.Visible;
                    TrayAvatarFallback.Visibility = Visibility.Collapsed;
                    TrayAvatarInitials.Visibility = Visibility.Collapsed;
                    hasAvatar = true;
                }
                catch { }
            }

            if (!hasAvatar)
            {
                TrayAvatarImageEllipse.Visibility = Visibility.Collapsed;
                TrayAvatarFallback.Visibility = Visibility.Visible;
                TrayAvatarInitials.Visibility = Visibility.Visible;
            }
        }
        finally
        {
            _updatingUi = false;
        }
    }

    private void OnDeactivated(object? sender, EventArgs e)
    {
        if (IsVisible)
        {
            Hide();
            TrayAvatarBrush.ImageSource = null;
            DiscordTextStudio.Native.Win32.TrimWorkingSet();
        }
    }

    private void OnKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape) Hide();
    }

    private void OnProfileHeaderClick(object sender, RoutedEventArgs e)
    {
        Hide();
        _openStudio(true);
    }

    private void OnOpenStudioClick(object sender, RoutedEventArgs e)
    {
        Hide();
        _openStudio(false);
    }

    private async void OnRainbowClipClick(object sender, RoutedEventArgs e)
    {
        Hide();
        try
        {
            var clip = System.Windows.Clipboard.ContainsText() ? System.Windows.Clipboard.GetText() : string.Empty;
            var rainbow = DiscordMarkdown.WrapAnsiRainbow(clip, AnsiRainbowPalette.Rainbow, byWord: false, bold: true);
            var hwnd = DiscordDetector.FindAnyDiscordWindow();
            if (hwnd != null)
            {
                await ClipboardFormatter.PasteTextIntoDiscordAsync(hwnd.Value, rainbow);
            }
            else
            {
                await ClipboardFormatter.TrySetClipboardTextAsync(rainbow);
            }
        }
        catch { }
    }

    private async void OnCheckUpdatesClick(object sender, RoutedEventArgs e)
    {
        Hide();
        await _checkUpdates();
    }

    private void OnAutoPopupToggle(object sender, RoutedEventArgs e)
    {
        if (_updatingUi) return;
        SettingsService.Current.AutoPopupOnSelection = TrayAutoPopupCheck.IsChecked == true;
        SettingsService.Save();
    }

    private void OnAutoStartToggle(object sender, RoutedEventArgs e)
    {
        if (_updatingUi) return;
        SettingsService.SetAutoStart(TrayAutoStartCheck.IsChecked == true);
    }

    private void OnExitClick(object sender, RoutedEventArgs e)
    {
        Hide();
        _exitApp();
    }
}
