internal static class TopSession
{
    public static int Show(TopCapture capture, TextWriter output, TextWriter error, bool interactive) =>
        Show(capture, output, error, interactive, static (_, _) => 0);

    public static int Show(
        TopCapture capture,
        TextWriter output,
        TextWriter error,
        bool interactive,
        Func<IReadOnlyList<HistoryPoint>, int, int> browse)
    {
        foreach (var line in capture.Errors)
            error.WriteLine(line);

        if (capture.ExitCode == 0 && capture.Output.Length > 0)
            error.WriteLine($"Сохранено: {HistoryArchive.Save(capture.Output)}");

        var points = HistoryArchive.Load();
        if (interactive && points.Count > 0)
            return browse(points, points.Count - 1);

        output.Write(capture.Output);
        return capture.ExitCode;
    }
}
