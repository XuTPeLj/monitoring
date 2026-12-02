using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace CommandCards;

internal sealed record CardDocument(string FilePath, CardSettings Settings, string? LoadError)
{
    public string FileName => Path.GetFileName(FilePath);
}

internal readonly record struct SampleCard(string FileName, CardSettings Settings);

internal static class CardFolder
{
    public const string EnvironmentVariable = "COMMANDCARDS_DIR";
    public const string ProjectFile = "CommandCards.csproj";

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    internal static IReadOnlyList<SampleCard> Samples { get; } =
    [
        new("01-последнее-значение.json", new CardSettings("Время", "Get-Date -Format HH:mm:ss", 5, 20, DisplayKind.LastValue, "", 280)),
        new("02-весь-список.json", new CardSettings(
            "Диски",
            "Get-PSDrive -PSProvider FileSystem | Select-Object -ExpandProperty Name",
            30,
            20,
            DisplayKind.List,
            "",
            320)),
        new("03-график.json", new CardSettings("Процессы", "(Get-Process).Count", 15, 20, DisplayKind.Chart, "шт.", 420)),
        new("04-лог.json", new CardSettings(
            "Лог",
            "& 'C:\\Program Files\\Git\\bin\\bash.exe' 'D:\\1\\monitoring\\monitoring\\src\\CommandCards\\examples\\log-follow.sh'",
            5,
            20,
            DisplayKind.Append,
            "",
            640,
            [
                new LineRule(
                    LineText.DefaultPattern,
                    [
                        new LineAction("Город этого IP", "city", ""),
                        new LineAction("Копировать команду блокирования", "copy", LineText.DefaultBlockCommand)
                    ])
            ],
            "../examples/log-result.txt")),
        new("05-порты.json", new CardSettings(
            "Порты",
            "& 'C:\\Program Files\\Git\\bin\\bash.exe' 'D:\\1\\monitoring\\monitoring\\src\\CommandCards\\examples\\watch-changes.sh'",
            10,
            20,
            DisplayKind.List,
            "",
            720,
            KeepHistory: true)),
        new("06-неудачные-входы.json", new CardSettings(
            "Неудачные входы",
            "wsl.exe -u root -e sh -c \"lastb | head -30\"",
            30,
            20,
            DisplayKind.List,
            "",
            720)),
        new("07-сейчас-подключены.json", new CardSettings(
            "Сейчас подключены",
            "wsl.exe -u root -e sh -c \"last -a | grep 'still logged in' || true\"",
            15,
            20,
            DisplayKind.List,
            "",
            720))
    ];

