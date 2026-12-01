using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace CommandCards;

public partial class MainWindow : Window, INotifyPropertyChanged
{
    private readonly ObservableCollection<CardModel> _cards = new();
    private readonly Dictionary<CardModel, DispatcherTimer> _timers = new();
    private readonly Dictionary<CardModel, CancellationTokenSource> _runs = new();
    private FileSystemWatcher? _watcher;
    private DispatcherTimer? _reloadTimer;
    private bool _automatic;
    private string _folder = "";

    public MainWindow()
    {
        InitializeComponent();
        _folder = CardFolder.PrepareDirectory();
        FolderPath = _folder;
        DataContext = this;
        LoadCards(keepResults: false);
        WatchFolder();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<CardModel> Cards => _cards;
    public string FolderPath { get; private set; }
    public string AutoStatus { get; private set; } = "Автозапуск выключен.";
    public bool IsAutomatic => _automatic;
    public bool CanStart => !_automatic;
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
        _automatic = false;
        foreach (var card in _cards.ToArray())
            StopCard(card);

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

    private void Refresh_Click(object sender, RoutedEventArgs e) => LoadCards(keepResults: true);

    private void Start_Click(object sender, RoutedEventArgs e) => StartAutomatic();

    private void Stop_Click(object sender, RoutedEventArgs e) => StopAutomatic();

    private void Run_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: CardModel card })
            _ = RunAsync(card);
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

    private void StartAutomatic()
    {
        if (_automatic)
            return;

        _automatic = true;
        UpdateAuto();
        foreach (var card in _cards)
            EnsureTimer(card, runNow: true);
    }

    private void StopAutomatic()
    {
        if (!_automatic)
            return;

        _automatic = false;
        UpdateAuto();
        foreach (var card in _cards.ToArray())
            StopCard(card);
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

        if (_automatic)
        {
            foreach (var card in ordered)
            {
                var hadTimer = _timers.ContainsKey(card);
                EnsureTimer(card, runNow: false);
                if (!hadTimer)
                    _ = RunAsync(card);
            }
        }

        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasCards)));
    }

    private async Task RunAsync(CardModel card)
    {
        if (card.IsRunning || !string.IsNullOrWhiteSpace(card.LoadError))
            return;

        if (string.IsNullOrWhiteSpace(card.Settings.Command))
        {
            card.ShowMessage("Команда не задана", "В настройках нет команды.", failed: true);
            return;
        }

        var generation = card.Generation;
        var cts = new CancellationTokenSource();
        _runs[card] = cts;
        card.MarkRunning();
        try
        {
            var result = await CommandRunner.RunAsync(card.Settings.Command, card.Settings.TimeoutSeconds, cts.Token);
            card.Show(OutputFormat.Present(card.Settings.Display, result), generation);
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

    private void StopCard(CardModel card)
    {
        if (_timers.Remove(card, out var timer))
            timer.Stop();

        CancelRun(card);
    }

    private void CancelRun(CardModel card)
    {
        if (_runs.Remove(card, out var cts))
            cts.Cancel();
    }

    private void UpdateAuto()
    {
        AutoStatus = _automatic
            ? "Автозапуск включён. Команды повторяются по интервалу каждой карточки."
            : "Автозапуск выключен.";
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsAutomatic)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CanStart)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(AutoStatus)));
    }

    private void WatchFolder()
    {
        _reloadTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        _reloadTimer.Tick += (_, _) =>
        {
            _reloadTimer.Stop();
            LoadCards(keepResults: true);
        };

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
