using MonitoringWidget.Models;

namespace MonitoringWidget.Services;

public interface IMetricsSource
{
    MetricsSnapshot GetSnapshot();

    MetricHistory GetHistory(string name, string period);
}
