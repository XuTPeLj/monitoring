using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace CommandCards.Tests;

public class CommandCardsTests
{
    [Fact]
    public void File_names_sort_numbers_inside_the_text()
    {
        Assert.True(FileNameOrder.Compare("a-2.json", "a-10.json") < 0);
        Assert.True(FileNameOrder.Compare("a.json", "b.json") < 0);
        Assert.True(FileNameOrder.Compare("b.json", "a-2.json") > 0);
        Assert.Equal(0, FileNameOrder.Compare("A.json", "a.json"));
    }

    [Fact]
    public void Load_reads_json_files_in_name_order_and_keeps_a_broken_one()
    {
        var folder = NewFolder();
        try
        {
            File.WriteAllText(Path.Combine(folder, "note.txt"), "no");
            File.WriteAllText(Path.Combine(folder, "b.json"), "{}");
            File.WriteAllText(Path.Combine(folder, "a-10.json"), """{"title":"десять","display":"number"}""");
            File.WriteAllText(Path.Combine(folder, "a-2.json"), "{");

            var cards = CardFolder.Load(folder);

            Assert.Equal(["a-2.json", "a-10.json", "b.json"], cards.Select(card => card.FileName));
            Assert.Equal("Файл настроек не читается.", cards[0].LoadError);
            Assert.Equal("десять", cards[1].Settings.Title);
            Assert.Equal(DisplayKind.LastValue, cards[1].Settings.Display);
            Assert.Equal("", cards[2].Settings.Command);
            Assert.Equal(10, cards[2].Settings.IntervalSeconds);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void Save_roundtrips_and_rename_removes_the_previous_file()
    {
        var folder = NewFolder();
        try
        {
            var settings = new CardSettings("Имя", "Write-Output \"привет\"", 12, 15, DisplayKind.LastValue);
            var path = CardFolder.Save(folder, "", "а.json", settings);
            var loaded = CardFolder.Read(path);

            Assert.Equal(settings, loaded.Settings);
            Assert.Null(loaded.LoadError);

            var renamed = CardFolder.Save(folder, path, "б.json", settings);
            Assert.False(File.Exists(path));
            Assert.Equal(settings, CardFolder.Read(renamed).Settings);
            Assert.True(CardFolder.ExistsOther(folder, "", "б.json"));
            Assert.False(CardFolder.ExistsOther(folder, renamed, "б.json"));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void Form_checks_the_file_name_and_the_interval()
    {
        Assert.True(CardForm.TryCreate("карта", "Имя", "Get-Date", "10", "20", DisplayKind.List, "шт.", "480", "", "", "", [], [], false, out var settings, out var fileName, out var error));
        Assert.Equal("карта.json", fileName);
        Assert.Equal(new CardSettings("Имя", "Get-Date", 10, 20, DisplayKind.List, "шт.", 480), settings);
        Assert.Equal("", error);

        Assert.False(CardForm.TryCreate(@"dir\a.json", "", "", "10", "20", DisplayKind.List, "", "", "", "", "", [], [], false, out _, out _, out error));
        Assert.Contains("путь", error);

        Assert.False(CardForm.TryCreate("a.json", "", "", "0", "20", DisplayKind.List, "", "", "", "", "", [], [], false, out _, out _, out error));
        Assert.Contains("Интервал", error);
    }

    [Fact]
    public void Next_file_name_skips_an_existing_card()
    {
        var folder = NewFolder();
        try
        {
            File.WriteAllText(Path.Combine(folder, "карточка-01.json"), "{}");
            Assert.Equal("карточка-02.json", CardFolder.NextFileName(folder));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void Samples_cover_every_display_and_match_the_repository_folder()
    {
        var kinds = CardFolder.Samples.Select(sample => sample.Settings.Display).ToHashSet();
        Assert.Equal(
            Enum.GetValues<DisplayKind>().OrderBy(kind => kind).ToArray(),
            kinds.OrderBy(kind => kind).ToArray());

        var folder = RepositoryCards();
        Assert.NotNull(folder);
        var loaded = CardFolder.Load(folder!);
        Assert.Equal(CardFolder.Samples.Count, loaded.Count);
        for (var i = 0; i < loaded.Count; i++)
        {
            Assert.Equal(CardFolder.Samples[i].FileName, loaded[i].FileName);
            Assert.Equal(CardFolder.Samples[i].Settings, loaded[i].Settings);
        }
    }

    [Fact]
    public void Chosen_folder_is_remembered_until_the_environment_overrides_it()
    {
        var folder = NewFolder();
        var other = NewFolder();
        var rememberFile = Path.Combine(folder, "folder.txt");
        var previous = Environment.GetEnvironmentVariable(CardFolder.EnvironmentVariable);
        Environment.SetEnvironmentVariable(CardFolder.EnvironmentVariable, null);
        try
        {
            CardFolder.Remember(other, rememberFile);
            Assert.Equal(Path.GetFullPath(other), Path.GetFullPath(CardFolder.Resolve(rememberFile)));

            Environment.SetEnvironmentVariable(CardFolder.EnvironmentVariable, folder);
            Assert.Equal(Path.GetFullPath(folder), Path.GetFullPath(CardFolder.Resolve(rememberFile)));
        }
        finally
        {
            Environment.SetEnvironmentVariable(CardFolder.EnvironmentVariable, previous);
            Directory.Delete(folder, true);
            Directory.Delete(other, true);
        }
    }

    [Fact]
    public void Prepare_seeds_only_a_missing_folder()
    {
        var folder = Path.Combine(Path.GetTempPath(), "command-cards-" + Guid.NewGuid().ToString("N"));
        var previous = Environment.GetEnvironmentVariable(CardFolder.EnvironmentVariable);
        Environment.SetEnvironmentVariable(CardFolder.EnvironmentVariable, folder);
        try
        {
            Assert.Equal(7, CardFolder.Load(CardFolder.PrepareDirectory()).Count);
            File.Delete(Path.Combine(folder, "01-последнее-значение.json"));
            CardFolder.PrepareDirectory();
            Assert.Equal(6, CardFolder.Load(folder).Count);
        }
        finally
        {
            Environment.SetEnvironmentVariable(CardFolder.EnvironmentVariable, previous);
            if (Directory.Exists(folder))
                Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void Output_changes_with_the_display_mode()
    {
        var ok = new CommandResult(0, "a\n\nb\n", "err", false, false, null);
        Assert.Equal("b", OutputFormat.Present(DisplayKind.LastValue, ok).Headline);
        Assert.Equal(["a", "b", "err"], OutputFormat.Present(DisplayKind.List, ok).Lines);

        var counted = OutputFormat.Present(DisplayKind.LastValue, new CommandResult(0, "303", "", false, false, null), "шт.");
        Assert.Equal("303", counted.Headline);
        Assert.Equal("шт.", counted.Unit);
        Assert.True(counted.Numeric);

        var percent = OutputFormat.Present(DisplayKind.LastValue, new CommandResult(0, "45%", "", false, false, null));
        Assert.Equal("45", percent.Headline);
        Assert.Equal("%", percent.Unit);

        var chart = OutputFormat.Present(DisplayKind.Chart, new CommandResult(0, "count: 12,5 items", "", false, false, null));
        Assert.Equal("12,5", chart.Headline);
        Assert.Equal(12.5, chart.ChartValue);

        var missing = OutputFormat.Present(DisplayKind.Chart, new CommandResult(0, "none", "", false, false, null));
        Assert.Equal("—", missing.Headline);
        Assert.Equal("Число не найдено", missing.Detail);
        Assert.Null(missing.ChartValue);

        var failed = OutputFormat.Present(DisplayKind.List, new CommandResult(2, "fail", "", false, false, null));
        Assert.Equal("Ошибка 2", failed.State);
        Assert.True(failed.Failed);
        Assert.Equal(["fail"], failed.Lines);

        var timed = OutputFormat.Present(DisplayKind.List, new CommandResult(-1, "part", "", true, false, null));
        Assert.Equal("Превышено время", timed.State);
        Assert.Equal("part", timed.Text);
        Assert.True(timed.Failed);

        var cancelled = OutputFormat.Present(DisplayKind.LastValue, new CommandResult(-1, "", "", false, true, null));
        Assert.Equal("Остановлено", cancelled.State);
        Assert.False(cancelled.Failed);
        Assert.False(cancelled.Ok);
    }

    [Fact]
    public void Chart_keeps_the_last_sixty_points()
    {
        var card = new CardModel(new CardDocument(
            "chart.json",
            new CardSettings("График", "Write-Output 1", 10, 20, DisplayKind.Chart, "шт."),
            null));

        for (var value = 1; value <= CardModel.ChartPoints + 5; value++)
        {
            var presented = OutputFormat.Present(
                DisplayKind.Chart,
                new CommandResult(0, value.ToString(), "", false, false, null),
                "шт.");
            card.Show(presented, card.Generation);
        }

        var series = Assert.IsType<LiveChartsCore.SkiaSharpView.LineSeries<LiveChartsCore.Defaults.DateTimePoint>>(Assert.Single(card.Series));
        var points = Assert.IsAssignableFrom<ICollection<LiveChartsCore.Defaults.DateTimePoint>>(series.Values);
        Assert.Equal(CardModel.ChartPoints, points.Count);
        Assert.Equal(6, points.First().Value);
        Assert.Equal(CardModel.ChartPoints + 5, points.Last().Value);
        Assert.Equal("шт.", card.UnitText);
    }

    [Fact]
    public void Append_keeps_new_lines_and_a_right_click_can_fill_the_block_command()
    {
        var rules = new[]
        {
            new LineRule(LineText.DefaultPattern,
            [
                new LineAction("Город этого IP", "city", ""),
                new LineAction("Копировать команду блокирования", "copy", LineText.DefaultBlockCommand)
            ])
        };
        var card = new CardModel(new CardDocument(
            "log.json",
            new CardSettings("Лог", "echo", 5, 20, DisplayKind.Append, "", 560, rules),
            null));

        card.Show(OutputFormat.Present(DisplayKind.Append, new CommandResult(0, "from 8.8.8.8 port 1\nnext", "", false, false, null)), card.Generation);
        card.Show(OutputFormat.Present(DisplayKind.Append, new CommandResult(0, "more 1.1.1.1", "", false, false, null)), card.Generation);

        Assert.Equal(3, card.AppendLines.Count);
        Assert.Equal(2, card.TailVersion);
        var ip = card.AppendLines[0].Pieces.Single(piece => piece.IsMatch);
        Assert.Equal("8.8.8.8", ip.MatchValue);
        Assert.Equal("iptables -I INPUT -s 8.8.8.8 -j DROP", LineText.Fill(LineText.DefaultBlockCommand, ip.MatchValue, ip.Groups));
        Assert.True(TailScroll.ShouldFollow(100, 40, 140));
        Assert.False(TailScroll.ShouldFollow(0, 40, 200));
    }

    [Fact]
    public void Append_card_shows_the_result_file_and_auto_update_appends_to_it()
    {
        var folder = NewFolder();
        try
        {
            var result = Path.Combine(folder, "result.txt");
            File.WriteAllText(result, "old line\n");
            var card = new CardModel(new CardDocument(
                Path.Combine(folder, "log.json"),
                new CardSettings("Лог", "echo", 5, 20, DisplayKind.Append, "", 320, null, result),
                null));

            Assert.Equal("old line", card.AppendLines.Single().Pieces.Single().Text);

            card.Show(OutputFormat.Present(DisplayKind.Append, new CommandResult(0, "manual", "", false, false, null)), card.Generation);
            Assert.DoesNotContain("manual", File.ReadAllText(result));

            card.SetAutomatic(true);
            Assert.Equal("old line", card.AppendLines.Single().Pieces.Single().Text);
            card.Show(OutputFormat.Present(DisplayKind.Append, new CommandResult(0, "fresh", "", false, false, null)), card.Generation);

            var saved = File.ReadAllText(result).Replace("\r\n", "\n");
            Assert.Equal("old line\nfresh\n", saved);
            Assert.Equal(["old line", "fresh"], card.AppendLines.Select(line => line.Pieces.Single().Text));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void Append_hides_lines_that_match_a_filter_and_does_not_save_them()
    {
        var folder = NewFolder();
        try
        {
            var result = Path.Combine(folder, "result.txt");
            File.WriteAllText(result, "keep me\nhide debug\n");
            var card = new CardModel(new CardDocument(
                Path.Combine(folder, "log.json"),
                new CardSettings("Лог", "echo", 5, 20, DisplayKind.Append, "", 320, null, result, ["hide"]),
                null));

            Assert.Equal("keep me", card.AppendLines.Single().Pieces.Single().Text);

            card.SetAutomatic(true);
            card.Show(
                OutputFormat.Present(DisplayKind.Append, new CommandResult(0, "hide noise\nvisible", "", false, false, null)),
                card.Generation);

            Assert.Equal(["keep me", "visible"], card.AppendLines.Select(line => line.Pieces.Single().Text));
            Assert.Equal("keep me\nhide debug\nvisible\n", File.ReadAllText(result).Replace("\r\n", "\n"));
        }
        finally
        {
            Directory.Delete(folder, true);
        }

        Assert.False(CardForm.TryCreate("a.json", "", "", "10", "20", DisplayKind.Append, "", "", "", "(", "", [], [], false, out _, out _, out var error));
        Assert.Contains("Фильтр", error);
    }

    [Fact]
    public void Append_shows_a_grouped_line_once()
    {
        var card = new CardModel(new CardDocument(
            "log.json",
            new CardSettings("Лог", "echo", 5, 20, DisplayKind.Append, "", 320, null, "", null, ["alpha"]),
            null));

        card.Show(
            OutputFormat.Present(DisplayKind.Append, new CommandResult(0, "alpha one\nalpha two\nbeta", "", false, false, null)),
            card.Generation);
        card.Show(
            OutputFormat.Present(DisplayKind.Append, new CommandResult(0, "alpha three\nok", "", false, false, null)),
            card.Generation);

        Assert.Equal(
            ["alpha one", "beta", "ok"],
            card.AppendLines.Select(line => line.Pieces.Single().Text));

        Assert.False(CardForm.TryCreate("a.json", "", "", "10", "20", DisplayKind.Append, "", "", "", "", "(", [], [], false, out _, out _, out var error));
        Assert.Contains("Группировка", error);
    }

    [Fact]
    public void Append_replaces_a_match_with_the_given_text()
    {
        var card = new CardModel(new CardDocument(
            "log.json",
            new CardSettings(
                "Лог",
                "echo",
                5,
                20,
                DisplayKind.Append,
                "",
                320,
                null,
                "",
                null,
                null,
                [new LineReplacement(@"\d+\.\d+\.\d+\.\d+", "(Мой)")]),
            null));

        card.Show(
            OutputFormat.Present(DisplayKind.Append, new CommandResult(0, "from 1.2.3.4 port 22\nfrom 9.9.9.9 port 22", "", false, false, null)),
            card.Generation);

        Assert.Equal(
            ["from (Мой) port 22", "from (Мой) port 22"],
            card.AppendLines.Select(line => line.Pieces.Single().Text));

        Assert.False(CardForm.TryCreate(
            "a.json", "", "", "10", "20", DisplayKind.Append, "", "", "", "", "", [],
            [new LineReplacement("(", "(Мой)")],
            false,
            out _, out _, out var error));
        Assert.Contains("Подмена", error);
    }

    [Fact]
    public void Change_history_keeps_each_non_empty_result()
    {
        var folder = NewFolder();
        try
        {
            var card = Path.Combine(folder, "порты.json");
            File.WriteAllText(card, "{}");
            ChangeHistory.Save(card, ["+ a", "- b"]);
            ChangeHistory.Save(card, []);
            ChangeHistory.Save(card, ["+ c"]);

            var entries = ChangeHistory.List(card);
            Assert.Equal(2, entries.Count);
            Assert.Contains("+ c", ChangeHistory.Read(entries[0].Path));
            Assert.Contains("+ a", ChangeHistory.Read(entries[1].Path));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void Command_is_encoded_for_powershell()
    {
        var info = CommandRunner.Create("Write-Output 1");

        Assert.Equal("powershell.exe", info.FileName);
        Assert.False(info.UseShellExecute);
        Assert.True(info.RedirectStandardOutput);
        Assert.Contains("Write-Output 1", CommandRunner.ScriptOf(info));
    }

    [Fact]
    public async Task Powershell_returns_text_and_an_exit_code()
    {
        var result = await CommandRunner.RunAsync("Write-Output 'привет'", 20, CancellationToken.None);
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("привет", result.Output);

        var failed = await CommandRunner.RunAsync("exit 3", 20, CancellationToken.None);
        Assert.Equal(3, failed.ExitCode);
        Assert.Equal("Ошибка 3", OutputFormat.Present(DisplayKind.LastValue, failed).State);

        var empty = await CommandRunner.RunAsync("   ", 5, CancellationToken.None);
        Assert.Equal("Команда не задана.", empty.Failure);
    }

    [Fact]
    public async Task Long_command_is_stopped_by_timeout_cancel_and_size()
    {
        var timed = await CommandRunner.RunAsync("Start-Sleep -Seconds 30", 2, CancellationToken.None);
        Assert.True(timed.TimedOut);
        Assert.False(timed.Cancelled);

        using var cts = new CancellationTokenSource();
        var running = CommandRunner.RunAsync("Start-Sleep -Seconds 30", 20, cts.Token);
        cts.CancelAfter(400);
        var cancelled = await running;
        Assert.True(cancelled.Cancelled);

        var big = await CommandRunner.RunAsync("'a' * 30000", 20, CancellationToken.None);
        Assert.Contains("вывод обрезан", big.Output);
        Assert.True(big.Output.Length < 30_000);
    }

    [Fact]
    public void Window_wraps_cards_in_file_order_and_runs_once()
    {
        var folder = NewFolder();
        var previous = Environment.GetEnvironmentVariable(CardFolder.EnvironmentVariable);
        try
        {
            CardFolder.Save(folder, "", "c.json", new CardSettings("Три", "Write-Output 3", 30, 20, DisplayKind.List));
            CardFolder.Save(folder, "", "a.json", new CardSettings("Число", "Write-Output 7", 30, 20, DisplayKind.LastValue));
            CardFolder.Save(folder, "", "d.json", new CardSettings("Четыре", "Write-Output 4", 30, 20, DisplayKind.List));
            CardFolder.Save(folder, "", "b.json", new CardSettings("Два", "Write-Output 2", 30, 20, DisplayKind.Chart));
            Environment.SetEnvironmentVariable(CardFolder.EnvironmentVariable, folder);

            Exception? error = null;
            var thread = new Thread(() =>
            {
                Application? application = null;
                MainWindow? window = null;
                try
                {
                    application = new Application();
                    window = new MainWindow
                    {
                        Width = 760,
                        Height = 400,
                        ShowInTaskbar = false
                    };
                    window.Show();
                    window.UpdateLayout();

                    Assert.Equal(["a.json", "b.json", "c.json", "d.json"], window.Cards.Select(card => card.FileName));

                    var cards = Find<Border>(window).Where(border => Equals(border.Tag, "card")).ToList();
                    Assert.Equal(4, cards.Count);
                    Point Of(string name)
                    {
                        var border = cards.Single(item => ((CardModel)item.DataContext).FileName == name);
                        return border.TranslatePoint(new Point(0, 0), window);
                    }

                    var first = Of("a.json");
                    var second = Of("b.json");
                    var third = Of("c.json");
                    Assert.True(second.X > first.X + 200, $"x {first.X} {second.X}");
                    Assert.True(Math.Abs(first.Y - second.Y) < 3, $"y {first.Y} {second.Y}");
                    Assert.True(third.Y > first.Y + 40, $"wrap {first.Y} {third.Y}");
                    Assert.Equal(ScrollBarVisibility.Disabled, window.BoardScroll.HorizontalScrollBarVisibility);
                    Assert.Equal(ScrollBarVisibility.Auto, window.BoardScroll.VerticalScrollBarVisibility);
                    Assert.True(window.BoardScroll.ScrollableHeight > 0, $"scroll {window.BoardScroll.ScrollableHeight} extent {window.BoardScroll.ExtentHeight} view {window.BoardScroll.ViewportHeight}");

                    var run = Find<Button>(window).First(button =>
                        AutomationProperties.GetAutomationId(button) == "RunOnce"
                        && ReferenceEquals(button.DataContext, window.Cards[0]));
                    Assert.Equal("Выполнить один раз", run.ToolTip);
                    var auto = Find<Button>(window).First(button =>
                        AutomationProperties.GetAutomationId(button) == "AutoCard"
                        && ReferenceEquals(button.DataContext, window.Cards[0]));
                    Assert.Equal("Автообновление", auto.ToolTip);
                    var stopAll = Find<Button>(window).First(button => AutomationProperties.GetAutomationId(button) == "StopAll");
                    Assert.Equal("Остановить все карточки", stopAll.ToolTip);
                    Assert.False(window.Cards[0].IsAutomatic);

                    var frame = new DispatcherFrame();
                    var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
                    timer.Tick += (_, _) => frame.Continue = false;
                    var card = window.Cards[0];
                    card.PropertyChanged += (_, _) =>
                    {
                        if (!card.IsRunning && card.HasResult)
                            frame.Continue = false;
                    };
                    timer.Start();
                    run.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Dispatcher.PushFrame(frame);
                    timer.Stop();

                    Assert.False(card.IsRunning);
                    Assert.True(card.Headline == "7", $"{card.Headline} / {card.StateLabel} / {card.BodyText}");
                    Assert.Equal("Готово", card.StateLabel);

                    auto.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert.True(card.IsAutomatic);
                    Assert.True(stopAll.IsEnabled);
                    stopAll.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert.False(card.IsAutomatic);
                    Assert.DoesNotContain(window.Cards, item => item.IsAutomatic);

                    var startAll = Find<Button>(window).First(button => AutomationProperties.GetAutomationId(button) == "StartAll");
                    Assert.Equal("Автообновление всех карточек", startAll.ToolTip);
                    Assert.True(startAll.IsEnabled);
                    startAll.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert.All(window.Cards, item => Assert.True(item.IsAutomatic));
                    stopAll.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert.DoesNotContain(window.Cards, item => item.IsAutomatic);

                    var dialog = new SettingsWindow(
                        folder,
                        card.FilePath,
                        card.FileName,
                        card.Settings,
                        allowDelete: true)
                    {
                        Owner = window
                    };
                    dialog.Show();
                    dialog.UpdateLayout();
                    Assert.Equal("a.json", dialog.FileNameBox.Text);
                    Assert.Equal("Число", dialog.TitleBox.Text);
                    Assert.Equal("Write-Output 7", dialog.CommandBox.Text);
                    Assert.Equal("30", dialog.IntervalBox.Text);
                    Assert.Equal("", dialog.UnitBox.Text);
                    Assert.Equal("20", dialog.TimeoutBox.Text);
                    Assert.Equal(DisplayKind.LastValue, dialog.DisplayBox.SelectedValue);
                    Assert.Equal(4, dialog.DisplayBox.Items.Count);
                    Assert.Equal("320", dialog.WidthBox.Text);
                    dialog.Close();

                    var logCard = window.Cards[0];
                    logCard.Replace(new CardDocument(
                        logCard.FilePath,
                        new CardSettings("Лог", "echo", 5, 20, DisplayKind.Append, "", 420),
                        null), keepResult: false);
                    var logLine = "2026-12-02 sshd Failed password for root from 8.8.8.8 port 51222";
                    for (var n = 0; n < 30; n++)
                    {
                        logCard.Show(
                            OutputFormat.Present(DisplayKind.Append, new CommandResult(0, logLine, "", false, false, null)),
                            logCard.Generation);
                    }

                    window.Dispatcher.Invoke(static () => { }, DispatcherPriority.ContextIdle);
                    window.UpdateLayout();
                    var logScroll = Find<ScrollViewer>(window).First(viewer =>
                        TailScroll.GetFollow(viewer) && viewer.IsVisible);
                    Assert.True(
                        logScroll.ScrollableHeight > 0,
                        $"log scroll {logScroll.ScrollableHeight} extent {logScroll.ExtentHeight} view {logScroll.ViewportHeight} h {logScroll.ActualHeight}");
                    Assert.True(
                        logScroll.VerticalOffset >= logScroll.ScrollableHeight - 2,
                        $"offset {logScroll.VerticalOffset} scrollable {logScroll.ScrollableHeight}");

                    logScroll.ScrollToVerticalOffset(0);
                    window.Dispatcher.Invoke(static () => { }, DispatcherPriority.ContextIdle);
                    var parked = logScroll.VerticalOffset;
                    logCard.Show(
                        OutputFormat.Present(DisplayKind.Append, new CommandResult(0, logLine, "", false, false, null)),
                        logCard.Generation);
                    window.Dispatcher.Invoke(static () => { }, DispatcherPriority.ContextIdle);
                    window.UpdateLayout();
                    Assert.True(logScroll.VerticalOffset <= parked + 2, $"parked {parked} now {logScroll.VerticalOffset}");

                    logScroll.ScrollToBottom();
                    window.Dispatcher.Invoke(static () => { }, DispatcherPriority.ContextIdle);
                    logCard.Show(
                        OutputFormat.Present(DisplayKind.Append, new CommandResult(0, logLine, "", false, false, null)),
                        logCard.Generation);
                    window.Dispatcher.Invoke(static () => { }, DispatcherPriority.ContextIdle);
                    window.UpdateLayout();
                    Assert.True(
                        logScroll.VerticalOffset >= logScroll.ScrollableHeight - 2,
                        $"follow offset {logScroll.VerticalOffset} scrollable {logScroll.ScrollableHeight}");

                    var atEnd = logScroll.VerticalOffset;
                    var wheel = new MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, 120)
                    {
                        RoutedEvent = UIElement.PreviewMouseWheelEvent
                    };
                    logScroll.RaiseEvent(wheel);
                    logScroll.UpdateLayout();
                    Assert.True(wheel.Handled && logScroll.VerticalOffset < atEnd - 10, $"wheel handled {wheel.Handled} {atEnd} -> {logScroll.VerticalOffset} range {logScroll.ScrollableHeight}");

                    var logBox = Find<RichTextBox>(window).Single(box => box.IsVisible);
                    logBox.Focus();
                    logBox.SelectAll();
                    Assert.Contains("8.8.8.8", logBox.Selection.Text);
                    var logRun = ((System.Windows.Documents.Paragraph)logBox.Document.Blocks.FirstBlock).Inlines.FirstInline as System.Windows.Documents.Run;
                    Assert.Equal(Colors.White, (logRun?.Foreground as SolidColorBrush)?.Color);
                    Assert.True(logBox.IsReadOnly);
                    ApplicationCommands.Copy.Execute(null, logBox);
                    Assert.Contains("8.8.8.8", Clipboard.GetText());
                }
                catch (Exception ex)
                {
                    error = ex;
                }
                finally
                {
                    window?.Close();
                    application?.Shutdown();
                    Dispatcher.CurrentDispatcher.InvokeShutdown();
                }
            });

            thread.IsBackground = true;
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(45)), error?.ToString());
            Assert.Null(error?.ToString());
        }
        finally
        {
            Environment.SetEnvironmentVariable(CardFolder.EnvironmentVariable, previous);
            if (Directory.Exists(folder))
                Directory.Delete(folder, true);
        }
    }

    private static string NewFolder()
    {
        var folder = Path.Combine(Path.GetTempPath(), "command-cards-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        return folder;
    }

    private static string? RepositoryCards()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Monitoring.slnx")))
                return Path.Combine(dir.FullName, "src", "CommandCards", "cards");

            dir = dir.Parent;
        }

        return null;
    }

    private static IEnumerable<T> Find<T>(DependencyObject root) where T : DependencyObject
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match)
                yield return match;

            foreach (var nested in Find<T>(child))
                yield return nested;
        }
    }
}
