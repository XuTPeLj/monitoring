using CommunityToolkit.Mvvm.ComponentModel;
using LiveChartsCore;
using LiveChartsCore.Defaults;
using LiveChartsCore.Measure;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using MonitoringWidget.Models;
using MonitoringWidget.Services;
using SkiaSharp;

namespace MonitoringWidget.ViewModels;

public sealed partial class MetricCardViewModel : ObservableObject
{
    private readonly LineSeries<DateTimePoint> _spark;
    private string _sparkKind = string.Empty;

    public MetricCardViewModel(MetricProfile profile, string serverId, string serverTitle)
    {
        ServerId = serverId;
        ServerTitle = serverTitle;
        Metric = profile.Name;
        Name = MetricKey.Compose(serverId, profile.Name);
        Title = profile.Title;
        Group = profile.Group;
        PingLabel = profile.Name switch
        {
            "ping_admin" => "Админка",
            "ping_ssh" => "SSH",
            "ping_db" => "БД",
            _ => profile.Title
        };
        Tip = $"{serverTitle} — {profile.Title}";
        Unit = profile.HasUnit ? profile.Unit : string.Empty;
        Format = profile.Format;
        IsPing = profile.IsPing;
        LowerIsCritical = profile.LowerIsCritical;
        HasUnit = profile.HasUnit;

        _spark = new LineSeries<DateTimePoint>
        {
            Values = Array.Empty<DateTimePoint>(),
            GeometrySize = 0,
            GeometryFill = null,
            GeometryStroke = null,
            Fill = null,
            LineSmoothness = 0.35,
            IsHoverable = false,
            AnimationsSpeed = TimeSpan.Zero,
            Stroke = new SolidColorPaint(ChartPalette.Accent) { StrokeThickness = 1.7f }
        };

        SparkSeries = [_spark];
        SparkXAxes =
        [
            new Axis
            {
                IsVisible = false,
                ShowSeparatorLines = false,
                LabelsPaint = null,
                SeparatorsPaint = null,
                TicksPaint = null
            }
        ];
        SparkYAxes =
        [
            new Axis
            {
                IsVisible = false,
                ShowSeparatorLines = false,
                LabelsPaint = null,
                SeparatorsPaint = null,
                TicksPaint = null
            }
        ];
        SparkMargin = new Margin(1);
    }

    public string Name { get; }

    public string ServerId { get; }

    public string ServerTitle { get; }

    public string Metric { get; }

    public string Title { get; }

    public string PingLabel { get; }

    public string Group { get; }

    public string Unit { get; }

    public string Format { get; }

    public bool IsPing { get; }

    public bool LowerIsCritical { get; }

    public bool HasUnit { get; }

    public ISeries[] SparkSeries { get; }

    public Axis[] SparkXAxes { get; }

    public Axis[] SparkYAxes { get; }

    public Margin SparkMargin { get; }

    [ObservableProperty]
    private string _currentText = "—";

    [ObservableProperty]
    private string _limitText = string.Empty;

    [ObservableProperty]
    private bool _hasLimit;

    [ObservableProperty]
    private bool _critical;

    [ObservableProperty]
    private bool _stale;

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private bool _isShown = true;

    [ObservableProperty]
    private string _statusText = string.Empty;

    [ObservableProperty]
    private bool _showStatus;

    [ObservableProperty]
    private string _statusKind = "ok";

    [ObservableProperty]
    private bool _showUnit;

    [ObservableProperty]
    private string _tip = string.Empty;

    public void Apply(MetricReading reading, IReadOnlyList<MetricRecord> spark)
    {
        Critical = reading.Critical;
        Stale = reading.Stale;

        if (reading.Value is null)
        {
            CurrentText = "—";
            HasLimit = false;
            LimitText = string.Empty;
        }
        else
        {
            var formatted = MetricText.Format(Format, reading.Value.Current);
            var timedOut = IsPing && reading.Critical && reading.Value.Current >= 999;
            CurrentText = timedOut ? "—" : formatted;
            HasLimit = reading.Value.Limit > 0;
            LimitText = HasLimit
                ? $"порог {MetricText.Format(Format, reading.Value.Limit)}{(HasUnit ? " " + Unit : string.Empty)}"
                : string.Empty;
        }

        ShowUnit = HasUnit && CurrentText != "—";

        if (Stale)
        {
            StatusText = "нет свежих данных";
            ShowStatus = true;
            StatusKind = "stale";
        }
        else if (Critical)
        {
            StatusText = IsPing && CurrentText == "—"
                ? "нет связи"
                : LowerIsCritical ? "ниже порога" : "выше порога";
            ShowStatus = true;
            StatusKind = "critical";
        }
        else
        {
            StatusText = string.Empty;
            ShowStatus = false;
            StatusKind = "ok";
        }

        Tip = ShowStatus ? $"{ServerTitle} — {Title}: {StatusText}" : $"{ServerTitle} — {Title}";
        _spark.Values = spark.Select(point => new DateTimePoint(point.Time, point.Current)).ToArray();
        UpdateSparkColor();
    }

    private void UpdateSparkColor()
    {
        if (_sparkKind == StatusKind)
            return;

        _sparkKind = StatusKind;
        var color = StatusKind switch
        {
            "critical" => ChartPalette.Critical,
            "stale" => ChartPalette.Stale,
            _ => ChartPalette.Accent
        };

        _spark.Stroke = new SolidColorPaint(color) { StrokeThickness = 1.7f };
        _spark.Fill = new LinearGradientPaint(
            color.WithAlpha(72),
            SKColors.Transparent,
            new SKPoint(0, 0),
            new SKPoint(0, 1));
    }
}
