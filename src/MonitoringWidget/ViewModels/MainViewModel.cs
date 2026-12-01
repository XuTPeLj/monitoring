using System.Collections.ObjectModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LiveChartsCore;
using LiveChartsCore.Defaults;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using LiveChartsCore.SkiaSharpView.Painting.Effects;
using MonitoringWidget.Models;
using MonitoringWidget.Services;
using SkiaSharp;

namespace MonitoringWidget.ViewModels;

public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    private readonly IMetricsSource _source;
    private readonly DispatcherTimer _timer;
    private readonly Dictionary<string, MetricCardViewModel> _cards = new(StringComparer.Ordinal);
    private readonly LineSeries<DateTimePoint> _valueLine;
    private readonly LineSeries<DateTimePoint> _limitLine;
    private readonly ScatterSeries<DateTimePoint> _criticalPoints;
    private readonly Axis _yAxis;
    private readonly AppSettings _settings;
    private string? _axisPeriod;

    public MainViewModel(IMetricsSource source)
    {
        _source = source;
        _settings = SettingsStore.Load();
        SettingsForm = SettingsFormViewModel.From(_settings);
        _valueLine = new LineSeries<DateTimePoint>
        {
            Name = "Значение",
            Values = Array.Empty<DateTimePoint>(),
            GeometrySize = 0,
            GeometryFill = null,
            GeometryStroke = null,
            LineSmoothness = 0.25,
            AnimationsSpeed = TimeSpan.Zero,
            Stroke = new SolidColorPaint(ChartPalette.Accent) { StrokeThickness = 2.2f },
            Fill = new LinearGradientPaint(
                ChartPalette.Accent.WithAlpha(55),
                SKColors.Transparent,
                new SKPoint(0, 0),
                new SKPoint(0, 1)),
            YToolTipLabelFormatter = FormatValueTooltip
        };
        _limitLine = new LineSeries<DateTimePoint>
        {
            Name = "Порог",
            Values = Array.Empty<DateTimePoint>(),
            GeometrySize = 0,
            GeometryFill = null,
            GeometryStroke = null,
            Fill = null,
            LineSmoothness = 0,
            IsHoverable = false,
            AnimationsSpeed = TimeSpan.Zero,
            Stroke = new SolidColorPaint(ChartPalette.Limit)
            {
                StrokeThickness = 1.2f,
                PathEffect = new DashEffect([6f, 5f], 0)
            }
        };
        _criticalPoints = new ScatterSeries<DateTimePoint>
        {
            Name = "Критично",
            Values = Array.Empty<DateTimePoint>(),
            GeometrySize = 7,
            IsHoverable = false,
            AnimationsSpeed = TimeSpan.Zero,
            Fill = new SolidColorPaint(ChartPalette.Critical),
            Stroke = new SolidColorPaint(ChartPalette.Critical) { StrokeThickness = 0 }
        };
        _yAxis = new Axis
        {
            TextSize = 11,
            LabelsPaint = new SolidColorPaint(ChartPalette.Label),
            SeparatorsPaint = new SolidColorPaint(ChartPalette.Grid) { StrokeThickness = 1 },
            TicksPaint = null,
            AnimationsSpeed = TimeSpan.Zero,
            MinLimit = 0,
            MaxLimit = 1
        };

        ChartSeries = [_valueLine, _limitLine, _criticalPoints];
        ChartYAxes = [_yAxis];
        ChartXAxes = CreateXAxis("1h", DateTime.Now.AddHours(-1), DateTime.Now);
        TooltipTextPaint = new SolidColorPaint(ChartPalette.TooltipText);
        TooltipBackgroundPaint = new SolidColorPaint(ChartPalette.TooltipBackground);

        foreach (var server in ServerCatalog.All)
        {
            var board = new ServerBoardViewModel(server.Id, server.Title);
            foreach (var groupName in MetricCatalog.GroupOrder)
            {
                var group = new MetricGroupViewModel(groupName);
                foreach (var profile in MetricCatalog.All.Where(item => item.Group == groupName))
                {
                    var card = new MetricCardViewModel(profile, server.Id, server.Title);
                    _cards[card.Name] = card;
                    group.Cards.Add(card);
                    if (profile.IsPing)
                        board.Pings.Add(card);
                }

                board.Groups.Add(group);
            }

            Servers.Add(board);
        }

        SelectedName = MetricKey.Compose(ServerCatalog.All[0].Id, "db_running_queries");
        MarkSelected();
        ApplyDisplay();
        Refresh();

        _timer = new DispatcherTimer { Interval = RefreshInterval() };
        _timer.Tick += (_, _) => Refresh();
        _timer.Start();
    }

    public ObservableCollection<ServerBoardViewModel> Servers { get; } = new();

    public ObservableCollection<PeriodOption> Periods { get; } =
    [
        new() { Key = "15m", Label = "15 мин" },
        new() { Key = "30m", Label = "30 мин" },
        new() { Key = "1h", Label = "1 ч", IsSelected = true },
        new() { Key = "6h", Label = "6 ч" },
        new() { Key = "12h", Label = "12 ч" },
        new() { Key = "24h", Label = "24 ч" }
    ];

    public ISeries[] ChartSeries { get; }

    public SolidColorPaint TooltipTextPaint { get; }

    public SolidColorPaint TooltipBackgroundPaint { get; }

    [ObservableProperty]
    private bool _isCompact = true;

    [ObservableProperty]
    private bool _isPinned = true;

    [ObservableProperty]
    private bool _isSettingsOpen;

    [ObservableProperty]
    private bool _hasVisibleServers = true;

    [ObservableProperty]
    private SettingsFormViewModel _settingsForm;

    [ObservableProperty]
    private string _selectedPeriod = "1h";

    [ObservableProperty]
    private string? _selectedName;

    [ObservableProperty]
    private string _generatedAtText = "--:--:--";

    [ObservableProperty]
    private int _criticalCount;

    [ObservableProperty]
    private bool _hasCritical;

    [ObservableProperty]
    private bool _hasStale;

    [ObservableProperty]
    private string _chartTitle = string.Empty;

    [ObservableProperty]
    private string _chartValueText = "—";

    [ObservableProperty]
    private string _chartUnit = string.Empty;

    [ObservableProperty]
    private bool _chartHasUnit;

    [ObservableProperty]
    private bool _chartCritical;

    [ObservableProperty]
    private bool _chartStale;

    [ObservableProperty]
    private string _chartStatusText = string.Empty;

    [ObservableProperty]
    private bool _chartShowStatus;

    [ObservableProperty]
    private string _chartLimitText = string.Empty;

    [ObservableProperty]
    private bool _chartHasLimit;

    [ObservableProperty]
    private bool _chartShowsLimitLine;

    [ObservableProperty]
    private string _chartRangeText = string.Empty;

    [ObservableProperty]
    private int _displayRevision;

    [ObservableProperty]
    private Axis[] _chartXAxes = [];

    [ObservableProperty]
    private Axis[] _chartYAxes = [];

    public string Subtitle => $"Обновлено {GeneratedAtText} · демо";

    public string CriticalChipText => $"критичных: {CriticalCount}";

    public string PinGlyph => IsPinned ? "\uE77A" : "\uE718";

    public string PinToolTip => IsPinned ? "Открепить" : "Поверх всех окон";

    public string ModeGlyph => IsCompact ? "\uE740" : "\uE73F";

    public string ModeToolTip => IsCompact ? "Развернуть" : "Компактный вид";

    public void Dispose() => _timer.Stop();

    partial void OnGeneratedAtTextChanged(string value) => OnPropertyChanged(nameof(Subtitle));

    partial void OnCriticalCountChanged(int value) => OnPropertyChanged(nameof(CriticalChipText));

    partial void OnIsPinnedChanged(bool value)
    {
        OnPropertyChanged(nameof(PinGlyph));
        OnPropertyChanged(nameof(PinToolTip));
    }

    partial void OnIsCompactChanged(bool value)
    {
        OnPropertyChanged(nameof(ModeGlyph));
        OnPropertyChanged(nameof(ModeToolTip));
    }

    [RelayCommand]
    private void ToggleCompact() => IsCompact = !IsCompact;

    [RelayCommand]
    private void TogglePin() => IsPinned = !IsPinned;

    [RelayCommand]
    private void OpenSettings()
    {
        SettingsForm = SettingsFormViewModel.From(_settings);
        IsSettingsOpen = true;
    }

    [RelayCommand]
    private void CancelSettings() => IsSettingsOpen = false;

    [RelayCommand]
    private void SaveSettings()
    {
        if (!SettingsForm.TryBuild(out var next))
            return;

        _settings.ApiBaseUrl = next.ApiBaseUrl;
        _settings.ApiToken = next.ApiToken;
        _settings.RefreshSeconds = next.RefreshSeconds;
        _settings.TimeoutSeconds = next.TimeoutSeconds;
        _settings.VisibleMetrics = next.VisibleMetrics;
        SettingsStore.Save(_settings);
        _timer.Interval = RefreshInterval();
        ApplyDisplay();
        Recount();
        IsSettingsOpen = false;
    }

    [RelayCommand]
    private void SelectMetric(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || !_cards.ContainsKey(name))
            return;

        SelectedName = name;
        MarkSelected();
        if (IsCompact)
            IsCompact = false;

        UpdateChart();
    }

    [RelayCommand]
    private void SelectPeriod(string? period)
    {
        if (string.IsNullOrWhiteSpace(period) || period == SelectedPeriod)
            return;

        SelectedPeriod = period;
        foreach (var item in Periods)
            item.IsSelected = item.Key == period;

        UpdateChart();
    }

    private void Refresh()
    {
        var snapshot = _source.GetSnapshot();
        GeneratedAtText = snapshot.GeneratedAt.ToString("HH:mm:ss");
        var sparkFrom = snapshot.GeneratedAt.AddHours(-1);

        foreach (var reading in snapshot.Metrics)
        {
            var card = GetOrCreate(reading);
            var history = _source.GetHistory(reading.Name, "1h");
            var spark = history.Records.Where(record => record.Time >= sparkFrom).TakeLast(90).ToArray();
            card.Apply(reading, spark);
        }

        Recount();
        UpdateChart();
    }

    private void ApplyDisplay()
    {
        foreach (var board in Servers)
        {
            foreach (var group in board.Groups)
            {
                foreach (var card in group.Cards)
                    card.IsShown = IsMetricVisible(card.Metric);

                group.IsShown = group.Cards.Any(card => card.IsShown);
            }

            board.IsShown = board.Groups.Any(group => group.IsShown);
        }

        HasVisibleServers = Servers.Any(board => board.IsShown);
        DisplayRevision++;
    }

    private void Recount()
    {
        CriticalCount = _cards.Values.Count(card => card.IsShown && card.Critical);
        HasCritical = CriticalCount > 0;
        HasStale = _cards.Values.Any(card => card.IsShown && card.Stale);
    }

    private bool IsMetricVisible(string metric) =>
        !_settings.VisibleMetrics.TryGetValue(metric, out var visible) || visible;

    private TimeSpan RefreshInterval() =>
        TimeSpan.FromSeconds(Math.Clamp(_settings.RefreshSeconds, 1, 300));

    private MetricCardViewModel GetOrCreate(MetricReading reading)
    {
        if (_cards.TryGetValue(reading.Name, out var existing))
            return existing;

        var metric = string.IsNullOrEmpty(reading.Metric) ? MetricKey.MetricOf(reading.Name) : reading.Metric;
        var serverId = string.IsNullOrEmpty(reading.Server) ? "main" : reading.Server;
        var serverTitle = string.IsNullOrEmpty(reading.ServerTitle) ? serverId : reading.ServerTitle;
        var profile = MetricCatalog.Find(metric) ?? new MetricProfile
        {
            Name = metric,
            Title = metric,
            Group = "Прочее",
            Unit = reading.Unit,
            MetricParam = reading.MetricParam,
            Format = "0",
            Limit = reading.Value?.Limit ?? 0,
            Max = reading.Value?.Max ?? 0
        };

        var card = new MetricCardViewModel(profile, serverId, serverTitle);
        _cards[card.Name] = card;
        var board = Servers.FirstOrDefault(item => item.Id == serverId);
        if (board is null)
        {
            board = new ServerBoardViewModel(serverId, serverTitle);
            Servers.Add(board);
        }

        var group = board.Groups.FirstOrDefault(item => item.Name == profile.Group);
        if (group is null)
        {
            group = new MetricGroupViewModel(profile.Group);
            board.Groups.Add(group);
        }

        group.Cards.Add(card);
        if (profile.IsPing)
            board.Pings.Add(card);

        card.IsShown = IsMetricVisible(card.Metric);
        group.IsShown = group.Cards.Any(item => item.IsShown);
        board.IsShown = board.Groups.Any(item => item.IsShown);
        HasVisibleServers = Servers.Any(item => item.IsShown);
        return card;
    }

    private void MarkSelected()
    {
        foreach (var card in _cards.Values)
            card.IsSelected = card.Name == SelectedName;
    }

    private void UpdateChart()
    {
        if (SelectedName is null || !_cards.TryGetValue(SelectedName, out var card))
            return;

        var history = _source.GetHistory(SelectedName, SelectedPeriod);
        var records = history.Records;
        ChartTitle = $"{card.ServerTitle} — {card.Title}";
        ChartValueText = card.CurrentText;
        ChartUnit = card.Unit;
        ChartHasUnit = card.HasUnit;
        ChartCritical = card.Critical;
        ChartStale = card.Stale;
        ChartStatusText = card.StatusText;
        ChartShowStatus = card.ShowStatus;
        ChartLimitText = card.LimitText;
        ChartHasLimit = card.HasLimit;
        ChartRangeText = $"{history.DateFrom:dd.MM HH:mm} — {history.DateTo:dd.MM HH:mm}";

        _valueLine.Values = records.Select(record => new DateTimePoint(record.Time, record.Current)).ToArray();
        _valueLine.LineSmoothness = card.Metric is "messages_hour" or "send_count" ? 0 : 0.25;
        _criticalPoints.Values = records
            .Where(record => record.Critical)
            .Select(record => new DateTimePoint(record.Time, record.Current))
            .ToArray();

        var limit = records.Count > 0 ? records[^1].Limit : 0;
        var showLimit = ShouldShowLimit(records, limit);
        ChartShowsLimitLine = showLimit;
        if (showLimit)
        {
            _limitLine.IsVisible = true;
            _limitLine.Values =
            [
                new DateTimePoint(records[0].Time, limit),
                new DateTimePoint(records[^1].Time, limit)
            ];
        }
        else
        {
            _limitLine.IsVisible = false;
            _limitLine.Values = Array.Empty<DateTimePoint>();
        }

        FitAxes(history, records, showLimit ? limit : null);
    }

    private void FitAxes(MetricHistory history, IReadOnlyList<MetricRecord> records, double? limit)
    {
        if (_axisPeriod != SelectedPeriod)
        {
            _axisPeriod = SelectedPeriod;
            ChartXAxes = CreateXAxis(SelectedPeriod, history.DateFrom, history.DateTo);
        }
        else if (ChartXAxes.Length > 0)
        {
            ChartXAxes[0].MinLimit = history.DateFrom.Ticks;
            ChartXAxes[0].MaxLimit = history.DateTo.Ticks;
        }

        if (records.Count == 0)
        {
            _yAxis.MinLimit = 0;
            _yAxis.MaxLimit = 1;
            return;
        }

        var min = records.Min(record => record.Current);
        var max = records.Max(record => record.Current);
        if (limit is double threshold)
        {
            min = Math.Min(min, threshold);
            max = Math.Max(max, threshold);
        }

        var floorAtZero = min >= 0 && min <= Math.Max(max, 0) * 0.25;
        if (floorAtZero)
            min = 0;

        if (max <= min)
            max = min + 1;

        var pad = (max - min) * 0.1;
        if (!floorAtZero)
            min -= pad;
        max += pad;

        _yAxis.MinLimit = min;
        _yAxis.MaxLimit = max;
        var format = _cards[SelectedName!].Format;
        _yAxis.Labeler = value => MetricText.Format(format, value);
    }

    private static bool ShouldShowLimit(IReadOnlyList<MetricRecord> records, double limit)
    {
        if (records.Count == 0 || limit <= 0)
            return false;

        var max = records.Max(record => record.Current);
        return limit <= Math.Max(max, 1) * 3;
    }

    private static Axis[] CreateXAxis(string period, DateTime from, DateTime to)
    {
        var (unit, format) = period switch
        {
            "15m" => (TimeSpan.FromMinutes(5), "HH:mm"),
            "30m" => (TimeSpan.FromMinutes(10), "HH:mm"),
            "1h" => (TimeSpan.FromMinutes(10), "HH:mm"),
            "6h" => (TimeSpan.FromHours(1), "HH:mm"),
            "12h" => (TimeSpan.FromHours(2), "HH:mm"),
            _ => (TimeSpan.FromHours(3), "HH:mm")
        };

        return
        [
            new DateTimeAxis(unit, date => date.ToString(format))
            {
                TextSize = 11,
                LabelsPaint = new SolidColorPaint(ChartPalette.Label),
                SeparatorsPaint = new SolidColorPaint(ChartPalette.Grid) { StrokeThickness = 1 },
                TicksPaint = null,
                AnimationsSpeed = TimeSpan.Zero,
                MinLimit = from.Ticks,
                MaxLimit = to.Ticks,
                LabelsRotation = period is "12h" or "24h" ? 15 : 0
            }
        ];
    }

    private string FormatValueTooltip(LiveChartsCore.Kernel.ChartPoint point)
    {
        if (SelectedName is null || !_cards.TryGetValue(SelectedName, out var card))
            return point.Coordinate.PrimaryValue.ToString("0.##");

        var value = MetricText.Format(card.Format, point.Coordinate.PrimaryValue);
        var unit = card.HasUnit ? " " + card.Unit : string.Empty;
        var time = point.Context.DataSource is DateTimePoint sample
            ? sample.DateTime.ToString("dd.MM HH:mm:ss")
            : string.Empty;

        return string.IsNullOrEmpty(time) ? $"{value}{unit}" : $"{time}   {value}{unit}";
    }
}
