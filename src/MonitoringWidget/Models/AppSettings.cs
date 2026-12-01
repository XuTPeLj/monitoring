namespace MonitoringWidget.Models;

public sealed class AppSettings
{
    public string ApiBaseUrl { get; set; } = "http://php73.sms.com/api/v2";

    public string ApiToken { get; set; } = string.Empty;

    public int RefreshSeconds { get; set; } = 3;

    public int TimeoutSeconds { get; set; } = 10;

    public Dictionary<string, bool> VisibleMetrics { get; set; } = new(StringComparer.Ordinal);
}
