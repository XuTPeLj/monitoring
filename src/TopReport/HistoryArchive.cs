using System.Globalization;
using System.Text;

internal static class HistoryArchive
{
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    public static string Save(string output)
    {
        var directory = DirectoryPath();
        Directory.CreateDirectory(directory);
        var name = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".txt";
        var path = Path.Combine(directory, name);
        File.WriteAllText(path, output, Utf8);
        return path;
    }

    public static IReadOnlyList<HistoryPoint> Load()
    {
        var directory = DirectoryPath();
        if (!Directory.Exists(directory))
            return [];

        var points = new List<HistoryPoint>();
        foreach (var path in Directory.EnumerateFiles(directory, "*.txt"))
        {
            var name = Path.GetFileNameWithoutExtension(path);
            if (!DateTime.TryParseExact(name, "yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture, DateTimeStyles.None, out var taken))
                continue;

            points.Add(new HistoryPoint(path, taken));
        }

        points.Sort(static (left, right) => right.TakenAt.CompareTo(left.TakenAt));
        return points;
    }

    public static int Clear()
    {
        var removed = 0;
        foreach (var point in Load())
        {
            File.Delete(point.FilePath);
            removed++;
        }

        return removed;
    }

    public static IReadOnlyList<int> Find(IReadOnlyList<HistoryPoint> points, string query)
    {
        if (int.TryParse(query, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            && number >= 1
            && number <= points.Count)
            return [points.Count - number];

        var hits = new List<int>();
        for (var i = 0; i < points.Count; i++)
        {
            var point = points[i];
            var file = Path.GetFileNameWithoutExtension(point.FilePath);
            var stamp = point.TakenAt.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
            var clock = point.TakenAt.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            if (file.Contains(query, StringComparison.OrdinalIgnoreCase)
                || stamp.Contains(query, StringComparison.OrdinalIgnoreCase)
                || clock.Contains(query, StringComparison.OrdinalIgnoreCase))
                hits.Add(i);
        }

        return hits;
    }

    public static string Describe(IReadOnlyList<HistoryPoint> points, int index)
    {
        var point = points[index];
        return $"{points.Count - index,4}  {point.TakenAt:yyyy-MM-dd HH:mm:ss.fff}  {Path.GetFileName(point.FilePath)}";
    }

    public static string DirectoryPath()
    {
        var configured = Environment.GetEnvironmentVariable("TOPREPORT_HISTORY");
        if (!string.IsNullOrWhiteSpace(configured))
            return configured;

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "TopReport.csproj")))
                return Path.Combine(dir.FullName, "history");

            dir = dir.Parent;
        }

        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TopReport",
            "history");
    }
}

internal sealed record HistoryPoint(string FilePath, DateTime TakenAt);
