using MonitoringWidget.Models;

namespace MonitoringWidget.Services;

public sealed class FakeMetricsSource : IMetricsSource
{
    private readonly object _gate = new();
    private readonly Dictionary<string, List<MetricRecord>> _history = new(StringComparer.Ordinal);
    private readonly DateTime _anchor = DateTime.Now;
    private DateTime _lastEmitted;
    private bool _seeded;

    public MetricsSnapshot GetSnapshot()
    {
        lock (_gate)
        {
            var now = DateTime.Now;
            CatchUp(now);

            var metrics = new List<MetricReading>(ServerCatalog.All.Count * MetricCatalog.All.Count);
            foreach (var server in ServerCatalog.All)
            {
                foreach (var profile in MetricCatalog.All)
                {
                    var key = MetricKey.Compose(server.Id, profile.Name);
                    var list = _history[key];
                    if (list.Count == 0)
                    {
                        metrics.Add(Empty(server, profile));
                        continue;
                    }

                    var last = list[^1];
                    metrics.Add(new MetricReading
                    {
                        Name = key,
                        Server = server.Id,
                        ServerTitle = server.Title,
                        Metric = profile.Name,
                        Time = last.Time,
                        Value = new MetricValue
                        {
                            Current = last.Current,
                            Limit = last.Limit,
                            Max = last.Max
                        },
                        Unit = profile.Unit,
                        MetricParam = profile.MetricParam,
                        Critical = last.Critical,
                        Stale = IsStale(server, profile.Name, now),
                        Series = last.Series
                    });
                }
            }

            return new MetricsSnapshot
            {
                GeneratedAt = now,
                Metrics = metrics
            };
        }
    }

    public MetricHistory GetHistory(string name, string period)
    {
        lock (_gate)
        {
            var now = DateTime.Now;
            CatchUp(now);
            var from = now - MetricCatalog.ParsePeriod(period);
            var profile = MetricCatalog.Find(MetricKey.MetricOf(name));
            IReadOnlyList<MetricRecord> records = Array.Empty<MetricRecord>();

            if (_history.TryGetValue(name, out var list))
            {
                var start = LowerBound(list, from);
                if (start < list.Count)
                {
                    var slice = new MetricRecord[list.Count - start];
                    list.CopyTo(start, slice, 0, slice.Length);
                    records = slice;
                }
            }

            return new MetricHistory
            {
                Metric = name,
                Unit = profile?.Unit ?? string.Empty,
                DateFrom = from,
                DateTo = now,
                Records = records
            };
        }
    }

    private void CatchUp(DateTime now)
    {
        if (!_seeded)
        {
            Seed(now);
            return;
        }

        var guard = 0;
        while (now - _lastEmitted >= TimeSpan.FromSeconds(3) && guard < 20)
        {
            _lastEmitted = _lastEmitted.AddSeconds(3);
            Append(_lastEmitted, skipStale: true);
            guard++;
        }

        if (now - _lastEmitted >= TimeSpan.FromSeconds(3))
        {
            _lastEmitted = now;
            Append(now, skipStale: true);
        }
    }

    private void Seed(DateTime now)
    {
        foreach (var server in ServerCatalog.All)
        {
            foreach (var profile in MetricCatalog.All)
                _history[MetricKey.Compose(server.Id, profile.Name)] = new List<MetricRecord>(1500);
        }

        var start = now.AddHours(-24);
        var cursor = new DateTime(start.Year, start.Month, start.Day, start.Hour, start.Minute, 0, start.Kind);
        while (cursor <= now)
        {
            Append(cursor, skipStale: false);
            cursor = cursor.AddMinutes(1);
        }

        _lastEmitted = now;
        _seeded = true;
        HoldBackStaleTail(now);
    }

    private void HoldBackStaleTail(DateTime now)
    {
        foreach (var server in ServerCatalog.All)
        {
            if (!server.SshStale)
                continue;

            var key = MetricKey.Compose(server.Id, "ping_ssh");
            if (!_history.TryGetValue(key, out var ssh))
                continue;

            var cutoff = now.AddMinutes(-3);
            var keep = ssh.FindLastIndex(record => record.Time <= cutoff);
            if (keep >= 0 && keep < ssh.Count - 1)
                ssh.RemoveRange(keep + 1, ssh.Count - keep - 1);
        }
    }

    private void Append(DateTime time, bool skipStale)
    {
        foreach (var server in ServerCatalog.All)
        {
            foreach (var profile in MetricCatalog.All)
            {
                if (skipStale && IsStale(server, profile.Name, time))
                    continue;

                var list = _history[MetricKey.Compose(server.Id, profile.Name)];
                list.Add(MakeRecord(server, profile, time));
                Trim(list, time);
            }
        }
    }

    private MetricRecord MakeRecord(ServerProfile server, MetricProfile profile, DateTime time)
    {
        var current = Sample(server, profile.Name, time);
        var max = profile.TrackMax ? current : profile.Max;
        return new MetricRecord
        {
            Time = time,
            Current = current,
            Limit = profile.Limit,
            Max = max,
            Critical = IsCritical(profile, current)
        };
    }

