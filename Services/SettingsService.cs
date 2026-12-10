using System.IO;
using System.Text.Json;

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
    public List<UserTemplate> CustomTemplates { get; set; } = [];
}

public static class SettingsService
{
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
}
