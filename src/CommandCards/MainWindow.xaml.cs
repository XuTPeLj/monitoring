using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Threading;

namespace CommandCards;

public partial class MainWindow : Window, INotifyPropertyChanged
{
    private readonly ObservableCollection<CardModel> _cards = new();
    private readonly Dictionary<CardModel, DispatcherTimer> _timers = new();
    private readonly Dictionary<CardModel, CancellationTokenSource> _runs = new();
    private FileSystemWatcher? _watcher;
    private DispatcherTimer? _reloadTimer;
    private string _folder = "";

    public MainWindow()
    {
        InitializeComponent();
        _folder = CardFolder.StartupDirectory();
        FolderPath = _folder;
        DataContext = this;
        LoadCards(keepResults: false);
        WatchFolder();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<CardModel> Cards => _cards;
    public string FolderPath { get; private set; }
    public string AutoStatus { get; private set; } = "Автообновление выключено.";
    public bool CanStartAll => _cards.Any(card => !card.IsAutomatic);
    public bool CanStopAll => _cards.Any(card => card.IsAutomatic || card.IsRunning);
    public bool HasCards => _cards.Count > 0;

    protected override void OnClosed(EventArgs e)
    {
        if (_watcher is not null)
        {
            _watcher.EnableRaisingEvents = false;
            _watcher.Dispose();
            _watcher = null;
        }

        _reloadTimer?.Stop();
        _reloadTimer = null;
        foreach (var card in _cards.ToArray())
            StopCard(card, updateChrome: false);

        base.OnClosed(e);
    }

    private void New_Click(object sender, RoutedEventArgs e)
    {
        var fileName = CardFolder.NextFileName(_folder);
        var outcome = SettingsWindow.Show(
            this,
            _folder,
            "",
            fileName,
            CardSettings.Default with { Title = "Новая карточка" },
            allowDelete: false,
            out _);
        if (outcome == SettingsOutcome.Saved)
            LoadCards(keepResults: true);
    }

    private void Log_RightClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is not RichTextBox box)
            return;

        var pointer = box.GetPositionFromPoint(e.GetPosition(box), snapToText: true);
        if (pointer?.Parent is not Run { Tag: LinePiece piece } || !piece.IsMatch || piece.Actions.Count == 0)
            return;

        e.Handled = true;
        var menu = new ContextMenu { PlacementTarget = box };
        var selected = box.Selection is { IsEmpty: false } ? box.Selection.Text : piece.Text;
        if (!string.IsNullOrEmpty(selected))
        {
            var copy = new MenuItem { Header = "Копировать" };
            var text = selected;
            copy.Click += (_, _) => Clipboard.SetText(text);
            menu.Items.Add(copy);
        }

        foreach (var action in piece.Actions)
        {
            var item = new MenuItem { Header = action.Title };
            var chosen = action;
            var matched = piece;
            item.Click += (_, _) => RunAction(chosen, matched);
            menu.Items.Add(item);
        }

