using System.Text;

namespace CommandCards;

internal static class ResultFile
{
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    public static string Resolve(string resultPath, string cardFilePath)
    {
        var trimmed = (resultPath ?? "").Trim();
        if (trimmed.Length == 0)
            return "";

        if (Path.IsPathRooted(trimmed))
            return Path.GetFullPath(trimmed);

        var folder = Path.GetDirectoryName(Path.GetFullPath(cardFilePath));
        if (string.IsNullOrEmpty(folder))
            return Path.GetFullPath(trimmed);

        return Path.GetFullPath(Path.Combine(folder, trimmed));
    }

    public static IReadOnlyList<string> ReadLines(string path)
    {
        if (path.Length == 0 || !File.Exists(path))
            return [];

        var text = File.ReadAllText(path);
        if (text.Length == 0)
            return [];

        return text.Replace("\r\n", "\n").Replace('\r', '\n')
            .Split('\n')
            .Where(line => line.Length > 0)
            .ToArray();
    }

    public static void AppendLines(string path, IReadOnlyList<string> lines)
    {
        if (path.Length == 0 || lines.Count == 0)
            return;

        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        File.AppendAllText(path, string.Join("\n", lines) + "\n", Utf8);
    }
}
