namespace MonitoringWidget.Services;

public sealed class MetricProfile
{
    public required string Name { get; init; }

    public required string Title { get; init; }

    public required string Group { get; init; }

    public required string Unit { get; init; }

    public required string MetricParam { get; init; }

    public required string Format { get; init; }

    public double Limit { get; init; }

    public double Max { get; init; }

    public bool LowerIsCritical { get; init; }

    public bool IsPing { get; init; }

    public bool TrackMax { get; init; }

    public bool HasUnit => !string.IsNullOrWhiteSpace(Unit) && Unit != "—";
}

public static class MetricCatalog
{
    public const string Availability = "Доступность";
    public const string Load = "Нагрузка";
    public const string Database = "База";
    public const string Queues = "Очереди";
    public const string Sms = "SMS";

    public static IReadOnlyList<string> GroupOrder { get; } =
    [
        Availability,
        Load,
        Database,
        Queues,
        Sms
    ];

    public static IReadOnlyList<MetricProfile> All { get; } =
    [
        Profile("ping_admin", "Админка", Availability, "мс", "http_ms", "0", 200, 1000, isPing: true),
        Profile("ping_ssh", "SSH", Availability, "мс", "tcp_22_ms", "0", 200, 1000, isPing: true),
        Profile("ping_db", "База данных", Availability, "мс", "tcp_db_ms", "0", 200, 1000, isPing: true),
        Profile("cpu_load", "CPU", Load, "", "load_1m", "0.00", 4, 8),
        Profile("ram_usage", "Память", Load, "MB", "used_mb", "N0", 12000, 16384),
        Profile("apache_processes", "Apache", Load, "шт", "apache_count", "0", 80, 120),
        Profile("db_running_queries", "Запросы БД", Database, "шт", "threads_running", "0", 40, 50),
        Profile("db_connections", "Подключения БД", Database, "шт", "threads_connected", "0", 150, 200),
        Profile("queue_turn", "Очередь отправки", Queues, "шт", "sms_turn", "N0", 800, 1000),
        Profile("queue_turn_before", "Очередь подготовки", Queues, "шт", "sms_turn_before", "N0", 400, 500),
        Profile("messages_hour", "SMS за час", Sms, "шт", "sent_current_hour", "N0", 0, 0, trackMax: true),
        Profile("send_count", "Отправлено за час", Sms, "шт", "sent_prev_hour", "N0", 0, 0, trackMax: true),
        Profile("delivery_rate", "Доставляемость", Sms, "%", "delivery_percent", "0.0", 95, 100, lowerIsCritical: true)
    ];

    private static readonly Dictionary<string, MetricProfile> ByName =
        All.ToDictionary(profile => profile.Name, StringComparer.Ordinal);

    public static MetricProfile? Find(string name) =>
        ByName.TryGetValue(name, out var profile) ? profile : null;

    public static TimeSpan ParsePeriod(string? period) => period switch
    {
        "15m" => TimeSpan.FromMinutes(15),
        "30m" => TimeSpan.FromMinutes(30),
        "1h" => TimeSpan.FromHours(1),
        "6h" => TimeSpan.FromHours(6),
        "12h" => TimeSpan.FromHours(12),
        "24h" => TimeSpan.FromHours(24),
        _ => TimeSpan.FromHours(1)
    };

    private static MetricProfile Profile(
        string name,
        string title,
        string group,
        string unit,
        string metricParam,
        string format,
        double limit,
        double max,
        bool lowerIsCritical = false,
        bool isPing = false,
        bool trackMax = false) =>
        new()
        {
            Name = name,
            Title = title,
            Group = group,
            Unit = unit,
            MetricParam = metricParam,
            Format = format,
            Limit = limit,
            Max = max,
            LowerIsCritical = lowerIsCritical,
            IsPing = isPing,
            TrackMax = trackMax
        };
}
