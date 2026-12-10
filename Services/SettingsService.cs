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

    // Preview profile customization
    public string ProfileName { get; set; } = "Ты";
    public string ProfileAvatarPath { get; set; } = string.Empty;
    public string ProfileRoleColor { get; set; } = "#FFFFFF";
    public bool ShowBotBadge { get; set; } = false;

    // 3D Mascot settings
    public bool EnableMascotCompanion { get; set; } = true;
    public bool EnablePaperPlaneAnimation { get; set; } = true;
    public string CustomMascotPath { get; set; } = string.Empty;
    public double MascotLeft { get; set; } = double.NaN;
    public double MascotTop { get; set; } = double.NaN;

    public List<UserTemplate> CustomTemplates { get; set; } = [];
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
