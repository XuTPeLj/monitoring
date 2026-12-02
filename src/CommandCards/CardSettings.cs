namespace CommandCards;

public enum DisplayKind
{
    LastValue,
    List,
    Chart,
    Append
}

public sealed record CardSettings(
    string Title,
    string Command,
    int IntervalSeconds,
    int TimeoutSeconds,
    DisplayKind Display,
    string Unit = "",
    int Width = 320,
    LineRule[]? Rules = null,
    string ResultPath = "",
    string[]? Filters = null,
    string[]? Groups = null,
    LineReplacement[]? Replacements = null,
    bool KeepHistory = false)
{
    public const int MaxIntervalSeconds = 86_400;
    public const int MaxTimeoutSeconds = 3_600;
    public const int MinCardWidth = 240;
    public const int MaxCardWidth = 1200;
    public const int DefaultCardWidth = 320;

    public static CardSettings Default { get; } = new("", "", 10, 30, DisplayKind.LastValue);

    public LineRule[] RuleList => Rules ?? [];
    public string[] FilterList => Filters ?? [];
    public string[] GroupList => Groups ?? [];
    public LineReplacement[] ReplacementList => Replacements ?? [];

    public static int NormalizeWidth(int? width) =>
        width is null or 0 ? DefaultCardWidth : Math.Clamp(width.Value, MinCardWidth, MaxCardWidth);

    public bool Equals(CardSettings? other)
    {
        if (other is null)
            return false;

        return Title == other.Title
            && Command == other.Command
            && IntervalSeconds == other.IntervalSeconds
            && TimeoutSeconds == other.TimeoutSeconds
            && Display == other.Display
            && Unit == other.Unit
            && Width == other.Width
            && ResultPath == other.ResultPath
            && SameTexts(FilterList, other.FilterList)
            && SameTexts(GroupList, other.GroupList)
            && SameReplacements(ReplacementList, other.ReplacementList)
            && KeepHistory == other.KeepHistory
            && SameRules(RuleList, other.RuleList);
    }

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Title);
        hash.Add(Command);
        hash.Add(IntervalSeconds);
        hash.Add(TimeoutSeconds);
        hash.Add(Display);
        hash.Add(Unit);
        hash.Add(Width);
        hash.Add(ResultPath);
        hash.Add(RuleList.Length);
        foreach (var filter in FilterList)
            hash.Add(filter);
        foreach (var group in GroupList)
            hash.Add(group);
        foreach (var replacement in ReplacementList)
            hash.Add(replacement);
        hash.Add(KeepHistory);
        return hash.ToHashCode();
    }

    private static bool SameRules(LineRule[] left, LineRule[] right)
    {
        if (left.Length != right.Length)
            return false;

        for (var i = 0; i < left.Length; i++)
        {
            if (!left[i].Equals(right[i]))
                return false;
        }

        return true;
    }

    private static bool SameTexts(string[] left, string[] right)
    {
        if (left.Length != right.Length)
            return false;

        for (var i = 0; i < left.Length; i++)
        {
            if (!string.Equals(left[i], right[i], StringComparison.Ordinal))
                return false;
        }

        return true;
    }

    private static bool SameReplacements(LineReplacement[] left, LineReplacement[] right)
    {
        if (left.Length != right.Length)
            return false;

        for (var i = 0; i < left.Length; i++)
        {
            if (left[i] != right[i])
                return false;
        }

        return true;
    }

    internal static string[]? NormalizeFilters(IEnumerable<string>? filters)
    {
        if (filters is null)
            return null;

        var list = filters.Select(filter => filter.Trim()).Where(filter => filter.Length > 0).ToArray();
        return list.Length == 0 ? null : list;
    }

    internal static LineReplacement[]? NormalizeReplacements(IEnumerable<LineReplacement>? replacements)
    {
        if (replacements is null)
            return null;

        var list = replacements
            .Select(item => new LineReplacement(item.Pattern.Trim(), item.Text ?? ""))
            .Where(item => item.Pattern.Length > 0)
            .ToArray();
        return list.Length == 0 ? null : list;
    }

    public static CardSettings Normalize(
        string? title,
        string? command,
        int? intervalSeconds,
        int? timeoutSeconds,
        string? display,
        string? unit = null,
        int? width = null,
        LineRule[]? rules = null,
        string? resultPath = null,
        string[]? filters = null,
        string[]? groups = null,
        LineReplacement[]? replacements = null,
        bool keepHistory = false) =>
        new(
            title?.Trim() ?? "",
            command?.Trim() ?? "",
            Math.Clamp(intervalSeconds ?? 10, 1, MaxIntervalSeconds),
            Math.Clamp(timeoutSeconds ?? 30, 1, MaxTimeoutSeconds),
            DisplayKindText.Parse(display),
            unit?.Trim() ?? "",
            NormalizeWidth(width),
            rules is { Length: > 0 } ? rules : null,
            resultPath?.Trim() ?? "",
            NormalizeFilters(filters),
            NormalizeFilters(groups),
            NormalizeReplacements(replacements),
            keepHistory);
}

public sealed class DisplayChoice
{
    public DisplayChoice(DisplayKind kind, string label, string json)
    {
        Kind = kind;
        Label = label;
        Json = json;
    }

    public DisplayKind Kind { get; }
    public string Label { get; }
    public string Json { get; }
}

internal static class DisplayKindText
{
    public static IReadOnlyList<DisplayChoice> Choices { get; } =
    [
        new(DisplayKind.LastValue, "Последнее значение", "lastValue"),
        new(DisplayKind.List, "Весь список", "list"),
        new(DisplayKind.Chart, "График", "chart"),
        new(DisplayKind.Append, "Дополнять строками", "append")
    ];

