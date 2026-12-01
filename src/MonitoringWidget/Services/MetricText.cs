using System.Globalization;

namespace MonitoringWidget.Services;

public static class MetricText
{
    public static string Format(string format, double value) =>
        value.ToString(format, CultureInfo.CurrentCulture);
}
