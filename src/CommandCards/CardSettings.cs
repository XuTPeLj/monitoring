namespace CommandCards;

public enum DisplayKind
{
    LastValue,
    List,
    Chart
}

public sealed record CardSettings(
    string Title,
    string Command,
    int IntervalSeconds,
    int TimeoutSeconds,
    DisplayKind Display,
    string Unit = "")
{
    public const int MaxIntervalSeconds = 86_400;
    public const int MaxTimeoutSeconds = 3_600;

    public static CardSettings Default { get; } = new("", "", 10, 30, DisplayKind.LastValue);

    public static CardSettings Normalize(
        string? title,
        string? command,
        int? intervalSeconds,
        int? timeoutSeconds,
        string? display,
        string? unit = null) =>
        new(
            title?.Trim() ?? "",
            command?.Trim() ?? "",
            Math.Clamp(intervalSeconds ?? 10, 1, MaxIntervalSeconds),
            Math.Clamp(timeoutSeconds ?? 30, 1, MaxTimeoutSeconds),
            DisplayKindText.Parse(display),
            unit?.Trim() ?? "");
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
        new(DisplayKind.Chart, "График", "chart")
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

        settings = new CardSettings(title?.Trim() ?? "", command?.Trim() ?? "", interval, timeout, display, normalizedUnit);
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
}
