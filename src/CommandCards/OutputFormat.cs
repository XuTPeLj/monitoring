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
    string Unit);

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

        switch (display)
        {
            case DisplayKind.LastLine:
                var outputLines = NonEmptyLines(result.Output);
                var chosen = outputLines.Count > 0 ? outputLines : NonEmptyLines(result.Error);
                if (chosen.Count > 0)
                    headline = chosen[^1];
                else
                {
                    headline = "—";
                    detail = result.TimedOut || !string.IsNullOrEmpty(result.Failure) ? state : "Пустой вывод";
                }

                break;
            case DisplayKind.Number:
                var fromOutput = ReadNumber(result.Output) ?? ReadNumber(result.Error);
                var configuredUnit = (unit ?? "").Trim();
                if (fromOutput is null)
                {
                    headline = "—";
                    detail = result.TimedOut || !string.IsNullOrEmpty(result.Failure) ? state : "Число не найдено";
                }
                else
                {
                    headline = fromOutput.Value.Number;
                    shownUnit = configuredUnit.Length > 0 ? configuredUnit : fromOutput.Value.Unit;
                }

                break;
            case DisplayKind.Status:
                detail = FirstLine(text);
                if (string.Equals(detail, state, StringComparison.Ordinal))
                    detail = "";

                break;
        }

        if (string.IsNullOrEmpty(text))
            text = state;

        return new PresentedOutput(text, headline, detail, lines, ok, failed, state, shownUnit);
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

    private static string FirstLine(string text) =>
        NonEmptyLines(text).FirstOrDefault() ?? "";

    private static (string Number, string Unit)? ReadNumber(string text)
    {
        if (string.IsNullOrEmpty(text))
            return null;

        var match = NumberRegex.Match(text);
        if (!match.Success)
            return null;

        var foundUnit = match.Groups["unit"].Value;
        return (match.Groups["num"].Value, foundUnit);
    }
}
