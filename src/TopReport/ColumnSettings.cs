using System.Text.Json;

namespace TopReport;

internal static class ColumnSettings
{
    public static string FilePath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "TopReport",
        "columns.json");

    public static HashSet<string> Load()
    {
        try
        {
            if (!File.Exists(FilePath))
                return [];

            var names = JsonSerializer.Deserialize<string[]>(File.ReadAllText(FilePath));
            return names is null ? [] : new HashSet<string>(names);
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    public static void Save(IEnumerable<string> hidden)
    {
        var directory = Path.GetDirectoryName(FilePath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        File.WriteAllText(FilePath, JsonSerializer.Serialize(hidden.Order().ToArray()));
    }
}
