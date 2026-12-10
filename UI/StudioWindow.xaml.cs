using System.ComponentModel;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DiscordTextStudio.Services;
using Microsoft.Win32;
using WpfBrush = System.Windows.Media.Brush;
using WpfColor = System.Windows.Media.Color;

namespace DiscordTextStudio.UI;

public partial class StudioWindow : Window
{
    private static readonly HttpClient WebhookHttp = new() { Timeout = TimeSpan.FromSeconds(10) };

    public bool AllowClose { get; set; }
    private readonly DispatcherTimer _statusTimer;
    private readonly DispatcherTimer _previewDebounceTimer;
    private readonly Action _shutdownApp;
    private string _embedColorHex = "#5865F2";

    public StudioWindow(Action shutdownApp)
    {
        _shutdownApp = shutdownApp;
        InitializeComponent();
        VersionBadgeText.Text = $"v{UpdateService.CurrentVersionString}";

        AutoPopupCheck.IsChecked = SettingsService.Current.AutoPopupOnSelection;
        RestoreClipCheck.IsChecked = SettingsService.Current.RestoreClipboard;
        AutoStartCheck.IsChecked = SettingsService.Current.AutoStartWithWindows;

        ProfileNameBox.Text = SettingsService.Current.ProfileName;
        BotBadgeCheck.IsChecked = SettingsService.Current.ShowBotBadge;
        NewTemplateNameBox.Text = "Мой шаблон";

        _previewDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(45) };
        _previewDebounceTimer.Tick += (_, _) =>
        {
            _previewDebounceTimer.Stop();
            UpdatePreview();
        };

        ApplyProfileToPreview();
        RefreshCustomTemplates();
        UpdateDiscordStatus();
        UpdatePreview();

