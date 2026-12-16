using System.ComponentModel;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DiscordTextStudio.Services;
using WpfColor = System.Windows.Media.Color;

namespace DiscordTextStudio.UI;

public partial class StudioWindow : Window
{
    private static readonly HttpClient NetHttp = new() { Timeout = TimeSpan.FromSeconds(10) };

    private static readonly SolidColorBrush BrushOnlineGreen = FreezeBrush("#57F287");
    private static readonly SolidColorBrush BrushMutedGray = FreezeBrush("#949BA4");
    private static readonly SolidColorBrush BrushDimDot = FreezeBrush("#6D727B");
    private static readonly SolidColorBrush BrushWarnYellow = FreezeBrush("#F0B232");
    private static readonly SolidColorBrush BrushErrorRed = FreezeBrush("#F23F43");
    private static readonly SolidColorBrush BrushToastOkBg = FreezeBrush("#192820");
    private static readonly SolidColorBrush BrushToastErrBg = FreezeBrush("#2A181B");

    private static SolidColorBrush FreezeBrush(string hex)
    {
        var b = new SolidColorBrush((WpfColor)System.Windows.Media.ColorConverter.ConvertFromString(hex));
        b.Freeze();
        return b;
    }

    public bool AllowClose { get; set; }
    private readonly DispatcherTimer _statusTimer;
    private readonly DispatcherTimer _previewDebounceTimer;
    private readonly Action _shutdownApp;
    private string _embedColorHex = "#5865F2";
    private string? _lastRenderedText;
    private CancellationTokenSource? _toastCts;
    private readonly DispatcherTimer _gifAnimTimer;
    private List<BitmapFrame>? _gifPreviewFrames;
    private int _gifFrameIndex;
    private CancellationTokenSource? _aiCts;

