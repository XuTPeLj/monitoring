namespace TopReport.Tests;

public class TopReportTests : IDisposable
{
    private readonly string? _previousHistory;
    private readonly string _directory;

    public TopReportTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "topreport-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        _previousHistory = Environment.GetEnvironmentVariable("TOPREPORT_HISTORY");
        Environment.SetEnvironmentVariable("TOPREPORT_HISTORY", _directory);
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("TOPREPORT_HISTORY", _previousHistory);
        Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public void Launch_uses_wsl_when_top_is_missing_on_windows()
    {
        var throughWsl = TopLaunch.Create(["-b", "-n", "1"], topOnPath: false);
        var direct = TopLaunch.Create(["-b", "-n", "1"], topOnPath: true);

        Assert.Equal("top", direct.FileName);
        Assert.Equal(["-b", "-n", "1"], direct.ArgumentList);
        Assert.Equal(["-b", "-n", "1", "-w", "200"], TopLaunch.DefaultArguments);

        if (OperatingSystem.IsWindows())
        {
            Assert.Equal("wsl.exe", throughWsl.FileName);
            Assert.Equal(["--cd", "/", "-e", "top", "-b", "-n", "1"], throughWsl.ArgumentList);
        }
    }

    [Fact]
    public void FilterErrors_drops_blank_lines_and_wsl_warnings()
    {
        var lines = TopLaunch.FilterErrors("wsl: Failed to translate path\r\n\nreal error\n").ToArray();
        Assert.Equal(["real error"], lines);
    }

    [Fact]
    public void Archive_loads_only_timestamped_files_in_order()
    {
        File.WriteAllText(Path.Combine(_directory, "ignore.txt"), "no");
        File.WriteAllText(Path.Combine(_directory, "20261201-140802-000.txt"), "second");
        File.WriteAllText(Path.Combine(_directory, "20261201-140801-100.txt"), "first");

        var points = HistoryArchive.Load();

        Assert.Equal(2, points.Count);
        Assert.Equal(new DateTime(2026, 12, 1, 14, 8, 1, 100), points[0].TakenAt);
        Assert.Equal("first", File.ReadAllText(points[0].FilePath));
        Assert.Equal("second", File.ReadAllText(points[1].FilePath));
    }

    [Fact]
    public void Find_prefers_a_point_number_and_otherwise_matches_time()
    {
        var points = new[]
        {
            new HistoryPoint("20261201-140801-000.txt", new DateTime(2026, 12, 1, 14, 8, 1)),
            new HistoryPoint("20261201-140802-000.txt", new DateTime(2026, 12, 1, 14, 8, 2))
        };

        Assert.Equal([0], HistoryArchive.Find(points, "1"));
        Assert.Equal([1], HistoryArchive.Find(points, "14:08:02"));
        Assert.Equal([0, 1], HistoryArchive.Find(points, "14:08"));
        Assert.Empty(HistoryArchive.Find(points, "99"));
        Assert.Contains("140801", HistoryArchive.Describe(points, 0));
    }

    [Fact]
    public void Save_writes_a_file_that_load_can_read()
    {
        var path = HistoryArchive.Save("top output");
        var points = HistoryArchive.Load();

        Assert.True(File.Exists(path));
        Assert.Contains(points, point => point.FilePath == path && File.ReadAllText(point.FilePath) == "top output");
    }

    [Fact]
    public void Session_saves_the_snapshot_and_prints_it_outside_a_console()
    {
        var result = Show(new TopCapture(0, "top output", []), interactive: false);

        Assert.Equal(0, result.Code);
        Assert.Equal("top output", result.Output);
        Assert.Contains("Сохранено:", result.Error);
        Assert.Contains("top output", File.ReadAllText(HistoryArchive.Load()[^1].FilePath));
    }

    [Fact]
    public void Session_opens_history_on_the_newest_point()
    {
        File.WriteAllText(Path.Combine(_directory, "20261201-140801-000.txt"), "old");
        IReadOnlyList<HistoryPoint>? seen = null;
        var start = -1;

        var result = Show(new TopCapture(0, "new", []), interactive: true, (points, index) =>
        {
            seen = points;
            start = index;
            return 7;
        });

        Assert.Equal(7, result.Code);
        Assert.Equal(string.Empty, result.Output);
        Assert.NotNull(seen);
        Assert.Equal(start, seen.Count - 1);
        Assert.Equal("new", File.ReadAllText(seen[start].FilePath));
    }

    [Fact]
    public void Session_keeps_old_history_when_top_fails()
    {
        File.WriteAllText(Path.Combine(_directory, "20261201-140801-000.txt"), "old");
        var opened = false;

        var result = Show(new TopCapture(1, string.Empty, ["Команда top не найдена."]), interactive: true, (points, index) =>
        {
            opened = true;
            Assert.Single(points);
            Assert.Equal(0, index);
            return 0;
        });

        Assert.Equal(0, result.Code);
        Assert.True(opened);
        Assert.Contains("Команда top не найдена.", result.Error);
        Assert.DoesNotContain("Сохранено:", result.Error);
    }

    private static CommandResult Show(
        TopCapture capture,
        bool interactive,
        Func<IReadOnlyList<HistoryPoint>, int, int>? browse = null)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var code = browse is null
            ? TopSession.Show(capture, output, error, interactive)
            : TopSession.Show(capture, output, error, interactive, browse);
        return new CommandResult(code, output.ToString(), error.ToString());
    }

    private sealed record CommandResult(int Code, string Output, string Error);
}