    private double Sample(ServerProfile server, string name, DateTime time)
    {
        var shifted = time.AddMinutes(server.PhaseMinutes);
        return name switch
        {
            "cpu_load" => Round(Clamp(
                server.Scale * (0.95 + 0.4 * Wave(shifted, 0.01, 0.4))
                + (server.CpuSpike && In(time, TimeSpan.FromHours(3), TimeSpan.FromMinutes(6)) ? 4.5 : 0),
                0.05,
                8), 2),
            "ram_usage" => Round(Clamp(
                server.Scale * (6900 + 850 * Wave(shifted, 0.00035, 1.1) + 180 * Wave(shifted, 0.004, 0.4)),
                512,
                16384), 0),
            "apache_processes" => Round(Clamp(server.Scale * (34 + 9 * Wave(shifted, 0.012, 2.1)), 1, 120), 0),
            "db_running_queries" => Round(Clamp(
                server.Scale * (3 + 1.6 * Wave(shifted, 0.02, 0.8))
                + (server.QueriesHot && In(time, TimeSpan.FromMinutes(8), TimeSpan.FromMinutes(40)) ? 41 : 0),
                0,
                50), 0),
            "db_connections" => Round(Clamp(server.Scale * (38 + 12 * Wave(shifted, 0.007, 0.6)), 1, 200), 0),
            "queue_turn" => Round(Clamp(
                server.Scale * (150 + 55 * Wave(shifted, 0.008, 0.3))
                + (server.QueueHot && In(time, TimeSpan.FromMinutes(12), TimeSpan.FromMinutes(45)) ? 780 : 0)
                + (server.Id == "php73" && In(time, TimeSpan.FromHours(5), TimeSpan.FromMinutes(10)) ? 820 : 0),
                0,
                1000), 0),
            "queue_turn_before" => Round(Clamp(server.Scale * (36 + 16 * Wave(shifted, 0.011, 1.3)), 0, 500), 0),
            "messages_hour" => MessagesHour(server, time),
            "send_count" => SendCount(server, time),
            "delivery_rate" => Delivery(server, time),
            "ping_admin" => server.AdminDown
                ? 1000
                : server.Id == "php73" && In(time, TimeSpan.FromMinutes(35), TimeSpan.FromMinutes(4))
                    ? 1000
                    : Round(Clamp(16 + server.LatencyBias + 6 * Wave(shifted, 0.03, 0.2), 5, 90), 0),
            "ping_ssh" => Round(Clamp(22 + server.LatencyBias + 7 * Wave(shifted, 0.025, 1.1), 6, 90), 0),
            "ping_db" => server.Id == "php73" && In(time, TimeSpan.FromHours(2), TimeSpan.FromMinutes(5))
                ? 420
                : Round(Clamp(7 + server.LatencyBias * 0.35 + 2.5 * Wave(shifted, 0.04, 0.5), 2, 40), 0),
            _ => 0
        };
    }

    private double MessagesHour(ServerProfile server, DateTime time)
    {
        var shifted = time.AddMinutes(server.PhaseMinutes);
        var rate = 230 + 70 * Math.Sin((shifted.Hour + shifted.Minute / 60.0) * 0.55);
        if (time.Hour is >= 9 and <= 18)
            rate += 140;

        rate *= server.Scale;
        var progress = time.Minute + time.Second / 60.0;
        return Math.Round(Math.Max(20, rate) * progress);
    }

    private double SendCount(ServerProfile server, DateTime time)
    {
        var hourStart = new DateTime(time.Year, time.Month, time.Day, time.Hour, 0, 0, time.Kind);
        return MessagesHour(server, hourStart.AddSeconds(-1));
    }

    private double Delivery(ServerProfile server, DateTime time)
    {
        var shifted = time.AddMinutes(server.PhaseMinutes);
        var value = 98.6 + 0.3 * Wave(shifted, 0.002, 0.2);
        if (server.DeliveryDip
            && (In(time, TimeSpan.FromHours(8), TimeSpan.FromHours(1))
                || In(time, TimeSpan.FromMinutes(25), TimeSpan.FromMinutes(8))))
        {
            value = 91.4;
        }

        return Math.Round(Clamp(value, 0, 100), 1);
    }

    private bool In(DateTime time, TimeSpan ago, TimeSpan length)
    {
        var start = _anchor - ago;
        return time >= start && time < start + length;
    }

    private bool IsStale(ServerProfile server, string name, DateTime time)
    {
        if (!server.SshStale || name != "ping_ssh")
            return false;

        var elapsed = (time - _anchor).TotalSeconds;
        if (elapsed < 0)
            return false;

        return elapsed % 180 < 25;
    }

    private static bool IsCritical(MetricProfile profile, double current)
    {
        if (profile.Limit <= 0)
            return false;

        return profile.LowerIsCritical ? current < profile.Limit : current > profile.Limit;
    }

    private static void Trim(List<MetricRecord> list, DateTime now)
    {
        var cutoff = now.AddHours(-24);
        var remove = 0;
        while (remove < list.Count && list[remove].Time < cutoff)
            remove++;

        if (remove > 0)
            list.RemoveRange(0, remove);
    }

    private static int LowerBound(List<MetricRecord> list, DateTime from)
    {
        var lo = 0;
        var hi = list.Count;
        while (lo < hi)
        {
            var mid = (lo + hi) / 2;
            if (list[mid].Time < from)
                lo = mid + 1;
            else
                hi = mid;
        }

        return lo;
    }

    private static MetricReading Empty(ServerProfile server, MetricProfile profile) => new()
    {
        Name = MetricKey.Compose(server.Id, profile.Name),
        Server = server.Id,
        ServerTitle = server.Title,
        Metric = profile.Name,
        Time = null,
        Value = null,
        Unit = profile.Unit,
        MetricParam = profile.MetricParam,
        Critical = false,
        Stale = true
    };

    private static double Wave(DateTime time, double speed, double phase) =>
        Math.Sin(time.TimeOfDay.TotalSeconds * speed + phase);

    private static double Clamp(double value, double min, double max) => Math.Clamp(value, min, max);

    private static double Round(double value, int digits) => Math.Round(value, digits, MidpointRounding.AwayFromZero);
}
