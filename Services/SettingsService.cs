using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace DiscordTextStudio.Services;

public sealed class UserTemplate
{
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = "Шаблон";
    public string Content { get; set; } = string.Empty;
}

public sealed class AppSettings
{
    public bool AutoPopupOnSelection { get; set; } = true;
    public bool RestoreClipboard { get; set; } = true;
    public bool EnableGlobalHotkeys { get; set; } = true;
    public bool AutoStartWithWindows { get; set; } = false;
    public bool StartMinimizedToTray { get; set; } = false;

    // Preview profile customization
    public string ProfileName { get; set; } = "Ты";
    public string ProfileAvatarPath { get; set; } = string.Empty;
    public string ProfileRoleColor { get; set; } = "#FFFFFF";
    public bool ShowBotBadge { get; set; } = false;

    public List<UserTemplate> CustomTemplates { get; set; } = [];
    public List<string> RecentHistory { get; set; } = [];

    // Event Master & AI settings
    public string AiProvider { get; set; } = "Gemini";
    public string AiCustomEndpoint { get; set; } = string.Empty;
    public string AiModel { get; set; } = "gemini-2.5-flash";
    public string AiApiKeyEncrypted { get; set; } = string.Empty;
    public string AiCustomTrainingPrompt { get; set; } = string.Empty;
    public bool AiPreserveWords { get; set; } = false;
}

public static class SettingsService
{
    private const string RunRegistryKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string AppRunName = "DiscordTextStudio";

    private static readonly string ConfigDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "DiscordTextStudio");

    private static readonly string ConfigPath = Path.Combine(ConfigDir, "settings.json");

    public static AppSettings Current { get; private set; } = new();

    public static void Load()
    {
        try
        {
            if (File.Exists(ConfigPath))
            {
                var json = File.ReadAllText(ConfigPath);
                Current = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
            }
        }
        catch
        {
            Current = new AppSettings();
        }
    }

    public static void Save()
    {
        try
        {
            Directory.CreateDirectory(ConfigDir);
            var json = JsonSerializer.Serialize(Current, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(ConfigPath, json);
        }
        catch
        {
            // Ignore write errors
        }
    }

    public static void SetAutoStart(bool enabled)
    {
        Current.AutoStartWithWindows = enabled;
        Save();

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunRegistryKey, writable: true);
            if (key == null) return;

            if (enabled)
            {
                var exePath = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(exePath))
                    key.SetValue(AppRunName, $"\"{exePath}\" --tray");
            }
            else
            {
                key.DeleteValue(AppRunName, throwOnMissingValue: false);
            }
        }
        catch
        {
            // Ignore registry permission issues
        }
    }

    public static void SaveCustomTemplate(string name, string category, string content)
    {
        var existing = Current.CustomTemplates.FirstOrDefault(
            t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));

        if (existing != null)
        {
            existing.Category = category;
            existing.Content = content;
        }
        else
        {
            Current.CustomTemplates.Add(new UserTemplate
            {
                Name = name,
                Category = category,
                Content = content
            });
        }
        Save();
    }

    public static void DeleteCustomTemplate(string name)
    {
        Current.CustomTemplates.RemoveAll(
            t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
        Save();
    }

    public static string GetAiApiKey() =>
        DiscordTextStudio.Native.Win32.UnprotectString(Current.AiApiKeyEncrypted);

    public static void SetAiApiKey(string plainKey)
    {
        Current.AiApiKeyEncrypted = string.IsNullOrWhiteSpace(plainKey)
            ? string.Empty
            : DiscordTextStudio.Native.Win32.ProtectString(plainKey.Trim());
        Save();
    }

    public static void AddHistory(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        var trimmed = text.Trim();
        if (trimmed.Length > 4000) return;

        Current.RecentHistory.RemoveAll(h => string.Equals(h, trimmed, StringComparison.Ordinal));
        Current.RecentHistory.Insert(0, trimmed);
        if (Current.RecentHistory.Count > 10)
        {
            Current.RecentHistory.RemoveRange(10, Current.RecentHistory.Count - 10);
        }
        Save();
    }

    public static string ExportTemplatesJson() =>
        JsonSerializer.Serialize(Current.CustomTemplates, new JsonSerializerOptions { WriteIndented = true });

    public static int ImportTemplatesJson(string json)
    {
        var imported = JsonSerializer.Deserialize<List<UserTemplate>>(json);
        if (imported == null) return 0;

        int count = 0;
        foreach (var tpl in imported)
        {
            if (string.IsNullOrWhiteSpace(tpl.Name) || string.IsNullOrWhiteSpace(tpl.Content)) continue;
            SaveCustomTemplate(tpl.Name.Trim(), tpl.Category, tpl.Content);
            count++;
        }
        return count;
    }
}
