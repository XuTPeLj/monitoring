using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Threading;
using LiveChartsCore;
using LiveChartsCore.Defaults;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using SkiaSharp;

namespace ChartBoilerplate;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<DateTimePoint> _points = new();
    private readonly DispatcherTimer _timer;
    private readonly Random _random = new();
    private double _value = 50;

    public MainWindow()
    {
        InitializeComponent();

        Series =
        [
            new LineSeries<DateTimePoint>
            {
                Name = "Значение",
                Values = _points,
                GeometrySize = 7,
                GeometryStroke = null,
                LineSmoothness = 0.2,
                Fill = null,
                Stroke = new SolidColorPaint(SKColor.Parse("#3EC6FF")) { StrokeThickness = 2.2f },
                GeometryFill = new SolidColorPaint(SKColor.Parse("#3EC6FF"))
            }
        ];

        DataContext = this;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => AddSample();
        AddSample();
        _timer.Start();
    }

    public ISeries[] Series { get; }

    public Axis[] XAxes { get; } =
    [
        new DateTimeAxis(TimeSpan.FromSeconds(10), date => date.ToString("HH:mm:ss"))
        {
            TextSize = 12,
            LabelsRotation = 15,
            AnimationsSpeed = TimeSpan.Zero,
            LabelsPaint = new SolidColorPaint(SKColor.Parse("#8EA0B3")),
            SeparatorsPaint = new SolidColorPaint(SKColor.Parse("#243140")) { StrokeThickness = 1 }
        }
    ];

    public Axis[] YAxes { get; } =
    [
        new Axis
        {
            TextSize = 12,
            AnimationsSpeed = TimeSpan.Zero,
            Labeler = value => value.ToString("0"),
            LabelsPaint = new SolidColorPaint(SKColor.Parse("#8EA0B3")),
            SeparatorsPaint = new SolidColorPaint(SKColor.Parse("#243140")) { StrokeThickness = 1 }
        }
    ];

    protected override void OnClosed(EventArgs e)
    {
        _timer.Stop();
        base.OnClosed(e);
    }

    private void AddSample()
    {
        _value = SampleSeries.Next(_value, _random.NextDouble() * 10 - 5);
        SampleSeries.Append(_points, new DateTimePoint(DateTime.Now, _value));
        CurrentValueText.Text = _value.ToString("0.0");
    }
}
