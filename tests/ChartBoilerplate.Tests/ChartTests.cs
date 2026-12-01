using System.Windows;
using System.Windows.Threading;
using LiveChartsCore.Defaults;
using LiveChartsCore.SkiaSharpView;

namespace ChartBoilerplate.Tests;

public class ChartTests
{
    [Fact]
    public void Next_stays_inside_zero_and_one_hundred_and_rounds_to_one_decimal()
    {
        Assert.Equal(0, SampleSeries.Next(0, -4));
        Assert.Equal(100, SampleSeries.Next(100, 6));
        Assert.Equal(50.1, SampleSeries.Next(50, 0.06));
        Assert.Equal(50, SampleSeries.Next(50, 0.04));
    }

    [Fact]
    public void Append_keeps_the_last_minute_of_points()
    {
        var points = new List<int>();
        for (var value = 1; value <= SampleSeries.KeepSeconds + 5; value++)
            SampleSeries.Append(points, value);

        Assert.Equal(SampleSeries.KeepSeconds, points.Count);
        Assert.Equal(6, points[0]);
        Assert.Equal(SampleSeries.KeepSeconds + 5, points[^1]);
    }

    [Fact]
    public void Window_places_the_first_sample_on_the_chart()
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                var application = new Application();
                var window = new MainWindow();
                try
                {
                    var series = Assert.IsType<LineSeries<DateTimePoint>>(Assert.Single(window.Series));
                    var points = Assert.IsAssignableFrom<ICollection<DateTimePoint>>(series.Values);
                    Assert.Single(points);
                    Assert.InRange(points.Single().Value!.Value, 0, 100);
                    Assert.Equal("Значение", series.Name);
                }
                finally
                {
                    window.Close();
                    application.Shutdown();
                    Dispatcher.CurrentDispatcher.InvokeShutdown();
                }
            }
            catch (Exception ex)
            {
                error = ex;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)));
        Assert.Null(error?.ToString());
    }
}
