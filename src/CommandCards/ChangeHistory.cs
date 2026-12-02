using System.Text;

namespace CommandCards;

internal static class ChangeHistory
{
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    public static string DirectoryFor(string cardFilePath)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(cardFilePath)) ?? "";
        var name = Path.GetFileNameWithoutExtension(cardFilePath);
        return Path.Combine(folder, "history", name);
    }

    public static void Save(string cardFilePath, IReadOnlyList<string> lines)
    {
        if (lines.Count == 0)
            return;

        var directory = DirectoryFor(cardFilePath);
        Directory.CreateDirectory(directory);
        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
        var path = Path.Combine(directory, stamp + ".txt");
        File.WriteAllText(path, string.Join("\n", lines) + "\n", Utf8);
    }

    public static IReadOnlyList<HistoryEntry> List(string cardFilePath)
    {
        var directory = DirectoryFor(cardFilePath);
        if (!Directory.Exists(directory))
            return [];

        return Directory.EnumerateFiles(directory, "*.txt")
            .Select(path => new HistoryEntry(path, LabelOf(path)))
            .OrderByDescending(entry => Path.GetFileName(entry.Path), StringComparer.Ordinal)
            .ToArray();
    }

    public static string Read(string path) => File.ReadAllText(path);

    private static string LabelOf(string path)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        if (DateTime.TryParseExact(
                name,
                "yyyyMMdd-HHmmss-fff",
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None,
                out var time))
            return time.ToString("dd.MM.yyyy HH:mm:ss");

        return name;
    }
}

internal sealed record HistoryEntry(string Path, string Label);
