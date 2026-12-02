using System.Text.RegularExpressions;

namespace CommandCards;

public sealed record LineAction(string Title, string Kind, string Command);

public sealed record LineReplacement(string Pattern, string Text);

public sealed class LineRule : IEquatable<LineRule>
{
    public LineRule(string pattern, IReadOnlyList<LineAction> actions)
    {
        Pattern = pattern;
        Actions = actions.ToArray();
    }

    public string Pattern { get; }
    public LineAction[] Actions { get; }

    public bool Equals(LineRule? other)
    {
        if (other is null || Pattern != other.Pattern || Actions.Length != other.Actions.Length)
            return false;

        for (var i = 0; i < Actions.Length; i++)
        {
            if (Actions[i] != other.Actions[i])
                return false;
        }

        return true;
    }

    public override bool Equals(object? obj) => Equals(obj as LineRule);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Pattern);
        foreach (var action in Actions)
            hash.Add(action);

        return hash.ToHashCode();
    }
}

public sealed class LinePiece
{
    public string Text { get; init; } = "";
    public bool IsMatch { get; init; }
    public string MatchValue { get; init; } = "";
    public IReadOnlyDictionary<string, string> Groups { get; init; } =
        new Dictionary<string, string>(StringComparer.Ordinal);

    public IReadOnlyList<LineAction> Actions { get; init; } = [];
}

public sealed class LogLine
{
    public IReadOnlyList<LinePiece> Pieces { get; init; } = [];
}

internal static class LineText
{
    public const int MaxAppendLines = 1000;
    public const string DefaultPattern = @"(?<ip>(?:\d{1,3}\.){3}\d{1,3})";
    public const string DefaultBlockCommand = "iptables -I INPUT -s {ip} -j DROP";

    public static LogLine Split(string line, IReadOnlyList<LineRule> rules)
    {
        var hits = new List<Hit>();
        for (var index = 0; index < rules.Count; index++)
        {
            var rule = rules[index];
            if (string.IsNullOrWhiteSpace(rule.Pattern) || rule.Actions.Length == 0)
                continue;

            Regex regex;
            try
            {
                regex = new Regex(rule.Pattern, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(200));
            }
            catch (ArgumentException)
            {
                continue;
            }

            foreach (Match match in regex.Matches(line))
            {
                if (!match.Success || match.Length == 0)
                    continue;

                var groups = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var name in regex.GetGroupNames())
                {
                    if (name == "0" || !match.Groups[name].Success)
                        continue;

                    groups[name] = match.Groups[name].Value;
                }

                hits.Add(new Hit(match.Index, match.Length, match.Value, groups, rule.Actions));
            }
        }

        hits.Sort(static (left, right) =>
        {
            var byStart = left.Start.CompareTo(right.Start);
            return byStart != 0 ? byStart : right.Length.CompareTo(left.Length);
        });

        var pieces = new List<LinePiece>();
        var cursor = 0;
        foreach (var hit in hits)
        {
            if (hit.Start < cursor)
                continue;

            if (hit.Start > cursor)
                pieces.Add(new LinePiece { Text = line[cursor..hit.Start] });

            pieces.Add(new LinePiece
            {
                Text = hit.Value,
                IsMatch = true,
                MatchValue = hit.Value,
                Groups = hit.Groups,
                Actions = hit.Actions
            });
            cursor = hit.Start + hit.Length;
        }

        if (cursor < line.Length)
            pieces.Add(new LinePiece { Text = line[cursor..] });

        if (pieces.Count == 0)
            pieces.Add(new LinePiece { Text = line });

        return new LogLine { Pieces = pieces };
    }

    public static string Fill(string template, string match, IReadOnlyDictionary<string, string> groups)
    {
        var text = template.Replace("{match}", match, StringComparison.Ordinal);
        foreach (var pair in groups)
            text = text.Replace("{" + pair.Key + "}", pair.Value, StringComparison.Ordinal);

        return text;
    }

    public static string? IpOf(string match, IReadOnlyDictionary<string, string> groups)
    {
        if (groups.TryGetValue("ip", out var named) && IsIpv4(named))
            return named;

        return IsIpv4(match) ? match : null;
    }

    public static bool IsIpv4(string text)
    {
        var parts = text.Split('.');
        if (parts.Length != 4)
            return false;

        foreach (var part in parts)
        {
            if (part.Length == 0 || part.Length > 3 || !int.TryParse(part, out var value) || value > 255)
                return false;
        }

        return true;
    }

    private sealed record Hit(
        int Start,
        int Length,
        string Value,
        Dictionary<string, string> Groups,
        LineAction[] Actions);
}