    public StudioWindow(Action shutdownApp)
    {
        _shutdownApp = shutdownApp;
        InitializeComponent();
        VersionBadgeText.Text = $"v{UpdateService.CurrentVersionString}";

        SyncSettingsState();
        NewTemplateNameBox.Text = "Мой шаблон";

        _previewDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) };
        _previewDebounceTimer.Tick += (_, _) =>
        {
            _previewDebounceTimer.Stop();
            UpdatePreview();
        };

        ApplyProfileToPreview();
        RefreshCustomTemplates();
        RefreshHistoryCombo();
        UpdateDiscordStatus();
        UpdatePreview();

        _gifAnimTimer = new DispatcherTimer();
        _gifAnimTimer.Tick += (_, _) =>
        {
            if (_gifPreviewFrames == null || _gifPreviewFrames.Count == 0 || !IsVisible) return;
            _gifFrameIndex = (_gifFrameIndex + 1) % _gifPreviewFrames.Count;
            PreviewGifImage.Source = _gifPreviewFrames[_gifFrameIndex];
        };

        _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.0) };
        _statusTimer.Tick += (_, _) =>
        {
            if (IsVisible && WindowState != WindowState.Minimized)
                UpdateDiscordStatus();
        };
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible)
            {
                UpdatePreview();
                UpdateDiscordStatus();
                _statusTimer.Start();
            }
            else
            {
                _statusTimer.Stop();
                _previewDebounceTimer.Stop();
                StopAndClearGifPreview();
                PreviewRichBox.Document = new System.Windows.Documents.FlowDocument();
                _lastRenderedText = null;
                DiscordTextStudio.Native.Win32.TrimWorkingSet();
            }
        };
    }

    public void SyncSettingsState()
    {
        AutoPopupCheck.IsChecked = SettingsService.Current.AutoPopupOnSelection;
        RestoreClipCheck.IsChecked = SettingsService.Current.RestoreClipboard;
        AutoStartCheck.IsChecked = SettingsService.Current.AutoStartWithWindows;
        StartInTrayCheck.IsChecked = SettingsService.Current.StartMinimizedToTray;

        ProfileNameBox.Text = SettingsService.Current.ProfileName;
        BotBadgeCheck.IsChecked = SettingsService.Current.ShowBotBadge;

        AiPreserveWordsCheck.IsChecked = SettingsService.Current.AiPreserveWords;
        AiModelBox.Text = SettingsService.Current.AiModel;
        AiEndpointBox.Text = SettingsService.Current.AiCustomEndpoint;
        AiTrainingBox.Text = SettingsService.Current.AiCustomTrainingPrompt;
        AiKeyBox.Password = SettingsService.GetAiApiKey();
        foreach (ComboBoxItem item in AiProviderCombo.Items)
        {
            if (string.Equals(item.Tag as string, SettingsService.Current.AiProvider, StringComparison.OrdinalIgnoreCase))
            {
                AiProviderCombo.SelectedItem = item;
                break;
            }
        }
        AiEndpointRow.Visibility = string.Equals(SettingsService.Current.AiProvider, "Custom", StringComparison.OrdinalIgnoreCase)
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    public void SelectProfileSection()
    {
        NavProfile.IsChecked = true;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!AllowClose)
        {
            e.Cancel = true;
            Hide();
            return;
        }
        _statusTimer.Stop();
        _previewDebounceTimer.Stop();
        StopAndClearGifPreview();
        _aiCts?.Cancel();
        _toastCts?.Cancel();
        base.OnClosing(e);
    }

    private void OnMinimizeClick(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnMaximizeClick(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void OnCloseWinClick(object sender, RoutedEventArgs e) => Hide();

    private void UpdateDiscordStatus()
    {
        bool found = DiscordDetector.FindAnyDiscordWindow() != null;
        if (found)
        {
            DiscordStatusText.Text = "Discord подключён";
            DiscordStatusText.Foreground = BrushOnlineGreen;
            DiscordStatusDot.Fill = BrushOnlineGreen;
        }
        else
        {
            DiscordStatusText.Text = "Discord не найден";
            DiscordStatusText.Foreground = BrushMutedGray;
            DiscordStatusDot.Fill = BrushDimDot;
        }
    }

    private void OnNavChanged(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;

        DeckFormat.Visibility = NavFormat.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        DeckAnsi.Visibility = NavAnsi.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        DeckTemplates.Visibility = NavTemplates.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        DeckEvents.Visibility = NavEvents.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        DeckWebhook.Visibility = NavWebhook.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        DeckProfile.Visibility = NavProfile.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        DeckSettings.Visibility = NavSettings.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;

        UIElement? active = NavFormat.IsChecked == true ? DeckFormat
            : NavAnsi.IsChecked == true ? DeckAnsi
            : NavTemplates.IsChecked == true ? DeckTemplates
            : NavEvents.IsChecked == true ? DeckEvents
            : NavWebhook.IsChecked == true ? DeckWebhook
            : NavProfile.IsChecked == true ? DeckProfile
            : DeckSettings;

        if (active != null) AnimatePanelIn(active);
    }

    private void OnHeaderProfileClick(object sender, RoutedEventArgs e)
    {
        NavProfile.IsChecked = true;
    }

    private static void AnimatePanelIn(UIElement panel)
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        panel.Opacity = 0;
        panel.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)) { EasingFunction = ease });
        if (panel.RenderTransform is TranslateTransform tt)
        {
            tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(8, 0, TimeSpan.FromMilliseconds(170)) { EasingFunction = ease });
        }
    }

    private async Task ShowToastAsync(string message, bool isError = false)
    {
        _toastCts?.Cancel();
        var cts = new CancellationTokenSource();
        _toastCts = cts;

        try
        {
            StudioToastText.Text = message;
            var accentBrush = isError ? BrushErrorRed : BrushOnlineGreen;
            StudioToast.BorderBrush = accentBrush;
            StudioToast.Background = isError ? BrushToastErrBg : BrushToastOkBg;
            StudioToastText.Foreground = accentBrush;

            StudioToast.Visibility = Visibility.Visible;
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            StudioToast.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)) { EasingFunction = ease });

            await Task.Delay(1800, cts.Token);
            StudioToast.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(220)));
            await Task.Delay(230, cts.Token);
            StudioToast.Visibility = Visibility.Collapsed;
        }
        catch (TaskCanceledException)
        {
            // Superseded by newer toast
        }
    }

    private void OnSettingChanged(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        SettingsService.Current.AutoPopupOnSelection = AutoPopupCheck.IsChecked == true;
        SettingsService.Current.RestoreClipboard = RestoreClipCheck.IsChecked == true;
        SettingsService.Current.StartMinimizedToTray = StartInTrayCheck.IsChecked == true;
        SettingsService.Save();
    }

    private void OnAutoStartChanged(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        SettingsService.SetAutoStart(AutoStartCheck.IsChecked == true);
    }

    private void OnEditorTextChanged(object sender, TextChangedEventArgs e)
    {
        _previewDebounceTimer.Stop();
        _previewDebounceTimer.Start();
    }

    private void UpdatePreview()
    {
        var text = EditorBox.Text ?? string.Empty;
        if (!string.Equals(text, _lastRenderedText, StringComparison.Ordinal))
        {
            _lastRenderedText = text;
            PreviewRichBox.Document = DiscordPreviewRenderer.Render(text);

            int len = text.Length;
            CharCountText.Text = $"{len} / 2000 символов (Nitro: 4000)";
            if (len > 4000)
                CharCountText.Foreground = BrushErrorRed;
            else if (len > 2000)
                CharCountText.Foreground = BrushWarnYellow;
            else
                CharCountText.Foreground = BrushMutedGray;
        }

        UpdateEmbedPreview();
    }

    private void UpdateEmbedPreview()
    {
        if (EmbedPreviewToggle == null) return;
        if (EmbedPreviewToggle.IsChecked == true)
        {
            PreviewEmbedCard.Visibility = Visibility.Visible;
            PreviewEmbedTitle.Text = string.IsNullOrWhiteSpace(EmbedTitleBox.Text) ? "Без заголовка" : EmbedTitleBox.Text;
            PreviewEmbedDesc.Text = EditorBox.Text;
            PreviewEmbedFooter.Text = EmbedFooterBox.Text;
            try
            {
                PreviewEmbedCard.BorderBrush = new SolidColorBrush((WpfColor)System.Windows.Media.ColorConverter.ConvertFromString(_embedColorHex));
            }
            catch { }
        }
        else
        {
            PreviewEmbedCard.Visibility = Visibility.Collapsed;
        }
    }

    private void OnEmbedChanged(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        UpdateEmbedPreview();
    }

    private void OnEmbedColorClick(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.Tag is string hex)
        {
            _embedColorHex = hex;
            EmbedPreviewToggle.IsChecked = true;
            UpdateEmbedPreview();
        }
    }

    private async void OnSendWebhookClick(object sender, RoutedEventArgs e)
    {
        var url = WebhookUrlBox.Text?.Trim();
        if (string.IsNullOrEmpty(url) || !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            _ = ShowToastAsync("Укажи корректный Discord Webhook URL", isError: true);
            return;
        }

        int colorInt = Convert.ToInt32(_embedColorHex.TrimStart('#'), 16);
        var payload = new
        {
            username = string.IsNullOrWhiteSpace(SettingsService.Current.ProfileName) ? "Discord Text Studio" : SettingsService.Current.ProfileName,
            embeds = new[]
            {
                new
                {
                    title = EmbedTitleBox.Text ?? string.Empty,
                    description = EditorBox.Text ?? string.Empty,
                    color = colorInt,
                    footer = string.IsNullOrWhiteSpace(EmbedFooterBox.Text) ? null : new { text = EmbedFooterBox.Text }
                }
            }
        };

        try
        {
            var json = JsonSerializer.Serialize(payload);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var resp = await NetHttp.PostAsync(url, content);
            if (resp.IsSuccessStatusCode)
                _ = ShowToastAsync("Embed отправлен через Webhook");
            else
                _ = ShowToastAsync($"Ошибка Webhook: HTTP {(int)resp.StatusCode}", isError: true);
        }
        catch (Exception ex)
        {
            _ = ShowToastAsync($"Ошибка сети: {ex.Message}", isError: true);
        }
    }

    // Profile & Avatar
    private void OnProfileChanged(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        SettingsService.Current.ProfileName = string.IsNullOrWhiteSpace(ProfileNameBox.Text) ? "Ты" : ProfileNameBox.Text.Trim();
        SettingsService.Current.ShowBotBadge = BotBadgeCheck.IsChecked == true;
        SettingsService.Save();
        ApplyProfileToPreview();
    }

    private void OnRoleColorClick(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.Tag is string hex)
        {
            SettingsService.Current.ProfileRoleColor = hex;
            SettingsService.Save();
            ApplyProfileToPreview();
        }
    }

    private void OnAvatarCircleClick(object sender, MouseButtonEventArgs e) => OnPickAvatarClick(sender, e);

    private void OnPickAvatarClick(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Выбери картинку для аватарки",
            Filter = "Изображения|*.png;*.jpg;*.jpeg;*.webp;*.bmp"
        };
        if (dlg.ShowDialog() == true)
        {
            SettingsService.Current.ProfileAvatarPath = dlg.FileName;
            SettingsService.Save();
            ApplyProfileToPreview();
            _ = ShowToastAsync("Аватарка обновлена");
        }
    }

    private async void OnPasteAvatarClipboardClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var avatarDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "DiscordTextStudio");
            Directory.CreateDirectory(avatarDir);
            var targetFile = Path.Combine(avatarDir, "avatar_clipboard.png");

            if (System.Windows.Clipboard.ContainsImage())
            {
                var img = System.Windows.Clipboard.GetImage();
                if (img != null)
                {
                    var encoder = new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(img));
                    await using (var fs = File.Create(targetFile))
                    {
                        encoder.Save(fs);
                    }
                    SettingsService.Current.ProfileAvatarPath = targetFile;
                    SettingsService.Save();
                    ApplyProfileToPreview();
                    _ = ShowToastAsync("Аватарка вставлена из буфера");
                    return;
                }
            }

            if (System.Windows.Clipboard.ContainsText())
            {
                var url = System.Windows.Clipboard.GetText().Trim();
                if (url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                    url.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
                {
                    var bytes = await NetHttp.GetByteArrayAsync(url);
                    await File.WriteAllBytesAsync(targetFile, bytes);
                    SettingsService.Current.ProfileAvatarPath = targetFile;
                    SettingsService.Save();
                    ApplyProfileToPreview();
                    _ = ShowToastAsync("Аватарка загружена по ссылке");
                    return;
                }
            }

            _ = ShowToastAsync("В буфере нет картинки или ссылки", isError: true);
        }
        catch
        {
            _ = ShowToastAsync("Не удалось прочитать аватарку из буфера", isError: true);
        }
    }

    private void OnResetAvatarClick(object sender, RoutedEventArgs e)
    {
        SettingsService.Current.ProfileAvatarPath = string.Empty;
        SettingsService.Save();
        ApplyProfileToPreview();
        _ = ShowToastAsync("Аватарка сброшена");
    }

    private void ApplyProfileToPreview()
    {
        var name = string.IsNullOrWhiteSpace(SettingsService.Current.ProfileName) ? "Ты" : SettingsService.Current.ProfileName;
        var initials = name.Length >= 2 ? name[..2].ToUpperInvariant() : name.ToUpperInvariant();

        PreviewUserName.Text = name;
        PreviewAvatarInitials.Text = initials;
        HeaderProfileName.Text = name;
        HeaderAvatarInitials.Text = initials;
        PreviewAppBadge.Visibility = SettingsService.Current.ShowBotBadge ? Visibility.Visible : Visibility.Collapsed;

        try
        {
            PreviewUserName.Foreground = new SolidColorBrush((WpfColor)System.Windows.Media.ColorConverter.ConvertFromString(SettingsService.Current.ProfileRoleColor));
        }
        catch
        {
            PreviewUserName.Foreground = System.Windows.Media.Brushes.White;
        }

        var avatarPath = SettingsService.Current.ProfileAvatarPath;
        if (!string.IsNullOrWhiteSpace(avatarPath) && File.Exists(avatarPath))
        {
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.DecodePixelWidth = 128;
                bmp.UriSource = new Uri(avatarPath, UriKind.Absolute);
                bmp.EndInit();
                bmp.Freeze();

                PreviewAvatarBrush.ImageSource = bmp;
                PreviewAvatarImageEllipse.Visibility = Visibility.Visible;
                PreviewAvatarFallback.Visibility = Visibility.Collapsed;
                PreviewAvatarInitials.Visibility = Visibility.Collapsed;

                HeaderAvatarBrush.ImageSource = bmp;
                HeaderAvatarImageEllipse.Visibility = Visibility.Visible;
                HeaderAvatarFallback.Visibility = Visibility.Collapsed;
                HeaderAvatarInitials.Visibility = Visibility.Collapsed;
                return;
            }
            catch
            {
                // Fallback to initials
            }
        }

        PreviewAvatarImageEllipse.Visibility = Visibility.Collapsed;
        PreviewAvatarFallback.Visibility = Visibility.Visible;
        PreviewAvatarInitials.Visibility = Visibility.Visible;

        HeaderAvatarImageEllipse.Visibility = Visibility.Collapsed;
        HeaderAvatarFallback.Visibility = Visibility.Visible;
        HeaderAvatarInitials.Visibility = Visibility.Visible;
    }

    private void OnFormatClick(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button btn || btn.Tag is not string tag) return;
        if (!Enum.TryParse<FormatAction>(tag, out var action)) return;

        string? clipHint = null;
        if (action == FormatAction.MaskedLink)
        {
            try { if (System.Windows.Clipboard.ContainsText()) clipHint = System.Windows.Clipboard.GetText(); } catch { }
        }

        ApplyToSelection(sel => DiscordMarkdown.Apply(sel, action, clipHint));
    }

    private void OnUnicodeStyleClick(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button btn || btn.Tag is not string tag) return;
        if (!Enum.TryParse<UnicodeTextStyle>(tag, out var style)) return;

        ApplyToSelection(sel => DiscordMarkdown.ApplyUnicodeStyle(sel, style));
    }

    private void OnAnsiClick(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button btn || btn.Tag is not string tag) return;
        if (!Enum.TryParse<AnsiColor>(tag, out var color)) return;

        bool bold = AnsiBoldCheck.IsChecked == true;
        bool underline = AnsiUnderlineCheck.IsChecked == true;
        bool insideAnsiBlock = IsCursorInsideAnsiBlock();

        ApplyToSelection(sel =>
        {
            var text = string.IsNullOrEmpty(sel) ? "цветной текст" : sel;
            return DiscordMarkdown.WrapAnsi(text, color, bold: bold, underline: underline, wrapInCodeBlock: !insideAnsiBlock);
        });
    }

    private void OnAnsiBgClick(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button btn || btn.Tag is not string tag) return;
        if (!Enum.TryParse<AnsiBgColor>(tag, out var bg)) return;

        bool bold = AnsiBoldCheck.IsChecked == true;
        bool underline = AnsiUnderlineCheck.IsChecked == true;
        bool insideAnsiBlock = IsCursorInsideAnsiBlock();
        var fg = bg == AnsiBgColor.White ? AnsiColor.Gray : AnsiColor.White;

        ApplyToSelection(sel =>
        {
            var text = string.IsNullOrEmpty(sel) ? "выделенный текст" : sel;
            return DiscordMarkdown.WrapAnsi(text, fg, bg: bg, bold: bold, underline: underline, wrapInCodeBlock: !insideAnsiBlock);
        });
    }

    private void OnAnsiRainbowClick(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button btn || btn.Tag is not string tag) return;
        if (!Enum.TryParse<AnsiRainbowPalette>(tag, out var palette)) return;

        bool bold = AnsiBoldCheck.IsChecked == true;
        bool underline = AnsiUnderlineCheck.IsChecked == true;
        bool byWord = AnsiRainbowByWordCheck.IsChecked == true;
        bool insideAnsiBlock = IsCursorInsideAnsiBlock();
        bool autoSwitchedToWord = false;

        ApplyToSelection(sel =>
        {
            var text = string.IsNullOrEmpty(sel) ? "радужный текст" : sel;
            if (!byWord)
            {
                int nonWs = text.Count(c => !char.IsWhiteSpace(c));
                if (nonWs > 150)
                {
                    byWord = true;
                    autoSwitchedToWord = true;
                }
            }
            return DiscordMarkdown.WrapAnsiRainbow(text, palette, byWord: byWord, bold: bold, underline: underline, wrapInCodeBlock: !insideAnsiBlock);
        });

        if (autoSwitchedToWord)
        {
            _ = ShowToastAsync("Текст >150 симв. — включён режим «По словам» для лимита 2000");
        }
    }

    private void OnPreviewRainbowGifClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var text = string.IsNullOrWhiteSpace(EditorBox.SelectedText) ? EditorBox.Text : EditorBox.SelectedText;
            bool fast = GifFastCheck.IsChecked == true;
            var bytes = RainbowGifService.RenderRainbowGifBytes(
                text ?? string.Empty,
                GetSelectedGifPalette(),
                neonCard: GifNeonCardCheck.IsChecked == true,
                fast: fast);
            ShowGifPreview(bytes, fast ? 40 : 50);
            _ = ShowToastAsync("Предпросмотр GIF обновлён");
        }
        catch (Exception ex)
        {
            _ = ShowToastAsync($"Ошибка превью GIF: {ex.Message}", isError: true);
        }
    }

    private void OnCloseGifPreviewClick(object sender, RoutedEventArgs e) => StopAndClearGifPreview();

    private void ShowGifPreview(byte[] gifBytes, int intervalMs)
    {
        StopAndClearGifPreview();
        using var ms = new MemoryStream(gifBytes);
        var decoder = new GifBitmapDecoder(ms, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        if (decoder.Frames.Count == 0) return;

        _gifPreviewFrames = decoder.Frames.ToList();
        _gifFrameIndex = 0;
        PreviewGifImage.Source = _gifPreviewFrames[0];
        PreviewGifCard.Visibility = Visibility.Visible;
        _gifAnimTimer.Interval = TimeSpan.FromMilliseconds(intervalMs);
        _gifAnimTimer.Start();
    }

    private void StopAndClearGifPreview()
    {
        _gifAnimTimer?.Stop();
        PreviewGifCard.Visibility = Visibility.Collapsed;
        PreviewGifImage.Source = null;
        _gifPreviewFrames = null;
    }

    private AnsiRainbowPalette GetSelectedGifPalette()
    {
        if (GifPaletteCombo.SelectedItem is ComboBoxItem item && item.Tag is string tag
            && Enum.TryParse<AnsiRainbowPalette>(tag, out var palette))
            return palette;
        return AnsiRainbowPalette.Rainbow;
    }

    private string BuildCurrentRainbowGifTempFile()
    {
        var text = string.IsNullOrWhiteSpace(EditorBox.SelectedText) ? EditorBox.Text : EditorBox.SelectedText;
        return RainbowGifService.GenerateRainbowGifToTempFile(
            text ?? string.Empty,
            GetSelectedGifPalette(),
            neonCard: GifNeonCardCheck.IsChecked == true,
            fast: GifFastCheck.IsChecked == true);
    }

    private async void OnCopyRainbowGifClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var path = BuildCurrentRainbowGifTempFile();
            if (await ClipboardFormatter.TrySetClipboardFileAsync(path))
                _ = ShowToastAsync("GIF скопирован! Нажми Ctrl+V в Discord");
            else
                _ = ShowToastAsync("Не удалось скопировать GIF в буфер", isError: true);
        }
        catch (Exception ex)
        {
            _ = ShowToastAsync($"Ошибка GIF: {ex.Message}", isError: true);
        }
    }

    private async void OnPasteRainbowGifClick(object sender, RoutedEventArgs e)
    {
        var hwnd = DiscordDetector.FindAnyDiscordWindow();
        if (hwnd is null || hwnd.Value == IntPtr.Zero)
        {
            _ = ShowToastAsync("Окно Discord не найдено", isError: true);
            return;
        }

        try
        {
            var path = BuildCurrentRainbowGifTempFile();
            if (await ClipboardFormatter.PasteFileIntoDiscordAsync(hwnd.Value, path))
                _ = ShowToastAsync("Анимированный GIF вставлен в Discord!");
            else
                _ = ShowToastAsync("Не удалось вставить GIF в Discord", isError: true);
        }
        catch (Exception ex)
        {
            _ = ShowToastAsync($"Ошибка GIF: {ex.Message}", isError: true);
        }
    }

    private void OnSaveRainbowGifClick(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Сохранить анимированный GIF",
            Filter = "GIF Image (*.gif)|*.gif",
            FileName = $"rainbow_{DateTime.Now:yyyyMMdd_HHmm}.gif"
        };
        if (dlg.ShowDialog() != true) return;

        try
        {
            var text = string.IsNullOrWhiteSpace(EditorBox.SelectedText) ? EditorBox.Text : EditorBox.SelectedText;
            var bytes = RainbowGifService.RenderRainbowGifBytes(
                text ?? string.Empty,
                GetSelectedGifPalette(),
                neonCard: GifNeonCardCheck.IsChecked == true,
                fast: GifFastCheck.IsChecked == true);
            System.IO.File.WriteAllBytes(dlg.FileName, bytes);
            _ = ShowToastAsync("GIF сохранён!");
        }
        catch (Exception ex)
        {
            _ = ShowToastAsync($"Ошибка сохранения GIF: {ex.Message}", isError: true);
        }
    }

    private bool IsCursorInsideAnsiBlock()
    {
        int caret = EditorBox.SelectionStart;
        var before = EditorBox.Text[..Math.Min(caret, EditorBox.Text.Length)];
        int lastOpen = before.LastIndexOf("```ansi", StringComparison.OrdinalIgnoreCase);
        if (lastOpen < 0) return false;
        int lastClose = before.LastIndexOf("```", StringComparison.Ordinal);
        return lastClose <= lastOpen;
    }

    private void OnQuickTimestamp(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button btn || btn.Tag is not string minStr) return;
        if (!int.TryParse(minStr, out int minutes)) return;

        var style = (TsStyleCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "R";
        var ts = DiscordMarkdown.FormatTimestamp(DateTimeOffset.Now.AddMinutes(minutes), style);
        InsertAtCursor(ts);
    }

    private void OnTemplateClick(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button btn || btn.Tag is not string key) return;

        string snippet = key switch
        {
            "announcement" =>
                "# Важное объявление\n" +
                "> Краткая суть новости в одном-двух предложениях.\n\n" +
                "**Что изменилось:**\n" +
                "- Первый пункт\n" +
                "- Второй пункт\n\n" +
                "✦ ────── • ────── ✦\n" +
                "-# Если есть вопросы — пиши в поддержку",
            "rules" =>
                "## Правила сервера\n" +
                "1. **Уважение** — без оскорблений и токсичности.\n" +
                "2. **Без спама** — не флуди в общих каналах.\n" +
                "3. **Контент** — соблюдай тематику каналов.\n" +
                "-# Незнание правил не освобождает от ответственности.",
            "changelog" =>
                "## Обновление v1.0\n" +
                "```diff\n+ Добавлен новый функционал\n~ Улучшена стабильность\n- Удалены устаревшие модули\n```\n" +
                $"-# Опубликовано {DiscordMarkdown.FormatTimestamp(DateTimeOffset.Now, "R")}",
            "recruit" =>
                "# Набор в команду\n" +
                "Ищем активных участников на роль **Модератора / Хелпера**!\n\n" +
                "**Требования:**\n" +
                "- Возраст `16+` и знание правил\n" +
                "- Онлайн от `2 часов` в день\n\n" +
                "> Подать заявку можно через тикет или в ЛС.\n" +
                "-# Актуально до конца недели",
            "event" =>
                "# Розыгрыш / Ивент\n" +
                $"Старт уже {DiscordMarkdown.FormatTimestamp(DateTimeOffset.Now.AddHours(2), "R")}!\n\n" +
                "╭────── ✦ ──────╮\n" +
                "**Главный приз: Nitro / Роль**\n" +
                "╰────── ✦ ──────╯\n" +
                "-# Нажми на реакцию ниже, чтобы участвовать",
            "div1" => "\n✦ ────── • ────── ✦\n",
            "div2" => "\n▬▬ι══════════════ﺤ\n",
            _ => string.Empty
        };

        if (key is "div1" or "div2")
            InsertAtCursor(snippet);
        else
        {
            EditorBox.Text = snippet;
            EditorBox.Focus();
        }
    }

    private void OnInsertPlaceholderSkeleton(object sender, RoutedEventArgs e)
    {
        EditorBox.Text =
            "╭────── ✦ ──────╮\n" +
            "# Заголовок поста\n" +
            "╰────── ✦ ──────╯\n\n" +
            "{text}\n\n" +
            "✦ ────── • ────── ✦\n" +
            "-# Опубликовано {date}";
        EditorBox.Focus();
    }

    private void OnSaveCustomTemplateClick(object sender, RoutedEventArgs e)
    {
        var name = NewTemplateNameBox.Text?.Trim();
        var content = EditorBox.Text;
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(content)) return;

        SettingsService.SaveCustomTemplate(name, "Пользовательский", content);
        RefreshCustomTemplates();
        _ = ShowToastAsync($"Шаблон «{name}» сохранён");
    }

    private void OnExportTemplatesClick(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            FileName = "discord-templates.json",
            Filter = "JSON файлы|*.json"
        };
        if (dlg.ShowDialog() == true)
        {
            File.WriteAllText(dlg.FileName, SettingsService.ExportTemplatesJson());
            _ = ShowToastAsync("Шаблоны экспортированы");
        }
    }

    private void OnImportTemplatesClick(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "JSON файлы|*.json" };
        if (dlg.ShowDialog() == true)
        {
            try
            {
                int added = SettingsService.ImportTemplatesJson(File.ReadAllText(dlg.FileName));
                RefreshCustomTemplates();
                _ = ShowToastAsync($"Импортировано: {added}");
            }
            catch
            {
                _ = ShowToastAsync("Неверный JSON-файл", isError: true);
            }
        }
    }

    private void RefreshHistoryCombo()
    {
        HistoryCombo.Items.Clear();
        foreach (var item in SettingsService.Current.RecentHistory)
        {
            var oneLine = item.Replace("\r", " ").Replace("\n", " ");
            var label = oneLine.Length > 48 ? oneLine[..48] + "…" : oneLine;
            HistoryCombo.Items.Add(new ComboBoxItem { Content = label, Tag = item });
        }
        if (HistoryCombo.Items.Count > 0)
            HistoryCombo.SelectedIndex = 0;
    }

    private void OnLoadHistoryClick(object sender, RoutedEventArgs e)
    {
        if (HistoryCombo.SelectedItem is ComboBoxItem item && item.Tag is string text)
        {
            LoadText(text);
            _ = ShowToastAsync("Восстановлено из истории");
        }
    }

    private EventStylePreset GetSelectedEventPreset()
    {
        if (EventPresetCombo.SelectedItem is ComboBoxItem item && item.Tag is string tag
            && Enum.TryParse<EventStylePreset>(tag, out var preset))
            return preset;
        return EventStylePreset.Dispatch;
    }

    private void OnAutoFormatEventClick(object sender, RoutedEventArgs e)
    {
        var raw = EditorBox.Text;
        if (string.IsNullOrWhiteSpace(raw))
        {
            _ = ShowToastAsync("Вставь текст сводки в редактор", isError: true);
            return;
        }

        var preset = GetSelectedEventPreset();
        bool boldTheses = EventBoldThesesCheck.IsChecked == true;
        var formatted = EventMasterService.AutoFormatEvent(raw, preset, boldTheses);
        LoadText(formatted);
        _ = ShowToastAsync("Сводка оформлена!");
    }

    private void OnToggleEventFieldsClick(object sender, RoutedEventArgs e)
    {
        AiConfigPanel.Visibility = Visibility.Collapsed;
        EventFieldsPanel.Visibility = EventFieldsPanel.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnBuildEventFromFieldsClick(object sender, RoutedEventArgs e)
    {
        var built = EventMasterService.BuildFromFields(
            EventHeadBox.Text,
            EventMetaBox.Text,
            EventLeadBox.Text,
            EventBodyBox.Text,
            GetSelectedEventPreset(),
            EventBoldThesesCheck.IsChecked == true);

        if (string.IsNullOrWhiteSpace(built))
        {
            _ = ShowToastAsync("Заполни хотя бы заголовок или текст", isError: true);
            return;
        }

        LoadText(built);
        EventFieldsPanel.Visibility = Visibility.Collapsed;
        _ = ShowToastAsync("Ивент-пост собран!");
    }

    private void OnSplitEventClick(object sender, RoutedEventArgs e)
    {
        EventChunksPanel.Children.Clear();
        var text = EditorBox.Text;
        if (string.IsNullOrWhiteSpace(text))
        {
            EventChunksPanel.Visibility = Visibility.Collapsed;
            return;
        }

        var chunks = EventMasterService.SplitForDiscord(text, 1950);
        if (chunks.Count <= 1)
        {
            EventChunksPanel.Visibility = Visibility.Collapsed;
            _ = ShowToastAsync("Текст уже помещается в 1 сообщение (<= 1950 симв.)");
            return;
        }

        var btnStyle = (Style)FindResource("ToolBtn");
        for (int i = 0; i < chunks.Count; i++)
        {
            int partNum = i + 1;
            string partText = chunks[i];
            var btn = new System.Windows.Controls.Button
            {
                Style = btnStyle,
                Padding = new Thickness(9, 4, 9, 4),
                Content = $"Копировать {partNum}/{chunks.Count} ({partText.Length})",
                ToolTip = "Скопировать эту часть в буфер (ПКМ: сразу вставить в Discord)"
            };
            btn.Click += async (_, _) =>
            {
                await ClipboardFormatter.TrySetClipboardTextAsync(partText);
                _ = ShowToastAsync($"Часть {partNum}/{chunks.Count} скопирована!");
            };
            btn.MouseRightButtonUp += async (_, _) =>
            {
                var hwnd = DiscordDetector.FindAnyDiscordWindow();
                if (hwnd != null)
                {
                    await ClipboardFormatter.PasteTextIntoDiscordAsync(hwnd.Value, partText);
                    _ = ShowToastAsync($"Часть {partNum}/{chunks.Count} вставлена в Discord!");
                }
            };
            EventChunksPanel.Children.Add(btn);
        }
        EventChunksPanel.Visibility = Visibility.Visible;
        _ = ShowToastAsync($"Разбито на {chunks.Count} части(ей)");
    }

    private void OnToggleAiConfigClick(object sender, RoutedEventArgs e)
    {
        EventFieldsPanel.Visibility = Visibility.Collapsed;
        AiConfigPanel.Visibility = AiConfigPanel.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnAiProviderChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded) return;
        if (AiProviderCombo.SelectedItem is ComboBoxItem item && item.Tag is string provider)
        {
            AiModelBox.Text = EventMasterService.GetDefaultModel(provider);
            AiEndpointRow.Visibility = string.Equals(provider, "Custom", StringComparison.OrdinalIgnoreCase)
                ? Visibility.Visible
                : Visibility.Collapsed;
        }
    }

    private void SaveCurrentAiConfigFromInputs()
    {
        var provider = (AiProviderCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "Gemini";
        SettingsService.Current.AiProvider = provider;
        SettingsService.Current.AiModel = string.IsNullOrWhiteSpace(AiModelBox.Text)
            ? EventMasterService.GetDefaultModel(provider)
            : AiModelBox.Text.Trim();
        SettingsService.Current.AiCustomEndpoint = AiEndpointBox.Text?.Trim() ?? string.Empty;
        SettingsService.Current.AiCustomTrainingPrompt = AiTrainingBox.Text?.Trim() ?? string.Empty;
        SettingsService.Current.AiPreserveWords = AiPreserveWordsCheck.IsChecked == true;
        SettingsService.SetAiApiKey(AiKeyBox.Password);
    }

    private void OnSaveAiConfigClick(object sender, RoutedEventArgs e)
    {
        SaveCurrentAiConfigFromInputs();
        AiConfigPanel.Visibility = Visibility.Collapsed;
        _ = ShowToastAsync("Ключ (DPAPI) и обучение ИИ сохранены!");
    }

    private async void OnAiFormatEventClick(object sender, RoutedEventArgs e)
    {
        if (_aiCts != null)
        {
            _aiCts.Cancel();
            return;
        }

        SaveCurrentAiConfigFromInputs();
        var raw = EditorBox.Text;
        if (string.IsNullOrWhiteSpace(raw))
        {
            _ = ShowToastAsync("Вставь исходный текст в редактор", isError: true);
            return;
        }

        if (string.IsNullOrWhiteSpace(SettingsService.GetAiApiKey()) &&
            !string.Equals(SettingsService.Current.AiProvider, "Custom", StringComparison.OrdinalIgnoreCase))
        {
            AiConfigPanel.Visibility = Visibility.Visible;
            _ = ShowToastAsync("Сначала вставь API-ключ в настройках ИИ", isError: true);
            return;
        }

        _aiCts = new CancellationTokenSource();
        AiFormatBtnText.Text = "ИИ оформляет... (отмена)";
        try
        {
            var res = await EventMasterService.FormatWithAiAsync(
                raw,
                GetSelectedEventPreset(),
                AiPreserveWordsCheck.IsChecked == true,
                AiTrainingBox.Text,
                _aiCts.Token);

            if (res.Success)
            {
                SettingsService.AddHistory(raw);
                RefreshHistoryCombo();
                LoadText(res.Output);
                _ = ShowToastAsync("ИИ оформил пост!");
            }
            else
            {
                _ = ShowToastAsync(res.ErrorMessage, isError: true);
            }
        }
        finally
        {
            _aiCts?.Dispose();
            _aiCts = null;
            AiFormatBtnText.Text = "Оформить через ИИ";
        }
    }

    private void RefreshCustomTemplates()
    {
        CustomTemplatesPanel.Children.Clear();
        if (SettingsService.Current.CustomTemplates.Count == 0)
        {
            CustomTemplatesPanel.Children.Add(new TextBlock
            {
                Text = "Пока нет своих шаблонов. Напиши макет и нажми «Сохранить».",
                Foreground = new SolidColorBrush((WpfColor)System.Windows.Media.ColorConverter.ConvertFromString("#6D727B")),
                FontSize = 11.5,
                TextWrapping = TextWrapping.Wrap
            });
            return;
        }

        var btnStyle = (Style)FindResource("ToolBtn");
        foreach (var tpl in SettingsService.Current.CustomTemplates)
        {
            var container = new StackPanel
            {
                Orientation = System.Windows.Controls.Orientation.Horizontal,
                Margin = new Thickness(0, 0, 6, 5)
            };

            var applyBtn = new System.Windows.Controls.Button
            {
                Style = btnStyle,
                Margin = new Thickness(0),
                Content = tpl.Name,
                ToolTip = tpl.Content.Contains("{text}", StringComparison.Ordinal)
                    ? "Обернуть текущий текст в этот шаблон"
                    : "Вставить шаблон в редактор"
            };
            var capturedTpl = tpl;
            applyBtn.Click += (_, _) =>
            {
                var current = EditorBox.SelectionLength > 0 ? EditorBox.SelectedText : EditorBox.Text;
                EditorBox.Text = capturedTpl.Content.Contains("{text}", StringComparison.Ordinal)
                    ? DiscordMarkdown.ApplyTemplate(capturedTpl.Content, current)
                    : DiscordMarkdown.ApplyTemplate(capturedTpl.Content, string.Empty);
                EditorBox.Focus();
            };

            var delBtn = new System.Windows.Controls.Button
            {
                Style = btnStyle,
                Margin = new Thickness(2, 0, 0, 0),
                Padding = new Thickness(7, 5, 7, 5),
                Content = "×",
                Foreground = new SolidColorBrush((WpfColor)System.Windows.Media.ColorConverter.ConvertFromString("#F23F43")),
                ToolTip = "Удалить шаблон"
            };
            delBtn.Click += (_, _) =>
            {
                SettingsService.DeleteCustomTemplate(capturedTpl.Name);
                RefreshCustomTemplates();
            };

            container.Children.Add(applyBtn);
            container.Children.Add(delBtn);
            CustomTemplatesPanel.Children.Add(container);
        }
    }

    public void LoadText(string text)
    {
        EditorBox.Text = text;
        EditorBox.SelectionStart = 0;
        EditorBox.SelectionLength = text.Length;
        EditorBox.Focus();
    }

    private async void OnPullFromDiscordClick(object sender, RoutedEventArgs e)
    {
        var hwnd = DiscordDetector.FindAnyDiscordWindow();
        if (hwnd == null)
        {
            _ = ShowToastAsync("Окно Discord не найдено", isError: true);
            return;
        }

        var captured = await ClipboardFormatter.CaptureSelectionFromDiscordAsync(
            hwnd.Value,
            SettingsService.Current.RestoreClipboard);

        Activate();
        if (!string.IsNullOrEmpty(captured))
        {
            LoadText(captured);
            _ = ShowToastAsync("Текст загружен из Discord");
        }
        else
        {
            _ = ShowToastAsync("В Discord не выделен текст", isError: true);
        }
    }

    private async void OnCheckUpdatesClick(object sender, RoutedEventArgs e)
    {
        CheckUpdatesBtn.IsEnabled = false;
        CheckUpdatesLabel.Text = "Проверка...";

        var result = await UpdateService.CheckForUpdatesAsync();
        if (!result.IsSuccess)
        {
            CheckUpdatesLabel.Text = "Обновления";
            CheckUpdatesBtn.IsEnabled = true;
            _ = ShowToastAsync("Ошибка проверки обновлений", isError: true);
            return;
        }

        if (!result.UpdateAvailable)
        {
            CheckUpdatesLabel.Text = $"Актуально v{result.CurrentVersion}";
            await Task.Delay(2400);
            CheckUpdatesLabel.Text = "Обновления";
            CheckUpdatesBtn.IsEnabled = true;
            return;
        }

        var answer = System.Windows.MessageBox.Show(
            $"Доступна новая версия v{result.LatestVersion} (у вас v{result.CurrentVersion}).\n\n" +
            $"{(string.IsNullOrWhiteSpace(result.ReleaseNotes) ? "" : result.ReleaseNotes + "\n\n")}" +
            "Скачать и установить обновление сейчас?",
            "Доступно обновление",
            MessageBoxButton.YesNo,
            MessageBoxImage.Information);

        if (answer != MessageBoxResult.Yes)
        {
            CheckUpdatesLabel.Text = $"Доступна v{result.LatestVersion}";
            CheckUpdatesBtn.IsEnabled = true;
            return;
        }

        if (string.IsNullOrEmpty(result.DownloadUrl) || !UpdateService.CanWriteToInstallDirectory())
        {
            if (!UpdateService.CanWriteToInstallDirectory())
            {
                System.Windows.MessageBox.Show(
                    "Нет прав на запись в папку установки. Открою страницу релиза для ручного обновления.",
                    "Права доступа",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            if (!string.IsNullOrEmpty(result.ReleaseUrl))
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = result.ReleaseUrl,
                    UseShellExecute = true
                });
            }
            CheckUpdatesLabel.Text = "Обновления";
            CheckUpdatesBtn.IsEnabled = true;
            return;
        }

        var progress = new Progress<int>(pct => CheckUpdatesLabel.Text = $"Загрузка {pct}%");
        bool ok = await UpdateService.DownloadAndApplyUpdateAsync(result.DownloadUrl, progress, _shutdownApp);
        if (!ok)
        {
            _ = ShowToastAsync("Ошибка установки обновления", isError: true);
            CheckUpdatesLabel.Text = "Обновления";
            CheckUpdatesBtn.IsEnabled = true;
        }
    }

    private void OnClearClick(object sender, RoutedEventArgs e)
    {
        EditorBox.Clear();
        EditorBox.Focus();
    }

    private async void OnCopyClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(EditorBox.Text)) return;
        SettingsService.AddHistory(EditorBox.Text);
        RefreshHistoryCombo();
        await ClipboardFormatter.TrySetClipboardTextAsync(EditorBox.Text);
        _ = ShowToastAsync("Скопировано в буфер");
    }

    private async void OnPasteToDiscordClick(object sender, RoutedEventArgs e)
    {
        var text = EditorBox.Text;
        if (string.IsNullOrEmpty(text)) return;

        SettingsService.AddHistory(text);
        RefreshHistoryCombo();

        var hwnd = DiscordDetector.FindAnyDiscordWindow();
        if (hwnd == null)
        {
            await ClipboardFormatter.TrySetClipboardTextAsync(text);
            _ = ShowToastAsync("Discord не найден — скопировано в буфер", isError: true);
            return;
        }

        await ClipboardFormatter.PasteTextIntoDiscordAsync(hwnd.Value, text);
    }

    private void ApplyToSelection(Func<string, string> transform)
    {
        var current = EditorBox.Text ?? string.Empty;
        int start = Math.Clamp(EditorBox.SelectionStart, 0, current.Length);
        int len = Math.Clamp(EditorBox.SelectionLength, 0, current.Length - start);
        string selected = EditorBox.SelectedText ?? string.Empty;
        string replaced = transform(selected);

        EditorBox.Text = current.Remove(start, len).Insert(start, replaced);
        EditorBox.SelectionStart = start;
        EditorBox.SelectionLength = replaced.Length;
        EditorBox.Focus();
    }

    private void InsertAtCursor(string text)
    {
        var current = EditorBox.Text ?? string.Empty;
        int start = Math.Clamp(EditorBox.SelectionStart, 0, current.Length);
        int len = Math.Clamp(EditorBox.SelectionLength, 0, current.Length - start);
        EditorBox.Text = current.Remove(start, len).Insert(start, text);
        EditorBox.SelectionStart = start + text.Length;
        EditorBox.SelectionLength = 0;
        EditorBox.Focus();
    }
}
