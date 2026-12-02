using System.Text.RegularExpressions;

namespace CommandCards;

internal sealed record PresentedOutput(
    string Text,
    string Headline,
    string Detail,
    IReadOnlyList<string> Lines,
    bool Ok,
    bool Failed,
    string State,
    string Unit,
    bool Numeric,
    double? ChartValue);

internal static class OutputFormat
{
    private static readonly Regex NumberRegex = new(
        @"(?<![\p{L}\p{N}_])(?<num>[-+]?\d+(?:[.,]\d+)?)(?:[ \t]*(?<unit>%|[A-Za-zА-Яа-яЁё]{1,16}))?",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static PresentedOutput Present(DisplayKind display, CommandResult result, string? unit = null)
    {
        var text = Combine(result);
        var lines = LinesFor(result);
        var state = State(result);
        var ok = result.ExitCode == 0
            && !result.TimedOut
            && !result.Cancelled
            && string.IsNullOrEmpty(result.Failure);
        var failed = !ok && !result.Cancelled;
        var headline = state;
        var detail = "";
        var shownUnit = "";
        var numeric = false;
        double? chartValue = null;

        switch (display)
        {
            case DisplayKind.LastValue:
                var outputLines = NonEmptyLines(result.Output);
                var lastSource = outputLines.Count > 0 ? outputLines : NonEmptyLines(result.Error);
                var last = lastSource.Count > 0 ? lastSource[^1] : "";
                if (last.Length == 0)
                {
                    headline = "—";
                    detail = result.TimedOut || !string.IsNullOrEmpty(result.Failure) ? state : "Пустой вывод";
                }
                else if (WholeNumber(last, out var lastNumber, out var lastUnit, out var lastChart))
                {
                    headline = lastNumber;
                    shownUnit = UnitOf(unit, lastUnit);
                    numeric = true;
                    chartValue = lastChart;
                }
                else
                {
                    headline = last;
                }

                break;
            case DisplayKind.List:
                if (lines.Count == 0)
                    detail = result.TimedOut || !string.IsNullOrEmpty(result.Failure) ? state : "Пустой вывод";

                break;
            case DisplayKind.Chart:
                var fromOutput = ReadNumber(result.Output) ?? ReadNumber(result.Error);
                if (fromOutput is null)
                {
                    headline = "—";
                    detail = result.TimedOut || !string.IsNullOrEmpty(result.Failure) ? state : "Число не найдено";
                }
                else
                {
                    headline = fromOutput.Value.Number;
                    shownUnit = UnitOf(unit, fromOutput.Value.Unit);
                    numeric = true;
                    chartValue = fromOutput.Value.Value;
                }

                break;
        }

        if (string.IsNullOrEmpty(text))
            text = state;

        return new PresentedOutput(text, headline, detail, lines, ok, failed, state, shownUnit, numeric, chartValue);
    }

    public static string State(CommandResult result)
    {
        if (result.Cancelled)
            return "Остановлено";
        if (result.TimedOut)
            return "Превышено время";
        if (!string.IsNullOrEmpty(result.Failure))
            return "Ошибка";
        if (result.ExitCode == 0)
            return "Готово";

        return $"Ошибка {result.ExitCode}";
    }

    private static string Combine(CommandResult result)
    {
        if (!string.IsNullOrEmpty(result.Failure))
            return result.Failure.Trim();

        var output = result.Output.Trim();
        var error = result.Error.Trim();
        if (output.Length == 0)
            return error;
        if (error.Length == 0)
            return output;

        return output + "\n\n" + error;
    }

    private static IReadOnlyList<string> LinesFor(CommandResult result)
    {
        var lines = NonEmptyLines(result.Output);
        var errors = NonEmptyLines(result.Error);
        if (lines.Count == 0)
            return errors;
        if (errors.Count == 0)
            return lines;

        return lines.Concat(errors).ToArray();
    }

    private static IReadOnlyList<string> NonEmptyLines(string text)
    {
        if (string.IsNullOrEmpty(text))
            return [];

        return text.Split('\n').Select(line => line.TrimEnd()).Where(line => line.Length > 0).ToArray();
    }

    private static string UnitOf(string? configured, string found)
    {
        var chosen = (configured ?? "").Trim();
        return chosen.Length > 0 ? chosen : found;
    }

    private static bool WholeNumber(string line, out string number, out string unit, out double value)
    {
        number = "";
        unit = "";
        value = 0;
        var match = WholeNumberRegex.Match(line);
        if (!match.Success || !TryValue(match.Groups["num"].Value, out value))
            return false;

        number = match.Groups["num"].Value;
        unit = match.Groups["unit"].Value;
        return true;
    }

    private static (string Number, string Unit, double Value)? ReadNumber(string text)
    {
        if (string.IsNullOrEmpty(text))
            return null;

        var match = NumberRegex.Match(text);
        if (!match.Success || !TryValue(match.Groups["num"].Value, out var value))
            return null;

        return (match.Groups["num"].Value, match.Groups["unit"].Value, value);
    }

    private static bool TryValue(string text, out double value) =>
        double.TryParse(text.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out value);

    private static readonly Regex WholeNumberRegex = new(
        @"^\s*(?<num>[-+]?\d+(?:[.,]\d+)?)\s*(?<unit>%|[A-Za-zА-Яа-яЁё]{1,16})?\s*$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);
}
