using System.Windows;
using MonitoringWidget.Converters;
using MonitoringWidget.Models;
using MonitoringWidget.Services;
using MonitoringWidget.ViewModels;

namespace MonitoringWidget.Tests;

public class MetricsSourceTests
{
    private readonly FakeMetricsSource _source = new();
    private readonly MetricsSnapshot _snapshot;

    public MetricsSourceTests()
    {
        _snapshot = _source.GetSnapshot();
    }

    [Fact]
    public void Snapshot_contains_each_server_metric_once()
    {
        var expected = ServerCatalog.All.Count * MetricCatalog.All.Count;
        Assert.Equal(expected, _snapshot.Metrics.Count);
        Assert.Equal(expected, _snapshot.Metrics.Select(metric => metric.Name).Distinct().Count());
    }

    [Fact]
    public void Down_admin_is_critical_and_ssh_gap_is_marked_on_php73()
    {
        var admin = Reading("php75", "ping_admin");
        Assert.Equal(1000, admin.Value!.Current);
        Assert.True(admin.Critical);
        Assert.False(admin.Stale);

        var queries = Reading("php73", "db_running_queries");
        Assert.True(queries.Critical);
        Assert.True(queries.Value!.Current > 40);

        var queue = Reading("php74", "queue_turn");
        Assert.True(queue.Critical);
        Assert.True(queue.Value!.Current > 800);
    }

    [Fact]
    public void History_stays_inside_the_requested_period_and_is_ordered()
    {
        var history = _source.GetHistory(MetricKey.Compose("php73", "cpu_load"), "15m");
        Assert.InRange(history.Records.Count, 14, 17);
        Assert.All(history.Records, record => Assert.InRange(record.Time, history.DateFrom.AddSeconds(-1), history.DateTo.AddSeconds(1)));
        Assert.Equal(history.Records.OrderBy(record => record.Time), history.Records);

        var day = _source.GetHistory(MetricKey.Compose("php73", "cpu_load"), "24h");
        Assert.True(day.Records.Count > history.Records.Count);

        var missing = _source.GetHistory("missing", "1h");
        Assert.Empty(missing.Records);
    }

    [Fact]
    public void Card_shows_timeout_threshold_and_stale_state()
    {
        var ping = Card("ping_admin");
        ping.Apply(Reading(ping, 1000, critical: true), []);
        Assert.Equal("—", ping.CurrentText);
        Assert.Equal("нет связи", ping.StatusText);
        Assert.False(ping.ShowUnit);

        var cpu = Card("cpu_load");
        cpu.Apply(Reading(cpu, 5.5, critical: true), []);
        Assert.Equal("выше порога", cpu.StatusText);
        Assert.Contains("4", cpu.LimitText);

        var delivery = Card("delivery_rate");
        delivery.Apply(Reading(delivery, 91.4, critical: true), []);
        Assert.Equal("ниже порога", delivery.StatusText);

        cpu.Apply(Reading(cpu, 1, critical: true, stale: true), []);
        Assert.Equal("нет свежих данных", cpu.StatusText);
        Assert.Equal("stale", cpu.StatusKind);
    }

    [Fact]
    public void Converter_maps_bool_to_visibility()
    {
        var converter = new BoolToVisibilityConverter();
        var inverted = new BoolToVisibilityConverter { Invert = true };

        Assert.Equal(Visibility.Visible, converter.Convert(true, typeof(Visibility), null, CultureInfoInvariant()));
        Assert.Equal(Visibility.Collapsed, converter.Convert(false, typeof(Visibility), null, CultureInfoInvariant()));
        Assert.Equal(Visibility.Collapsed, converter.Convert(null, typeof(Visibility), null, CultureInfoInvariant()));
        Assert.Equal(Visibility.Collapsed, inverted.Convert(true, typeof(Visibility), null, CultureInfoInvariant()));
        Assert.Equal(true, converter.ConvertBack(Visibility.Visible, typeof(bool), null, CultureInfoInvariant()));
        Assert.Equal(false, inverted.ConvertBack(Visibility.Visible, typeof(bool), null, CultureInfoInvariant()));
    }

    private MetricReading Reading(string server, string metric) =>
        _snapshot.Metrics.Single(item => item.Name == MetricKey.Compose(server, metric));

    private static MetricCardViewModel Card(string metric)
    {
        var profile = MetricCatalog.Find(metric)!;
        return new MetricCardViewModel(profile, "php73", "php73");
    }

    private static MetricReading Reading(MetricCardViewModel card, double current, bool critical, bool stale = false) =>
        new()
        {
            Name = card.Name,
            Unit = card.Unit,
            MetricParam = "test",
            Critical = critical,
            Stale = stale,
            Value = new MetricValue { Current = current, Limit = MetricCatalog.Find(card.Metric)!.Limit, Max = 0 }
        };

    private static System.Globalization.CultureInfo CultureInfoInvariant() => System.Globalization.CultureInfo.InvariantCulture;
}