        menu.IsOpen = true;
    }

    private async void RunAction(LineAction action, LinePiece piece)
    {
        if (action.Kind == "copy")
        {
            var command = LineText.Fill(action.Command, piece.MatchValue, piece.Groups);
            Clipboard.SetText(command);
            MessageBox.Show(this, command, "Команда скопирована");
            return;
        }

        if (action.Kind != "city")
            return;

        var ip = LineText.IpOf(piece.MatchValue, piece.Groups);
        if (ip is null)
        {
            MessageBox.Show(this, "В выделенном фрагменте нет IP-адреса.", "Город IP");
            return;
        }

        try
        {
            var place = await IpCity.LookupAsync(ip);
            MessageBox.Show(this, place, "Город IP");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            MessageBox.Show(this, "Не удалось определить город.", "Город IP");
        }
    }

    private void Refresh_Click(object sender, RoutedEventArgs e) => LoadCards(keepResults: true);

    private void ChooseFolder_Click(object sender, RoutedEventArgs e)
    {
        var current = Directory.Exists(_folder) ? Path.GetFullPath(_folder) : "";
        var parent = string.IsNullOrEmpty(current) ? "" : Directory.GetParent(current)?.FullName ?? "";
        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = "Папка настроек",
            InitialDirectory = parent.Length > 0 ? parent : current,
            Multiselect = false
        };
        if (current.Length > 0)
            dialog.FolderName = current;

        if (dialog.ShowDialog(this) != true || string.IsNullOrWhiteSpace(dialog.FolderName))
            return;

        UseFolder(dialog.FolderName);
    }

    private void UseFolder(string path)
    {
        Directory.CreateDirectory(path);
        StopAll();
        _folder = Path.GetFullPath(path);
        FolderPath = _folder;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(FolderPath)));
        CardFolder.Remember(_folder);
        LoadCards(keepResults: false);
        AttachWatcher();
    }

    private void StartAll_Click(object sender, RoutedEventArgs e) => StartAll();

    private void StopAll_Click(object sender, RoutedEventArgs e) => StopAll();

    private void AutoCard_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: CardModel card })
            return;

        if (card.IsAutomatic)
            StopCard(card);
        else
            StartCard(card);
    }

    private void Run_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: CardModel card })
            _ = RunAsync(card);
    }

    private void History_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: CardModel card })
            return;

        new HistoryWindow(card.FilePath, card.Heading) { Owner = this }.ShowDialog();
    }

    private void Configure_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: CardModel card })
            return;

        var outcome = SettingsWindow.Show(
            this,
            _folder,
            card.FilePath,
            card.FileName,
            card.Settings,
            allowDelete: true,
            out _);
        if (outcome != SettingsOutcome.Cancel)
            LoadCards(keepResults: true);
    }

    private void StartCard(CardModel card)
    {
        card.SetAutomatic(true);
        EnsureTimer(card, runNow: true);
        UpdateChrome();
    }

    private void StartAll()
    {
        foreach (var card in _cards.ToArray())
        {
            if (card.IsAutomatic)
                continue;

            card.SetAutomatic(true);
            EnsureTimer(card, runNow: true);
        }

        UpdateChrome();
    }

    private void StopAll()
    {
        foreach (var card in _cards.ToArray())
            StopCard(card, updateChrome: false);

        UpdateChrome();
    }

    private void LoadCards(bool keepResults)
    {
        IReadOnlyList<CardDocument> documents;
        try
        {
            documents = CardFolder.Load(_folder);
        }
        catch (IOException)
        {
            return;
        }

        var byPath = _cards.ToDictionary(card => card.FilePath, StringComparer.OrdinalIgnoreCase);
        var ordered = new List<CardModel>(documents.Count);
        foreach (var document in documents)
        {
            if (byPath.Remove(document.FilePath, out var existing))
            {
                if (existing.Replace(document, keepResults))
                    CancelRun(existing);

                ordered.Add(existing);
            }
            else
            {
                ordered.Add(new CardModel(document));
            }
        }

        foreach (var leftover in byPath.Values.ToArray())
        {
            StopCard(leftover);
            _cards.Remove(leftover);
        }

        for (var i = 0; i < ordered.Count; i++)
        {
            var card = ordered[i];
            var index = _cards.IndexOf(card);
            if (index < 0)
                _cards.Insert(i, card);
            else if (index != i)
                _cards.Move(index, i);
        }

        foreach (var card in ordered)
        {
            if (!card.IsAutomatic)
                continue;

            var hadTimer = _timers.ContainsKey(card);
            EnsureTimer(card, runNow: false);
            if (!hadTimer)
                _ = RunAsync(card);
        }

        UpdateChrome();
    }

    private async Task RunAsync(CardModel card)
    {
        if (card.IsRunning || !string.IsNullOrWhiteSpace(card.LoadError))
            return;

        if (string.IsNullOrWhiteSpace(card.Settings.Command))
        {
            card.ShowMessage("Команда не задана", "В настройках нет команды.", failed: true);
            UpdateChrome();
            return;
        }

        var generation = card.Generation;
        var cts = new CancellationTokenSource();
        _runs[card] = cts;
        card.MarkRunning();
        UpdateChrome();
        try
        {
            var result = await CommandRunner.RunAsync(card.Settings.Command, card.Settings.TimeoutSeconds, cts.Token);
            card.Show(OutputFormat.Present(card.Settings.Display, result, card.Settings.Unit), generation);
            if (card.Settings.KeepHistory && result.ExitCode == 0 && !result.TimedOut && !result.Cancelled && card.Lines.Count > 0)
                ChangeHistory.Save(card.FilePath, card.Lines);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            card.Show(OutputFormat.Present(card.Settings.Display, CommandResult.Failed(ex.Message)), generation);
        }
        finally
        {
            if (_runs.TryGetValue(card, out var current) && ReferenceEquals(current, cts))
                _runs.Remove(card);

            cts.Dispose();
            card.MarkFinished(generation);
            UpdateChrome();
        }
    }

    private void EnsureTimer(CardModel card, bool runNow)
    {
        var interval = TimeSpan.FromSeconds(Math.Max(1, card.Settings.IntervalSeconds));
        if (_timers.TryGetValue(card, out var timer))
        {
            if (timer.Interval != interval)
                timer.Interval = interval;
        }
        else
        {
            timer = new DispatcherTimer { Interval = interval };
            timer.Tick += (_, _) => _ = RunAsync(card);
            _timers[card] = timer;
            timer.Start();
        }

        if (runNow)
            _ = RunAsync(card);
    }

    private void StopCard(CardModel card, bool updateChrome = true)
    {
        card.SetAutomatic(false);
        if (_timers.Remove(card, out var timer))
            timer.Stop();

        CancelRun(card);
        if (updateChrome)
            UpdateChrome();
    }

    private void CancelRun(CardModel card)
    {
        if (_runs.Remove(card, out var cts))
            cts.Cancel();
    }

    private void UpdateChrome()
    {
        var count = _cards.Count(card => card.IsAutomatic);
        AutoStatus = count == 0
            ? "Автообновление выключено."
            : $"Автообновление включено: {count}.";
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CanStartAll)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CanStopAll)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(AutoStatus)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasCards)));
    }

    private void WatchFolder()
    {
        if (_reloadTimer is null)
        {
            _reloadTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            _reloadTimer.Tick += (_, _) =>
            {
                _reloadTimer.Stop();
                LoadCards(keepResults: true);
            };
        }

        AttachWatcher();
    }

    private void AttachWatcher()
    {
        if (_watcher is not null)
        {
            _watcher.EnableRaisingEvents = false;
            _watcher.Dispose();
        }

        _watcher = new FileSystemWatcher(_folder, "*.json")
        {
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.CreationTime | NotifyFilters.Size,
            EnableRaisingEvents = true
        };
        FileSystemEventHandler queue = (_, _) => QueueReload();
        _watcher.Created += queue;
        _watcher.Changed += queue;
        _watcher.Deleted += queue;
        _watcher.Renamed += (_, _) => QueueReload();
    }

    private void QueueReload()
    {
        if (Dispatcher.HasShutdownStarted)
            return;

        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (_reloadTimer is null)
                return;

            _reloadTimer.Stop();
            _reloadTimer.Start();
        }));
    }
}
