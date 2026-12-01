using System.IO;
using System.Text.Json;
using MonitoringWidget.Models;

namespace MonitoringWidget.Services;

public static class SettingsStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "MonitoringWidget",
        "settings.json");

    public static AppSettings Load() => LoadFile(FilePath);

    public static void Save(AppSettings settings) => SaveFile(settings, FilePath);

    internal static AppSettings LoadFile(string filePath)
    {
        try
        {
            if (!File.Exists(filePath))
                return new AppSettings();

            var json = File.ReadAllText(filePath);
            var settings = JsonSerializer.Deserialize<AppSettings>(json, Options) ?? new AppSettings();
            settings.VisibleMetrics ??= new Dictionary<string, bool>(StringComparer.Ordinal);
            settings.ApiBaseUrl ??= string.Empty;
            settings.ApiToken ??= string.Empty;
            return settings;
        }
        catch (IOException)
        {
            return new AppSettings();
        }
        catch (JsonException)
        {
            return new AppSettings();
        }
    }

    internal static void SaveFile(AppSettings settings, string filePath)
    {
        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        File.WriteAllText(filePath, JsonSerializer.Serialize(settings, Options));
    }
}
