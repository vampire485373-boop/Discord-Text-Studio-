using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;

namespace DiscordTextStudio.Services;

public sealed record UpdateCheckResult(
    bool IsSuccess,
    bool UpdateAvailable,
    string CurrentVersion,
    string? LatestVersion,
    string? DownloadUrl,
    string? ReleaseUrl,
    string? ReleaseNotes,
    string Message);

public static class UpdateService
{
    private const string RepoOwner = "vampire485373-boop";
    private const string RepoName = "Discord-Text-Studio-";
    private static readonly string LatestReleaseApi =
        $"https://api.github.com/repos/{RepoOwner}/{RepoName}/releases/latest";

    private static readonly HttpClient Http = CreateHttpClient();

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("DiscordTextStudio-Updater/1.0");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    public static string CurrentVersionString
    {
        get
        {
            var v = Assembly.GetExecutingAssembly().GetName().Version;
            return v != null ? $"{v.Major}.{v.Minor}.{Math.Max(0, v.Build)}" : "1.0.0";
        }
    }

    public static async Task<UpdateCheckResult> CheckForUpdatesAsync()
    {
        string current = CurrentVersionString;
        try
        {
            using var resp = await Http.GetAsync(LatestReleaseApi);
            if (resp.StatusCode == HttpStatusCode.NotFound)
            {
                return new UpdateCheckResult(
                    true, false, current, current, null, null, null,
                    $"У вас актуальная версия (v{current})");
            }

            resp.EnsureSuccessStatusCode();
            var json = await resp.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var tagName = root.GetProperty("tag_name").GetString() ?? current;
            var cleanTag = tagName.TrimStart('v', 'V').Split('-')[0];
            var htmlUrl = root.TryGetProperty("html_url", out var h) ? h.GetString() : null;
            var notes = root.TryGetProperty("body", out var b) ? b.GetString() : null;

            string? zipUrl = null;
            if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in assets.EnumerateArray())
                {
                    var name = asset.GetProperty("name").GetString() ?? string.Empty;
                    if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                    {
                        zipUrl = asset.GetProperty("browser_download_url").GetString();
                        break;
                    }
                }
            }

            if (Version.TryParse(cleanTag, out var latestVer) &&
                Version.TryParse(current, out var currentVer) &&
                latestVer > currentVer)
            {
                return new UpdateCheckResult(
                    true, true, current, cleanTag, zipUrl, htmlUrl, notes,
                    $"Доступна новая версия v{cleanTag}!");
            }

            return new UpdateCheckResult(
                true, false, current, cleanTag, zipUrl, htmlUrl, notes,
                $"У вас последняя версия (v{current})");
        }
        catch (Exception ex)
        {
            return new UpdateCheckResult(
                false, false, current, null, null, null, null,
                $"Не удалось проверить: {ex.Message}");
        }
    }

    public static bool CanWriteToInstallDirectory()
    {
        try
        {
            var probe = Path.Combine(AppContext.BaseDirectory, $".write_test_{Environment.ProcessId}.tmp");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static async Task<bool> DownloadAndApplyUpdateAsync(
        string downloadUrl,
        IProgress<int>? progress,
        Action shutdownApp)
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), "DiscordTextStudio_Update");
        var zipPath = Path.Combine(tempRoot, "update.zip");
        var extractDir = Path.Combine(tempRoot, "extracted");

        try
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, true);
            Directory.CreateDirectory(tempRoot);
            Directory.CreateDirectory(extractDir);

            using (var resp = await Http.GetAsync(downloadUrl, HttpCompletionOption.ResponseHeadersRead))
            {
                resp.EnsureSuccessStatusCode();
                var total = resp.Content.Headers.ContentLength ?? -1L;
                await using var netStream = await resp.Content.ReadAsStreamAsync();
                await using var fileStream = File.Create(zipPath);

                var buffer = new byte[81920];
                long readTotal = 0;
                int read;
                while ((read = await netStream.ReadAsync(buffer)) > 0)
                {
                    await fileStream.WriteAsync(buffer.AsMemory(0, read));
                    readTotal += read;
                    if (total > 0)
                    {
                        progress?.Report((int)Math.Clamp(readTotal * 100 / total, 0, 100));
                    }
                }
            }

            progress?.Report(100);
            ZipFile.ExtractToDirectory(zipPath, extractDir, overwriteFiles: true);

            // Handle single nested folder inside zip if present
            var sourceDir = extractDir;
            var entries = Directory.GetFileSystemEntries(extractDir);
            if (entries.Length == 1 && Directory.Exists(entries[0]))
            {
                sourceDir = entries[0];
            }

            var targetDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
            var exePath = Path.Combine(targetDir, "DiscordTextStudio.exe");
            int pid = Environment.ProcessId;

            var scriptPath = Path.Combine(tempRoot, "apply_update.ps1");
            var script = $@"
$ErrorActionPreference = 'SilentlyContinue'
Wait-Process -Id {pid} -Timeout 15
Start-Sleep -Milliseconds 300
Copy-Item -Path '{sourceDir}\*' -Destination '{targetDir}' -Recurse -Force
Start-Process -FilePath '{exePath}' -WorkingDirectory '{targetDir}'
Start-Sleep -Seconds 2
Remove-Item -Path '{tempRoot}' -Recurse -Force
";
            await File.WriteAllTextAsync(scriptPath, script);

            Process.Start(new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\"",
                CreateNoWindow = true,
                UseShellExecute = false
            });

            shutdownApp();
            return true;
        }
        catch
        {
            return false;
        }
    }
}
