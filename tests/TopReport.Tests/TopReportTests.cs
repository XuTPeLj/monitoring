using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace TopReport.Tests;

public class TopReportTests : IDisposable
{
    private static readonly Dispatcher Ui = StartUi();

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
    public void Command_file_is_created_once_and_keeps_a_later_edit()
    {
        var app = Path.Combine(_directory, "app");
        var path = CommandFile.Ensure(app);

        Assert.Equal(CommandFile.FileName, Path.GetFileName(path));
        Assert.Contains("wsl.exe --cd / -e top -b -n 1 -w 200", File.ReadAllText(path));

        File.WriteAllText(path, "ssh root@5.75.204.240 \"top -b -n 1 -w 200\"\n");
        Assert.Equal(path, CommandFile.Ensure(app));
        Assert.Contains("ssh root@5.75.204.240", File.ReadAllText(path));
    }

    [Fact]
    public void Title_lists_commands_and_marks_the_one_running()
    {
        var path = CommandFile.Ensure(Path.Combine(_directory, "title"));
        File.WriteAllText(path, "# ssh root@5.75.204.240 \"top -b -n 1 -w 200\"\r\nwsl.exe --cd / -e top -b -n 1 -w 200\r\nssh root@5.75.204.240 \"top -b -n 1 -w 200\"\r\n");

        var commands = CommandFile.ReadCommands(path);

        Assert.Equal(
            ["wsl.exe --cd / -e top -b -n 1 -w 200", "ssh root@5.75.204.240 \"top -b -n 1 -w 200\""],
            commands);
        Assert.Equal(
            "wsl.exe --cd / -e top -b -n 1 -w 200  |  ssh root@5.75.204.240 \"top -b -n 1 -w 200\"",
            CommandFile.Title(commands));
        Assert.Equal(
            "Выполняется: wsl.exe --cd / -e top -b -n 1 -w 200  |  ssh root@5.75.204.240 \"top -b -n 1 -w 200\"",
            CommandFile.Title(commands, 0));
        Assert.Equal(
            "wsl.exe --cd / -e top -b -n 1 -w 200  |  Выполняется: ssh root@5.75.204.240 \"top -b -n 1 -w 200\"",
            CommandFile.Title(commands, 1));
    }

    [Fact]
    public void Script_runs_through_powershell()
    {
        var info = TopLaunch.CreateScript(@"D:\app\command.ps1");

        Assert.Equal("powershell.exe", info.FileName);
        Assert.Equal(["-NoProfile", "-ExecutionPolicy", "Bypass", "-File", @"D:\app\command.ps1"], info.ArgumentList);

        var command = TopLaunch.CreateCommand("wsl.exe --cd / -e top -b -n 1 -w 200");
        Assert.Equal("powershell.exe", command.FileName);
        Assert.Equal(["-NoProfile", "-ExecutionPolicy", "Bypass", "-Command", "wsl.exe --cd / -e top -b -n 1 -w 200"], command.ArgumentList);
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
        Assert.Equal(new DateTime(2026, 12, 1, 14, 8, 2), points[0].TakenAt);
        Assert.Equal("second", File.ReadAllText(points[0].FilePath));
        Assert.Equal("first", File.ReadAllText(points[1].FilePath));
    }

    [Fact]
    public void Find_prefers_a_point_number_and_otherwise_matches_time()
    {
        var points = new[]
        {
            new HistoryPoint("20261201-140801-000.txt", new DateTime(2026, 12, 1, 14, 8, 1)),
            new HistoryPoint("20261201-140802-000.txt", new DateTime(2026, 12, 1, 14, 8, 2))
        };

        Assert.Equal([1], HistoryArchive.Find(points, "1"));
        Assert.Equal([0], HistoryArchive.Find(points, "2"));
        Assert.Equal([1], HistoryArchive.Find(points, "14:08:02"));
        Assert.Equal([0, 1], HistoryArchive.Find(points, "14:08"));
        Assert.Empty(HistoryArchive.Find(points, "99"));
        Assert.StartsWith("   2", HistoryArchive.Describe(points, 0));
        Assert.StartsWith("   1", HistoryArchive.Describe(points, 1));
    }

