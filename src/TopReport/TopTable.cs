using System.Globalization;
using System.Text.RegularExpressions;

namespace TopReport;

public enum RowTone
{
    Normal,
    Running,
    Busy,
    Zombie
}

internal sealed record TopColumn(string Name, int Start, int End);

internal sealed class TopProcess
{
    public required string[] Cells { get; init; }
    public required string State { get; init; }
    public required double Cpu { get; init; }
    public required RowTone Tone { get; init; }
}

internal sealed class TopTable
{
    private static readonly Regex Token = new(@"\S+", RegexOptions.Compiled);
    private static readonly Regex PidLine = new(@"^\s*\d+", RegexOptions.Compiled);

    public required IReadOnlyList<string> Summary { get; init; }
    public required IReadOnlyList<TopColumn> Columns { get; init; }
    public required IReadOnlyList<TopProcess> Processes { get; init; }

    public static TopTable? Parse(string text)
    {
        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var headerIndex = -1;
        for (var i = 0; i < lines.Length; i++)
        {
            if (IsHeader(lines[i]))
            {
                headerIndex = i;
                break;
            }
        }

        if (headerIndex < 0)
            return null;

        var columns = ReadColumns(lines[headerIndex]);
        var summary = new List<string>();
        for (var i = 0; i < headerIndex; i++)
        {
            if (lines[i].Length > 0)
                summary.Add(lines[i]);
        }

        var stateIndex = IndexOf(columns, "S");
        var cpuIndex = IndexOf(columns, "%CPU");
        var processes = new List<TopProcess>();
        for (var i = headerIndex + 1; i < lines.Length; i++)
        {
            if (!PidLine.IsMatch(lines[i]))
                continue;

            var cells = Slice(lines[i], columns);
            var state = Cell(cells, stateIndex);
            var cpu = 0d;
            double.TryParse(Cell(cells, cpuIndex), NumberStyles.Float, CultureInfo.InvariantCulture, out cpu);
            processes.Add(new TopProcess
            {
                Cells = cells,
                State = state,
                Cpu = cpu,
                Tone = ToneFor(state, cpu)
            });
        }

        return new TopTable
        {
            Summary = summary,
            Columns = columns,
            Processes = processes
        };
    }

    public static RowTone ToneFor(string state, double cpu)
    {
        if (state.Equals("Z", StringComparison.OrdinalIgnoreCase))
            return RowTone.Zombie;

        if (state.Equals("R", StringComparison.OrdinalIgnoreCase))
            return RowTone.Running;

        if (cpu >= 1)
            return RowTone.Busy;

        return RowTone.Normal;
    }

    public static IReadOnlyList<TopColumn> Visible(IReadOnlyList<TopColumn> columns, IReadOnlySet<string> hidden) =>
        columns.Where(column => !hidden.Contains(column.Name)).ToArray();

    public static string FormatRows(IReadOnlyList<TopProcess> rows, IReadOnlyList<int> columns)
    {
        var lines = new string[rows.Count];
        for (var rowIndex = 0; rowIndex < rows.Count; rowIndex++)
        {
            var cells = rows[rowIndex].Cells;
            var parts = new string[columns.Count];
            for (var columnIndex = 0; columnIndex < columns.Count; columnIndex++)
            {
                var cellIndex = columns[columnIndex];
                parts[columnIndex] = cellIndex >= 0 && cellIndex < cells.Length ? cells[cellIndex] : string.Empty;
            }

            lines[rowIndex] = string.Join("\t", parts);
        }

        return string.Join(Environment.NewLine, lines);
    }

    private static bool IsHeader(string line) =>
        line.Contains("PID", StringComparison.Ordinal)
        && (line.Contains("COMMAND", StringComparison.OrdinalIgnoreCase) || line.Contains("CMD", StringComparison.Ordinal));

    private static List<TopColumn> ReadColumns(string header)
    {
        var matches = Token.Matches(header);
        var columns = new List<TopColumn>(matches.Count);
        var start = 0;
        for (var i = 0; i < matches.Count; i++)
        {
            var end = i + 1 == matches.Count ? int.MaxValue : matches[i].Index + matches[i].Length;
            columns.Add(new TopColumn(matches[i].Value, start, end));
            start = end == int.MaxValue ? start : end;
        }

        return columns;
    }

    private static string[] Slice(string line, IReadOnlyList<TopColumn> columns)
    {
        var cells = new string[columns.Count];
        for (var i = 0; i < columns.Count; i++)
        {
            var column = columns[i];
            if (column.Start >= line.Length)
            {
                cells[i] = string.Empty;
                continue;
            }

            var end = column.End == int.MaxValue ? line.Length : Math.Min(column.End, line.Length);
            cells[i] = line[column.Start..end].Trim();
        }

        return cells;
    }

    private static int IndexOf(IReadOnlyList<TopColumn> columns, string name)
    {
        for (var i = 0; i < columns.Count; i++)
        {
            if (columns[i].Name == name)
                return i;
        }

        return -1;
    }

    private static string Cell(string[] cells, int index) =>
        index >= 0 && index < cells.Length ? cells[index] : string.Empty;
}