internal static class LineFilter
{
    public static IReadOnlyList<string> Keep(IReadOnlyList<string> lines, IReadOnlyList<string> patterns)
    {
        var compiled = Compile(patterns);
        if (compiled.Count == 0 || lines.Count == 0)
            return lines;

        return lines.Where(line => !Hides(line, compiled)).ToArray();
    }

    public static bool Hides(string line, IReadOnlyList<string> patterns) =>
        Hides(line, Compile(patterns));

    private static bool Hides(string line, IReadOnlyList<Regex> patterns)
    {
        foreach (var pattern in patterns)
        {
            try
            {
                if (pattern.IsMatch(line))
                    return true;
            }
            catch (RegexMatchTimeoutException)
            {
            }
        }

        return false;
    }

    private static List<Regex> Compile(IReadOnlyList<string> patterns)
    {
        var compiled = new List<Regex>();
        foreach (var pattern in patterns)
        {
            if (string.IsNullOrWhiteSpace(pattern))
                continue;

            try
            {
                compiled.Add(new Regex(pattern, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(200)));
            }
            catch (ArgumentException)
            {
            }
        }

        return compiled;
    }
}

internal static class LineGroup
{
    public static IReadOnlyList<string> Collapse(
        IReadOnlyList<string> lines,
        IReadOnlyList<string> patterns,
        IReadOnlyList<string> alreadyShown)
    {
        var compiled = Compile(patterns);
        if (compiled.Count == 0 || lines.Count == 0)
            return lines;

        var seen = new bool[compiled.Count];
        foreach (var line in alreadyShown)
            Mark(compiled, seen, line);

        var kept = new List<string>();
        foreach (var line in lines)
        {
            var hits = Hits(compiled, line);
            if (hits.Any(index => seen[index]))
                continue;

            kept.Add(line);
            foreach (var index in hits)
                seen[index] = true;
        }

        return kept;
    }

    private static void Mark(IReadOnlyList<Regex> patterns, bool[] seen, string line)
    {
        for (var i = 0; i < patterns.Count; i++)
        {
            if (Matches(patterns[i], line))
                seen[i] = true;
        }
    }

    private static List<int> Hits(IReadOnlyList<Regex> patterns, string line)
    {
        var hits = new List<int>();
        for (var i = 0; i < patterns.Count; i++)
        {
            if (Matches(patterns[i], line))
                hits.Add(i);
        }

        return hits;
    }

    private static bool Matches(Regex pattern, string line)
    {
        try
        {
            return pattern.IsMatch(line);
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }
    }

    private static List<Regex> Compile(IReadOnlyList<string> patterns)
    {
        var compiled = new List<Regex>();
        foreach (var pattern in patterns)
        {
            if (string.IsNullOrWhiteSpace(pattern))
                continue;

            try
            {
                compiled.Add(new Regex(pattern, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(200)));
            }
            catch (ArgumentException)
            {
            }
        }

        return compiled;
    }
}

internal static class LineReplace
{
    public static IReadOnlyList<string> Apply(IReadOnlyList<string> lines, IReadOnlyList<LineReplacement> rules)
    {
        if (rules.Count == 0 || lines.Count == 0)
            return lines;

        return lines.Select(line => Apply(line, rules)).ToArray();
    }

    public static string Apply(string line, IReadOnlyList<LineReplacement> rules)
    {
        foreach (var rule in rules)
        {
            if (string.IsNullOrWhiteSpace(rule.Pattern))
                continue;

            try
            {
                var regex = new Regex(rule.Pattern, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(200));
                line = regex.Replace(line, _ => rule.Text);
            }
            catch (Exception ex) when (ex is ArgumentException or RegexMatchTimeoutException)
            {
            }
        }

        return line;
    }
}