    public static string ToJson(DisplayKind kind) =>
        Choices.First(choice => choice.Kind == kind).Json;

    public static DisplayKind Parse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return DisplayKind.LastValue;

        var text = value.Trim();
        foreach (var choice in Choices)
        {
            if (string.Equals(text, choice.Json, StringComparison.OrdinalIgnoreCase)
                || string.Equals(text, choice.Label, StringComparison.OrdinalIgnoreCase)
                || string.Equals(text, choice.Kind.ToString(), StringComparison.OrdinalIgnoreCase))
                return choice.Kind;
        }

        return text.ToLowerInvariant() switch
        {
            "lastline" or "last-line" or "number" or "status" or "последняя строка" or "число" or "код выхода" => DisplayKind.LastValue,
            "text" or "lines" or "список" or "список строк" or "текст" => DisplayKind.List,
            "append" or "tail" or "дополнять строками" => DisplayKind.Append,
            "graph" => DisplayKind.Chart,
            _ => DisplayKind.LastValue
        };
    }
}

internal static class CardForm
{
    public static bool TryCreate(
        string? fileName,
        string? title,
        string? command,
        string? intervalText,
        string? timeoutText,
        DisplayKind display,
        string? unit,
        string? widthText,
        string? resultPath,
        string? filterText,
        string? groupText,
        LineRule[] rules,
        LineReplacement[] replacements,
        bool keepHistory,
        out CardSettings settings,
        out string normalizedFileName,
        out string error)
    {
        settings = CardSettings.Default;
        normalizedFileName = "";
        if (!CardFolder.TryNormalizeFileName(fileName, out normalizedFileName, out error))
            return false;

        if (!TryParseSeconds(intervalText, 1, CardSettings.MaxIntervalSeconds, out var interval))
        {
            error = "Интервал — целое число секунд от 1 до 86400.";
            return false;
        }

        if (!TryParseSeconds(timeoutText, 1, CardSettings.MaxTimeoutSeconds, out var timeout))
        {
            error = "Таймаут — целое число секунд от 1 до 3600.";
            return false;
        }

        var normalizedUnit = (unit ?? "").Trim();
        if (normalizedUnit.Length > 16)
        {
            error = "Единица — короткое обозначение, например % или шт.";
            return false;
        }

        if (!TryParseWidth(widthText, out var width))
        {
            error = "Ширина — целое число пикселей от 240 до 1200.";
            return false;
        }

        var normalizedResult = (resultPath ?? "").Trim();
        if (normalizedResult.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
        {
            error = "Недопустимый путь к файлу результата.";
            return false;
        }

        var filters = CardSettings.NormalizeFilters(SplitFilters(filterText));
        foreach (var filter in filters ?? [])
        {
            try
            {
                _ = new System.Text.RegularExpressions.Regex(filter);
            }
            catch (ArgumentException)
            {
                error = "Фильтр строк не читается: " + filter;
                return false;
            }
        }

        var groups = CardSettings.NormalizeFilters(SplitFilters(groupText));
        foreach (var group in groups ?? [])
        {
            try
            {
                _ = new System.Text.RegularExpressions.Regex(group);
            }
            catch (ArgumentException)
            {
                error = "Группировка строк не читается: " + group;
                return false;
            }
        }

        var normalizedReplacements = CardSettings.NormalizeReplacements(replacements);
        foreach (var replacement in normalizedReplacements ?? [])
        {
            try
            {
                _ = new System.Text.RegularExpressions.Regex(replacement.Pattern);
            }
            catch (ArgumentException)
            {
                error = "Подмена не читается: " + replacement.Pattern;
                return false;
            }
        }

        foreach (var rule in rules)
        {
            if (string.IsNullOrWhiteSpace(rule.Pattern))
            {
                error = "Укажите регулярное выражение.";
                return false;
            }

            try
            {
                _ = new System.Text.RegularExpressions.Regex(rule.Pattern);
            }
            catch (ArgumentException)
            {
                error = "Регулярное выражение не читается.";
                return false;
            }

            if (rule.Actions.Length == 0)
            {
                error = "У правила нет действий.";
                return false;
            }

            if (rule.Actions.Any(action => action.Kind == "copy" && string.IsNullOrWhiteSpace(action.Command)))
            {
                error = "Укажите команду блокирования. Вставьте {ip} туда, куда нужно подставить адрес.";
                return false;
            }
        }

        settings = new CardSettings(
            title?.Trim() ?? "",
            command?.Trim() ?? "",
            interval,
            timeout,
            display,
            normalizedUnit,
            width,
            rules.Length == 0 ? null : rules,
            normalizedResult,
            filters,
            groups,
            normalizedReplacements,
            keepHistory);
        error = "";
        return true;
    }

    private static bool TryParseSeconds(string? text, int min, int max, out int value)
    {
        value = 0;
        var trimmed = (text ?? "").Trim();
        if (!int.TryParse(trimmed, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out value)
            && !int.TryParse(trimmed, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.CurrentCulture, out value))
            return false;

        return value >= min && value <= max;
    }

    private static bool TryParseWidth(string? text, out int value)
    {
        var trimmed = (text ?? "").Trim();
        if (trimmed.Length == 0)
        {
            value = CardSettings.DefaultCardWidth;
            return true;
        }

        if (!int.TryParse(trimmed, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out value)
            && !int.TryParse(trimmed, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.CurrentCulture, out value))
            return false;

        return value >= CardSettings.MinCardWidth && value <= CardSettings.MaxCardWidth;
    }

    private static string[] SplitFilters(string? text) =>
        (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
}
