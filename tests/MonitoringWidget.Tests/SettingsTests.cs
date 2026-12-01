using System.IO;
using MonitoringWidget.Models;
using MonitoringWidget.Services;
using MonitoringWidget.ViewModels;

namespace MonitoringWidget.Tests;

public class SettingsTests
{
    [Fact]
    public void TryBuild_accepts_a_trimmed_http_address()
    {
        var form = SettingsFormViewModel.From(new AppSettings());
        form.ApiBaseUrl = " https://php73.sms.com/api/v2/ ";
        form.ApiToken = " token ";
        form.RefreshSecondsText = "15";
        form.TimeoutSecondsText = "8";
        form.Groups.Single(group => group.Name == "SMS").SelectNoneCommand.Execute(null);

        Assert.True(form.TryBuild(out var settings));
        Assert.Equal("https://php73.sms.com/api/v2", settings.ApiBaseUrl);
        Assert.Equal("token", settings.ApiToken);
        Assert.Equal(15, settings.RefreshSeconds);
        Assert.Equal(8, settings.TimeoutSeconds);
        Assert.False(settings.VisibleMetrics["delivery_rate"]);
        Assert.True(settings.VisibleMetrics["cpu_load"]);
        Assert.False(form.HasError);
    }

    [Theory]
    [InlineData("php73.sms.com", "3", "10", "Адрес должен начинаться с http:// или https://")]
    [InlineData("ftp://php73.sms.com", "3", "10", "Адрес должен начинаться с http:// или https://")]
    [InlineData("http://php73.sms.com", "0", "10", "Интервал обновления — число от 1 до 300 секунд")]
    [InlineData("http://php73.sms.com", "301", "10", "Интервал обновления — число от 1 до 300 секунд")]
    [InlineData("http://php73.sms.com", "abc", "10", "Интервал обновления — число от 1 до 300 секунд")]
    [InlineData("http://php73.sms.com", "3", "0", "Таймаут — число от 1 до 120 секунд")]
    [InlineData("http://php73.sms.com", "3", "121", "Таймаут — число от 1 до 120 секунд")]
    public void TryBuild_rejects_bad_fields(string url, string refresh, string timeout, string error)
    {
        var form = SettingsFormViewModel.From(new AppSettings());
        form.ApiBaseUrl = url;
        form.RefreshSecondsText = refresh;
        form.TimeoutSecondsText = timeout;

        Assert.False(form.TryBuild(out _));
        Assert.True(form.HasError);
        Assert.Equal(error, form.ErrorText);
    }

    [Fact]
    public void From_checks_every_metric_unless_it_was_hidden()
    {
        var settings = new AppSettings
        {
            VisibleMetrics = new Dictionary<string, bool> { ["cpu_load"] = false }
        };

        var form = SettingsFormViewModel.From(settings);
        var options = form.Groups.SelectMany(group => group.Options).ToArray();

        Assert.Equal(MetricCatalog.All.Count, options.Length);
        Assert.False(options.Single(option => option.Name == "cpu_load").IsChecked);
        Assert.All(options.Where(option => option.Name != "cpu_load"), option => Assert.True(option.IsChecked));
    }

    [Fact]
    public void SelectAll_checks_the_group_again()
    {
        var group = SettingsFormViewModel.From(new AppSettings()).Groups[0];
        group.SelectNoneCommand.Execute(null);
        Assert.All(group.Options, option => Assert.False(option.IsChecked));

        group.SelectAllCommand.Execute(null);
        Assert.All(group.Options, option => Assert.True(option.IsChecked));
    }

    [Fact]
    public void Store_roundtrip_keeps_settings_and_ignores_a_broken_file()
    {
        var directory = Path.Combine(Path.GetTempPath(), "monitoring-widget-tests-" + Guid.NewGuid().ToString("N"));
        var file = Path.Combine(directory, "settings.json");
        var settings = new AppSettings
        {
            ApiBaseUrl = "http://php74.sms.com/api/v2",
            ApiToken = "secret",
            RefreshSeconds = 20,
            TimeoutSeconds = 7,
            VisibleMetrics = new Dictionary<string, bool> { ["ping_ssh"] = false }
        };

        SettingsStore.SaveFile(settings, file);
        var loaded = SettingsStore.LoadFile(file);

        Assert.Equal(settings.ApiBaseUrl, loaded.ApiBaseUrl);
        Assert.Equal(settings.ApiToken, loaded.ApiToken);
        Assert.Equal(20, loaded.RefreshSeconds);
        Assert.Equal(7, loaded.TimeoutSeconds);
        Assert.False(loaded.VisibleMetrics["ping_ssh"]);

        Assert.Equal("http://php73.sms.com/api/v2", SettingsStore.LoadFile(Path.Combine(directory, "missing.json")).ApiBaseUrl);

        File.WriteAllText(file, "{");
        Assert.Equal(3, SettingsStore.LoadFile(file).RefreshSeconds);

        File.WriteAllText(file, """{"apiBaseUrl":null,"apiToken":null,"visibleMetrics":null}""");
        var repaired = SettingsStore.LoadFile(file);
        Assert.Equal(string.Empty, repaired.ApiBaseUrl);
        Assert.Equal(string.Empty, repaired.ApiToken);
        Assert.NotNull(repaired.VisibleMetrics);
    }
}
