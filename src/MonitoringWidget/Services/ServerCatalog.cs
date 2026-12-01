namespace MonitoringWidget.Services;

public sealed class ServerProfile
{
    public required string Id { get; init; }

    public required string Title { get; init; }

    public double Scale { get; init; } = 1;

    public double PhaseMinutes { get; init; }

    public double LatencyBias { get; init; }

    public bool SshStale { get; init; }

    public bool AdminDown { get; init; }

    public bool QueriesHot { get; init; }

    public bool QueueHot { get; init; }

    public bool CpuSpike { get; init; }

    public bool DeliveryDip { get; init; }
}

public static class ServerCatalog
{
    public static IReadOnlyList<ServerProfile> All { get; } =
    [
        new()
        {
            Id = "php73",
            Title = "php73",
            Scale = 1,
            PhaseMinutes = 0,
            LatencyBias = 0,
            SshStale = true,
            QueriesHot = true,
            CpuSpike = true,
            DeliveryDip = true
        },
        new()
        {
            Id = "php74",
            Title = "php74",
            Scale = 0.82,
            PhaseMinutes = 19,
            LatencyBias = -3,
            QueueHot = true
        },
        new()
        {
            Id = "php75",
            Title = "php75",
            Scale = 1.12,
            PhaseMinutes = 37,
            LatencyBias = 6,
            AdminDown = true
        }
    ];
}

public static class MetricKey
{
    public static string Compose(string serverId, string metric) => $"{serverId}:{metric}";

    public static string MetricOf(string key)
    {
        var split = key.IndexOf(':');
        return split < 0 ? key : key[(split + 1)..];
    }
}