    [Fact]
    public void Clear_deletes_snapshot_files_and_leaves_other_files()
    {
        File.WriteAllText(Path.Combine(_directory, "ignore.txt"), "no");
        File.WriteAllText(Path.Combine(_directory, "20261201-140802-000.txt"), "second");
        File.WriteAllText(Path.Combine(_directory, "20261201-140801-100.txt"), "first");

        var removed = HistoryArchive.Clear();

        Assert.Equal(2, removed);
        Assert.Empty(HistoryArchive.Load());
        Assert.Equal("no", File.ReadAllText(Path.Combine(_directory, "ignore.txt")));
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
        Assert.Equal(0, start);
        Assert.Equal("new", File.ReadAllText(seen[0].FilePath));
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

    [Fact]
    public void Table_reads_columns_and_highlights_running_busy_and_zombie_rows()
    {
        var table = TopTable.Parse(
            """
            top - 15:23:36 up  7:12,  2 users,  load average: 0.26, 0.31, 0.33
            Tasks:  46 total,   1 running,  45 sleeping,   0 stopped,   0 zombie

              PID USER      PR  NI    VIRT    RES    SHR S  %CPU  %MEM     TIME+ COMMAND
                6 root      20   0    4320   2428   1792 R  40.0   0.0  80:22.17 init
                1 root      20   0   23580  13656  10456 S   0.0   0.1   0:01.94 systemd
              199 root      20   0    6860   2560   2432 Z   0.0   0.0   0:00.06 cron
              200 root      20   0    7884   3712   3456 S   4.0   0.0   0:00.62 dbus
            """);

        Assert.NotNull(table);
        Assert.Equal(["PID", "USER", "PR", "NI", "VIRT", "RES", "SHR", "S", "%CPU", "%MEM", "TIME+", "COMMAND"], table.Columns.Select(column => column.Name));
        Assert.Equal("6", table.Processes[0].Cells[0]);
        Assert.Equal("root", table.Processes[0].Cells[1]);
        Assert.Equal("4320", Cell(table, 0, "VIRT"));
        Assert.Equal("2428", Cell(table, 0, "RES"));
        Assert.Equal("0.0", Cell(table, 0, "%MEM"));
        Assert.Equal("80:22.17", Cell(table, 0, "TIME+"));
        Assert.Equal("init", table.Processes[0].Cells[^1]);
        Assert.Equal(RowTone.Running, table.Processes[0].Tone);
        Assert.Equal(RowTone.Normal, table.Processes[1].Tone);
        Assert.Equal(RowTone.Zombie, table.Processes[2].Tone);
        Assert.Equal(RowTone.Busy, table.Processes[3].Tone);

        var visible = TopTable.Visible(table.Columns, new HashSet<string> { "USER", "RES" });
        Assert.Equal("PID", visible[0].Name);
        Assert.DoesNotContain(visible, column => column.Name is "USER" or "RES");
        Assert.Equal(
            "6\tinit" + Environment.NewLine + "1\tsystemd",
            TopTable.FormatRows([table.Processes[0], table.Processes[1]], [0, table.Columns.Count - 1]));

        var wide = TopTable.Parse(
            """
              PID USER      PR  NI    VIRT    RES    SHR S  %CPU  %MEM     TIME+ COMMAND
                6 root      20   0    4320   2428   1792 S   0.0   0.0 101:22.17 init
            """);
        Assert.NotNull(wide);
        Assert.Equal("0.0", Cell(wide, 0, "%MEM"));
        Assert.Equal("101:22.17", Cell(wide, 0, "TIME+"));
        Assert.Equal("2428", Cell(wide, 0, "RES"));
    }

    private static string Cell(TopTable table, int row, string column)
    {
        var index = table.Columns.Select((item, number) => (item, number)).First(pair => pair.item.Name == column).number;
        return table.Processes[row].Cells[index];
    }

    [Fact]
    public void Window_lets_a_cell_select_part_of_its_text()
    {
        File.WriteAllText(Path.Combine(_directory, "20261201-140802-000.txt"),
            """
            top - 15:23:36 up 1 min, 1 user, load average: 0.00, 0.00, 0.00

              PID USER      PR  NI    VIRT    RES    SHR S  %CPU  %MEM     TIME+ COMMAND
                6 root      20   0    4320   2428   1792 R  40.0   0.0  80:22.17 init
            """);

        OnUi(() =>
        {
            var window = new MainWindow();
            try
            {
                window.Show();
                window.UpdateLayout();
                    var cell = FindVisualChildren<TextBox>(window).First(box => box.Text == "init");
                    Assert.True(cell.IsReadOnly);
                    var grid = FindVisualChildren<DataGrid>(window).Single();
                    grid.SelectedIndex = 0;
                    window.UpdateLayout();
                    var selected = Assert.IsType<SolidColorBrush>(cell.Background);
                    Assert.Equal(Color.FromRgb(29, 78, 216), selected.Color);
                    Assert.Equal(Colors.White, Assert.IsType<SolidColorBrush>(cell.Foreground).Color);
                    cell.Focus();
                    cell.Select(1, 3);
                    Assert.Equal("nit", cell.SelectedText);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void Window_shows_the_newest_snapshot_and_jumps_to_an_older_one()
    {
        File.WriteAllText(Path.Combine(_directory, "20261201-140801-000.txt"), "old snapshot");
        File.WriteAllText(Path.Combine(_directory, "20261201-140802-000.txt"), "newest snapshot");

        OnUi(() =>
        {
            var window = new MainWindow();
            try
            {
                Assert.Contains("newest snapshot", window.SnapshotText);
                window.GoTo("14:08:01");
                Assert.Contains("old snapshot", window.SnapshotText);
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static Dispatcher StartUi()
    {
        Dispatcher? dispatcher = null;
        using var ready = new ManualResetEventSlim(false);
        var thread = new Thread(() =>
        {
            new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            dispatcher = Dispatcher.CurrentDispatcher;
            ready.Set();
            Dispatcher.Run();
        });
        thread.IsBackground = true;
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        ready.Wait();
        return dispatcher ?? throw new InvalidOperationException("Окно тестов не запустилось.");
    }

    private static void OnUi(Action action)
    {
        Exception? error = null;
        Ui.Invoke(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                error = ex;
            }
        });
        Assert.Null(error?.ToString());
    }

    private static IEnumerable<T> FindVisualChildren<T>(DependencyObject parent) where T : DependencyObject
    {
        var count = VisualTreeHelper.GetChildrenCount(parent);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T match)
                yield return match;

            foreach (var nested in FindVisualChildren<T>(child))
                yield return nested;
        }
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
