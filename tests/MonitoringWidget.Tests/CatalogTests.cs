using System.Globalization;
using MonitoringWidget.Services;

namespace MonitoringWidget.Tests;

public class CatalogTests
{
    [Fact]
    public void Catalog_lists_every_metric_in_group_order()
    {
        Assert.Equal(
            ["Доступность", "Нагрузка", "База", "Очереди", "SMS"],
            MetricCatalog.GroupOrder);

        Assert.Equal(13, MetricCatalog.All.Count);
        Assert.All(MetricCatalog.GroupOrder, group =>
            Assert.Contains(MetricCatalog.All, metric => metric.Group == group));
    }

    [Fact]
    public void Find_returns_profile_or_null()
    {
        var delivery = MetricCatalog.Find("delivery_rate");
        Assert.NotNull(delivery);
        Assert.True(delivery.LowerIsCritical);
        Assert.Equal(95, delivery.Limit);

        var ping = MetricCatalog.Find("ping_ssh");
        Assert.NotNull(ping);
        Assert.True(ping.IsPing);

        var sent = MetricCatalog.Find("messages_hour");
        Assert.NotNull(sent);
        Assert.True(sent.TrackMax);
        Assert.Equal(0, sent.Limit);

        Assert.Null(MetricCatalog.Find("unknown"));
    }

    [Theory]
    [InlineData("15m", 15)]
    [InlineData("30m", 30)]
    [InlineData("1h", 60)]
    [InlineData("6h", 360)]
    [InlineData("12h", 720)]
    [InlineData("24h", 1440)]
    [InlineData("nope", 60)]
    [InlineData(null, 60)]
    public void ParsePeriod_maps_known_keys_and_defaults_to_one_hour(string? period, int minutes)
    {
        Assert.Equal(TimeSpan.FromMinutes(minutes), MetricCatalog.ParsePeriod(period));
    }

    [Fact]
    public void MetricKey_splits_server_and_metric()
    {
        Assert.Equal("php73:cpu_load", MetricKey.Compose("php73", "cpu_load"));
        Assert.Equal("cpu_load", MetricKey.MetricOf("php73:cpu_load"));
        Assert.Equal("cpu_load", MetricKey.MetricOf("cpu_load"));
    }

    [Fact]
    public void Servers_are_the_three_php_hosts()
    {
        Assert.Equal(["php73", "php74", "php75"], ServerCatalog.All.Select(server => server.Id));
        Assert.True(ServerCatalog.All.Single(server => server.Id == "php75").AdminDown);
        Assert.True(ServerCatalog.All.Single(server => server.Id == "php73").SshStale);
    }

    [Fact]
    public void MetricText_uses_the_current_culture()
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try
        {
            Assert.Equal("1.50", MetricText.Format("0.00", 1.5));
            Assert.Equal("12,000", MetricText.Format("N0", 12000));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}