    public static string DirectoryPath()
    {
        var configured = Environment.GetEnvironmentVariable(EnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(configured))
            return configured;

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, ProjectFile)))
                return Path.Combine(dir.FullName, "cards");

            dir = dir.Parent;
        }

        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "CommandCards",
            "cards");
    }

    public static string StartupDirectory() => Resolve(RememberFile());

    public static string RememberFile() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "CommandCards",
        "folder.txt");

    public static void Remember(string folder, string? rememberFile = null)
    {
        var file = rememberFile ?? RememberFile();
        var directory = Path.GetDirectoryName(file);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        File.WriteAllText(file, Path.GetFullPath(folder), Utf8);
    }

    internal static string Resolve(string rememberFile)
    {
        var configured = Environment.GetEnvironmentVariable(EnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(configured))
        {
            Directory.CreateDirectory(configured);
            return configured;
        }

        var remembered = ReadRemembered(rememberFile);
        if (remembered is not null)
            return remembered;

        return PrepareDirectory();
    }

    private static string? ReadRemembered(string rememberFile)
    {
        if (!File.Exists(rememberFile))
            return null;

        var path = File.ReadAllText(rememberFile).Trim();
        return Directory.Exists(path) ? path : null;
    }

    public static string PrepareDirectory()
    {
        var path = DirectoryPath();
        var existed = Directory.Exists(path);
        Directory.CreateDirectory(path);
        if (!existed)
            WriteSamples(path);

        return path;
    }

    public static void WriteSamples(string directory)
    {
        Directory.CreateDirectory(directory);
        foreach (var sample in Samples)
            Save(directory, "", sample.FileName, sample.Settings);
    }

    public static IReadOnlyList<CardDocument> Load(string directory)
    {
        if (!Directory.Exists(directory))
            return [];

        List<string> files;
        try
        {
            files = Directory.EnumerateFiles(directory, "*.json").ToList();
        }
        catch (IOException)
        {
            return [];
        }

        files.Sort((left, right) => FileNameOrder.Compare(Path.GetFileName(left), Path.GetFileName(right)));
        return files.Select(Read).ToArray();
    }

    public static CardDocument Read(string path)
    {
        try
        {
            var json = File.ReadAllText(path);
            var dto = JsonSerializer.Deserialize<CardFileDto>(json, JsonOptions);
            if (dto is null)
                return new CardDocument(path, CardSettings.Default, "Файл настроек пуст.");

            return new CardDocument(
                path,
            CardSettings.Normalize(
                dto.Title,
                dto.Command,
                dto.IntervalSeconds,
                dto.TimeoutSeconds,
                dto.Display,
                dto.Unit,
                dto.Width,
                ReadRules(dto.Rules),
                dto.ResultPath,
                ReadFilters(dto.Filters),
                ReadFilters(dto.Groups),
                ReadReplacements(dto.Replacements),
                dto.KeepHistory),
                null);
        }
        catch (JsonException)
        {
            return new CardDocument(path, CardSettings.Default, "Файл настроек не читается.");
        }
        catch (IOException)
        {
            return new CardDocument(path, CardSettings.Default, "Не удалось прочитать файл настроек.");
        }
    }

    public static string Save(string folder, string previousPath, string fileName, CardSettings settings)
    {
        Directory.CreateDirectory(folder);
        var target = Path.GetFullPath(Path.Combine(folder, fileName));
        var temp = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        var json = JsonSerializer.Serialize(new CardFileDto
        {
            Title = settings.Title,
            Command = settings.Command,
            IntervalSeconds = settings.IntervalSeconds,
            TimeoutSeconds = settings.TimeoutSeconds,
            Display = DisplayKindText.ToJson(settings.Display),
            Unit = settings.Unit,
            Width = settings.Width,
            ResultPath = settings.ResultPath,
            Filters = settings.FilterList.Length == 0 ? null : settings.FilterList,
            Groups = settings.GroupList.Length == 0 ? null : settings.GroupList,
            KeepHistory = settings.KeepHistory,
            Replacements = settings.ReplacementList.Length == 0
                ? null
                : settings.ReplacementList.Select(item => new ReplacementDto
                {
                    Pattern = item.Pattern,
                    Text = item.Text
                }).ToArray(),
            Rules = settings.RuleList.Select(rule => new RuleDto
            {
                Pattern = rule.Pattern,
                Actions = rule.Actions.Select(action => new ActionDto
                {
                    Title = action.Title,
                    Kind = action.Kind,
                    Command = action.Command
                }).ToArray()
            }).ToArray()
        }, JsonOptions);

        try
        {
            File.WriteAllText(temp, json, Utf8);
            File.Move(temp, target, overwrite: true);
        }
        finally
        {
            if (File.Exists(temp))
                File.Delete(temp);
        }

        if (!string.IsNullOrEmpty(previousPath))
        {
            var previous = Path.GetFullPath(previousPath);
            if (!string.Equals(previous, target, StringComparison.OrdinalIgnoreCase) && File.Exists(previous))
                File.Delete(previous);
        }

        return target;
    }

    public static bool ExistsOther(string folder, string previousPath, string fileName)
    {
        var target = Path.GetFullPath(Path.Combine(folder, fileName));
        if (!File.Exists(target))
            return false;

        if (string.IsNullOrEmpty(previousPath))
            return true;

        return !string.Equals(Path.GetFullPath(previousPath), target, StringComparison.OrdinalIgnoreCase);
    }

    public static string NextFileName(string folder)
    {
        for (var i = 1; i < 10_000; i++)
        {
            var name = $"карточка-{i:00}.json";
            if (!File.Exists(Path.Combine(folder, name)))
                return name;
        }

        return "карточка-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".json";
    }

    public static bool TryNormalizeFileName(string? raw, out string fileName, out string error)
    {
        fileName = "";
        var name = (raw ?? "").Trim();
        if (name.Length == 0)
        {
            error = "Укажите имя файла.";
            return false;
        }

        if (name.Contains('/') || name.Contains('\\'))
        {
            error = "Имя файла не должно содержать путь.";
            return false;
        }

        if (!name.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            name += ".json";

        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
            || name.Equals(".json", StringComparison.OrdinalIgnoreCase))
        {
            error = "Недопустимое имя файла.";
            return false;
        }

        fileName = name;
        error = "";
        return true;
    }

    private sealed class CardFileDto
    {
        public string? Title { get; set; }
        public string? Command { get; set; }
        public int? IntervalSeconds { get; set; }
        public int? TimeoutSeconds { get; set; }
        public string? Display { get; set; }
        public string? Unit { get; set; }
        public int? Width { get; set; }
        public string? ResultPath { get; set; }
        public string[]? Filters { get; set; }
        public string[]? Groups { get; set; }
        public ReplacementDto[]? Replacements { get; set; }
        public bool KeepHistory { get; set; }
        public RuleDto[]? Rules { get; set; }
    }

    private static string[] ReadFilters(string[]? filters) =>
        CardSettings.NormalizeFilters(filters) ?? [];

    private static LineReplacement[] ReadReplacements(ReplacementDto[]? replacements)
    {
        if (replacements is null || replacements.Length == 0)
            return [];

        return CardSettings.NormalizeReplacements(replacements.Select(item =>
            new LineReplacement(item.Pattern ?? "", item.Text ?? ""))) ?? [];
    }

    private static LineRule[] ReadRules(RuleDto[]? rules)
    {
        if (rules is null || rules.Length == 0)
            return [];

        var list = new List<LineRule>();
        foreach (var rule in rules)
        {
            var pattern = rule.Pattern?.Trim() ?? "";
            if (pattern.Length == 0)
                continue;

            var actions = new List<LineAction>();
            foreach (var action in rule.Actions ?? [])
            {
                var kind = action.Kind?.Trim().ToLowerInvariant() ?? "";
                if (kind is not ("city" or "copy"))
                    continue;

                var title = string.IsNullOrWhiteSpace(action.Title)
                    ? kind == "city" ? "Город этого IP" : "Копировать команду блокирования"
                    : action.Title.Trim();
                actions.Add(new LineAction(title, kind, action.Command?.Trim() ?? ""));
            }

            if (actions.Count == 0)
                continue;

            list.Add(new LineRule(pattern, actions));
        }

        return list.ToArray();
    }

    private sealed class RuleDto
    {
        public string? Pattern { get; set; }
        public ActionDto[]? Actions { get; set; }
    }

    private sealed class ReplacementDto
    {
        public string? Pattern { get; set; }
        public string? Text { get; set; }
    }

    private sealed class ActionDto
    {
        public string? Title { get; set; }
        public string? Kind { get; set; }
        public string? Command { get; set; }
    }
}
