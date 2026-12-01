namespace MonitoringWidget.Models;

public sealed class MetricSeriesItem
{
    public required string Key { get; init; }

    public required string Label { get; init; }

    public double Current { get; init; }

    public double Limit { get; init; }

    public double Max { get; init; }

    public bool Critical { get; init; }
}

public sealed class MetricValue
{
    public double Current { get; init; }

    public double Limit { get; init; }

    public double Max { get; init; }
}

public sealed class MetricReading
{
    public required string Name { get; init; }

    public string Server { get; init; } = string.Empty;

    public string ServerTitle { get; init; } = string.Empty;

    public string Metric { get; init; } = string.Empty;

    public DateTime? Time { get; init; }

    public MetricValue? Value { get; init; }

    public required string Unit { get; init; }

    public required string MetricParam { get; init; }

    public bool Critical { get; init; }

    public bool Stale { get; init; }

    public IReadOnlyList<MetricSeriesItem>? Series { get; init; }
}

public sealed class MetricsSnapshot
{
    public DateTime GeneratedAt { get; init; }

    public required IReadOnlyList<MetricReading> Metrics { get; init; }
}

public sealed class MetricRecord
{
    public DateTime Time { get; init; }

    public double Current { get; init; }

    public double Limit { get; init; }

    public double Max { get; init; }

    public bool Critical { get; init; }

    public IReadOnlyList<MetricSeriesItem>? Series { get; init; }
}

public sealed class MetricHistory
{
    public required string Metric { get; init; }

    public required string Unit { get; init; }

    public DateTime DateFrom { get; init; }

    public DateTime DateTo { get; init; }

    public required IReadOnlyList<MetricRecord> Records { get; init; }
}