        _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
        _statusTimer.Tick += (_, _) =>
        {
            if (IsVisible) UpdateDiscordStatus();
        };
        _statusTimer.Start();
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
        base.OnClosing(e);
    }

    private void UpdateDiscordStatus()
    {
        bool found = DiscordDetector.FindAnyDiscordWindow() != null;
        if (found)
        {
            DiscordStatusText.Text = "● Discord подключён";
            DiscordStatusText.Foreground = new SolidColorBrush((WpfColor)System.Windows.Media.ColorConverter.ConvertFromString("#57F287"));
        }
        else
        {
            DiscordStatusText.Text = "○ Discord не запущен";
            DiscordStatusText.Foreground = new SolidColorBrush((WpfColor)System.Windows.Media.ColorConverter.ConvertFromString("#949BA4"));
        }
    }

    private void OnTabChanged(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        PanelFormat.Visibility = TabFormat.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PanelAnsi.Visibility = TabAnsi.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PanelTemplates.Visibility = TabTemplates.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PanelWebhook.Visibility = TabWebhook.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;

        UIElement? active = TabFormat.IsChecked == true ? PanelFormat
            : TabAnsi.IsChecked == true ? PanelAnsi
            : TabTemplates.IsChecked == true ? PanelTemplates
            : PanelWebhook;

        if (active != null) AnimatePanelIn(active);
    }

    private static void AnimatePanelIn(UIElement panel)
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        panel.Opacity = 0;
        panel.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)) { EasingFunction = ease });
        if (panel.RenderTransform is TranslateTransform tt)
        {
            tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(8, 0, TimeSpan.FromMilliseconds(160)) { EasingFunction = ease });
        }
    }

    private async Task ShowToastAsync(string message)
    {
        StudioToastText.Text = message;
        StudioToast.Visibility = Visibility.Visible;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        StudioToast.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)) { EasingFunction = ease });
        await Task.Delay(1700);
        StudioToast.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(220)));
        await Task.Delay(230);
        StudioToast.Visibility = Visibility.Collapsed;
    }

    private void OnSettingChanged(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        SettingsService.Current.AutoPopupOnSelection = AutoPopupCheck.IsChecked == true;
        SettingsService.Current.RestoreClipboard = RestoreClipCheck.IsChecked == true;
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
        PreviewRichBox.Document = DiscordPreviewRenderer.Render(text);

        int len = text.Length;
        CharCountText.Text = $"{len} / 2000 символов (Nitro: 4000)";
        if (len > 4000)
            CharCountText.Foreground = new SolidColorBrush((WpfColor)System.Windows.Media.ColorConverter.ConvertFromString("#F23F43"));
        else if (len > 2000)
            CharCountText.Foreground = new SolidColorBrush((WpfColor)System.Windows.Media.ColorConverter.ConvertFromString("#F0B232"));
        else
            CharCountText.Foreground = new SolidColorBrush((WpfColor)System.Windows.Media.ColorConverter.ConvertFromString("#949BA4"));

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
            System.Windows.MessageBox.Show("Вставь корректный Discord Webhook URL (https://discord.com/api/webhooks/...)", "Webhook", MessageBoxButton.OK, MessageBoxImage.Information);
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
            using var resp = await WebhookHttp.PostAsync(url, content);
            if (resp.IsSuccessStatusCode)
            {
                System.Windows.MessageBox.Show("Embed успешно отправлен через Webhook!", "Готово", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                System.Windows.MessageBox.Show($"Ошибка отправки: HTTP {(int)resp.StatusCode}", "Webhook", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"Ошибка сети: {ex.Message}", "Webhook", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    // Profile customization
    private void OnToggleProfileEditor(object sender, RoutedEventArgs e)
    {
        ProfileEditorPanel.Visibility = ProfileEditorPanel.Visibility == Visibility.Visible
            ? Visibility.Collapsed
            : Visibility.Visible;
    }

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
        }
    }

    private void OnResetAvatarClick(object sender, RoutedEventArgs e)
    {
        SettingsService.Current.ProfileAvatarPath = string.Empty;
        SettingsService.Save();
        ApplyProfileToPreview();
    }

    private void ApplyProfileToPreview()
    {
        var name = string.IsNullOrWhiteSpace(SettingsService.Current.ProfileName) ? "Ты" : SettingsService.Current.ProfileName;
        PreviewUserName.Text = name;
        PreviewAvatarInitials.Text = name.Length >= 2 ? name[..2].ToUpperInvariant() : name.ToUpperInvariant();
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
                bmp.DecodePixelWidth = 96;
                bmp.UriSource = new Uri(avatarPath, UriKind.Absolute);
                bmp.EndInit();
                bmp.Freeze();

                PreviewAvatarBrush.ImageSource = bmp;
                PreviewAvatarImageEllipse.Visibility = Visibility.Visible;
                PreviewAvatarFallback.Visibility = Visibility.Collapsed;
                PreviewAvatarInitials.Visibility = Visibility.Collapsed;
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
                "# 📢 Важное объявление\n" +
                "> Краткая суть новости в одном-двух предложениях.\n\n" +
                "**Что изменилось:**\n" +
                "- Первый пункт\n" +
                "- Второй пункт\n\n" +
                "✦ ────── • ────── ✦\n" +
                "-# Если есть вопросы — пиши в поддержку",
            "rules" =>
                "## 📜 Правила сервера\n" +
                "1. **Уважение** — без оскорблений и токсичности.\n" +
                "2. **Без спама** — не флуди в общих каналах.\n" +
                "3. **Контент** — соблюдай тематику каналов.\n" +
                "-# Незнание правил не освобождает от ответственности.",
            "changelog" =>
                "## 🛠 Обновление v1.0\n" +
                "```diff\n+ Добавлен новый функционал\n~ Улучшена стабильность\n- Удалены устаревшие модули\n```\n" +
                $"-# Опубликовано {DiscordMarkdown.FormatTimestamp(DateTimeOffset.Now, "R")}",
            "recruit" =>
                "# 👥 Набор в команду\n" +
                "Ищем активных участников на роль **Модератора / Хелпера**!\n\n" +
                "**Требования:**\n" +
                "- Возраст `16+` и знание правил\n" +
                "- Онлайн от `2 часов` в день\n\n" +
                "> Подать заявку можно через тикет или в ЛС.\n" +
                "-# Актуально до конца недели",
            "event" =>
                "# 🎉 Розыгрыш / Ивент\n" +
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
        _ = ShowToastAsync($"✅ Шаблон «{name}» сохранён");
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
        }
    }

    private void OnImportTemplatesClick(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "JSON файлы|*.json"
        };
        if (dlg.ShowDialog() == true)
        {
            try
            {
                int added = SettingsService.ImportTemplatesJson(File.ReadAllText(dlg.FileName));
                RefreshCustomTemplates();
                System.Windows.MessageBox.Show($"Импортировано шаблонов: {added}", "Импорт", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Неверный формат файла: {ex.Message}", "Импорт", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }

    private void RefreshCustomTemplates()
    {
        CustomTemplatesPanel.Children.Clear();
        if (SettingsService.Current.CustomTemplates.Count == 0)
        {
            CustomTemplatesPanel.Children.Add(new TextBlock
            {
                Text = "Пока нет сохранённых шаблонов. Напиши макет и нажми «Сохранить».",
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
                Content = $"⭐ {tpl.Name}",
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
                Padding = new Thickness(6, 5, 6, 5),
                Content = "✕",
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
        if (hwnd == null) return;

        var captured = await ClipboardFormatter.CaptureSelectionFromDiscordAsync(
            hwnd.Value,
            SettingsService.Current.RestoreClipboard);

        Activate();
        if (!string.IsNullOrEmpty(captured))
            LoadText(captured);
    }

    private async void OnCheckUpdatesClick(object sender, RoutedEventArgs e)
    {
        CheckUpdatesBtn.IsEnabled = false;
        CheckUpdatesBtn.Content = "⏳ Проверка...";

        var result = await UpdateService.CheckForUpdatesAsync();
        if (!result.IsSuccess)
        {
            CheckUpdatesBtn.Content = "⚠ Ошибка проверки";
            CheckUpdatesBtn.IsEnabled = true;
            System.Windows.MessageBox.Show(result.Message, "Обновление Discord Text Studio", MessageBoxButton.OK, MessageBoxImage.Warning);
            CheckUpdatesBtn.Content = "🔄 Проверить обновления";
            return;
        }

        if (!result.UpdateAvailable)
        {
            CheckUpdatesBtn.Content = $"✅ Актуально (v{result.CurrentVersion})";
            await Task.Delay(2500);
            CheckUpdatesBtn.Content = "🔄 Проверить обновления";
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
            CheckUpdatesBtn.Content = $"⬆ Доступна v{result.LatestVersion}";
            CheckUpdatesBtn.IsEnabled = true;
            return;
        }

        if (string.IsNullOrEmpty(result.DownloadUrl) || !UpdateService.CanWriteToInstallDirectory())
        {
            if (!UpdateService.CanWriteToInstallDirectory())
            {
                System.Windows.MessageBox.Show(
                    "Нет прав на запись в папку установки (например, Program Files). Открою страницу релиза для ручного обновления.",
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
            CheckUpdatesBtn.Content = "🔄 Проверить обновления";
            CheckUpdatesBtn.IsEnabled = true;
            return;
        }

        var progress = new Progress<int>(pct => CheckUpdatesBtn.Content = $"⬇ Загрузка {pct}%");
        bool ok = await UpdateService.DownloadAndApplyUpdateAsync(result.DownloadUrl, progress, _shutdownApp);
        if (!ok)
        {
            System.Windows.MessageBox.Show("Не удалось скачать или распаковать обновление.", "Ошибка обновления", MessageBoxButton.OK, MessageBoxImage.Error);
            CheckUpdatesBtn.Content = "🔄 Проверить обновления";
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
        await ClipboardFormatter.TrySetClipboardTextAsync(EditorBox.Text);
        _ = ShowToastAsync("✅ Скопировано в буфер");
    }

    private async void OnPasteToDiscordClick(object sender, RoutedEventArgs e)
    {
        var text = EditorBox.Text;
        if (string.IsNullOrEmpty(text)) return;

        var hwnd = DiscordDetector.FindAnyDiscordWindow();
        if (hwnd == null)
        {
            System.Windows.MessageBox.Show(
                "Окно приложения Discord не найдено. Открой Discord Desktop и попробуй снова (текст также скопирован в буфер).",
                "Discord Text Studio",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            await ClipboardFormatter.TrySetClipboardTextAsync(text);
            return;
        }

        await ClipboardFormatter.PasteTextIntoDiscordAsync(hwnd.Value, text);
    }

    private void ApplyToSelection(Func<string, string> transform)
    {
        int start = EditorBox.SelectionStart;
        int len = EditorBox.SelectionLength;
        string selected = EditorBox.SelectedText ?? string.Empty;
        string replaced = transform(selected);

        EditorBox.Text = EditorBox.Text.Remove(start, len).Insert(start, replaced);
        EditorBox.SelectionStart = start;
        EditorBox.SelectionLength = replaced.Length;
        EditorBox.Focus();
    }

    private void InsertAtCursor(string text)
    {
        int start = EditorBox.SelectionStart;
        int len = EditorBox.SelectionLength;
        EditorBox.Text = EditorBox.Text.Remove(start, len).Insert(start, text);
        EditorBox.SelectionStart = start + text.Length;
        EditorBox.SelectionLength = 0;
        EditorBox.Focus();
    }
}
