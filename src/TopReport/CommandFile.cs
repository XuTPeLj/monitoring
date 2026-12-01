using System.Text;

internal static class CommandFile
{
    public const string FileName = "command.ps1";

    public static string DefaultText { get; } =
        "# Меняйте этот файл сами. Сборка его не перезаписывает.\n" +
        "# ssh root@5.75.204.240 \"top -b -n 1 -w 200\"\n" +
        "wsl.exe --cd / -e top -b -n 1 -w 200\n";

    public static string Ensure(string directory)
    {
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, FileName);
        if (!File.Exists(path))
            File.WriteAllText(path, DefaultText, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        return path;
    }

    public static bool HasCommand(string path) => ReadCommands(path).Count > 0;

    public static IReadOnlyList<string> ReadCommands(string path)
    {
        var commands = new List<string>();
        foreach (var line in File.ReadLines(path))
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith('#'))
                continue;

            commands.Add(trimmed);
        }

        return commands;
    }

    public static string Title(IReadOnlyList<string> commands, int runningIndex = -1)
    {
        if (commands.Count == 0)
            return "Результаты top";

        var parts = new string[commands.Count];
        for (var i = 0; i < commands.Count; i++)
            parts[i] = i == runningIndex ? "Выполняется: " + commands[i] : commands[i];

        return string.Join("  |  ", parts);
    }
}
