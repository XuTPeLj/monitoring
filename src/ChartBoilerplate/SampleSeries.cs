namespace ChartBoilerplate;

public static class SampleSeries
{
    public const int KeepSeconds = 60;

    public static double Next(double current, double delta) =>
        Math.Round(Math.Clamp(current + delta, 0, 100), 1);

    public static void Append<T>(IList<T> points, T point)
    {
        points.Add(point);
        while (points.Count > KeepSeconds)
            points.RemoveAt(0);
    }
}
