internal static class HistoryBrowser
{
    public static int Run(IReadOnlyList<HistoryPoint> points, int startIndex)
    {
        var index = Math.Clamp(startIndex, 0, points.Count - 1);
        var scroll = 0;
        var lines = Load(points[index]);

        while (true)
        {
            var window = VisibleRows();
            scroll = Math.Clamp(scroll, 0, Math.Max(0, lines.Length - window));
            Draw(points, index, lines, scroll, window);

            var key = Console.ReadKey(intercept: true);
            if (key.Key is ConsoleKey.Q or ConsoleKey.Escape)
                return 0;

            if (key.Modifiers.HasFlag(ConsoleModifiers.Control) && key.Key == ConsoleKey.Home)
            {
                (index, scroll, lines) = Move(points, 0);
                continue;
            }

            if (key.Modifiers.HasFlag(ConsoleModifiers.Control) && key.Key == ConsoleKey.End)
            {
                (index, scroll, lines) = Move(points, points.Count - 1);
                continue;
            }

            switch (key.Key)
            {
                case ConsoleKey.LeftArrow:
                    (index, scroll, lines) = Move(points, index - 1);
                    break;
                case ConsoleKey.RightArrow:
                    (index, scroll, lines) = Move(points, index + 1);
                    break;
                case ConsoleKey.UpArrow:
                    scroll--;
                    break;
                case ConsoleKey.DownArrow:
                    scroll++;
                    break;
                case ConsoleKey.PageUp:
                    scroll -= Math.Max(1, window - 1);
                    break;
                case ConsoleKey.PageDown:
                    scroll += Math.Max(1, window - 1);
                    break;
                case ConsoleKey.Home:
                    scroll = 0;
                    break;
                case ConsoleKey.End:
                    scroll = int.MaxValue;
                    break;
                case ConsoleKey.G:
                    if (TryAskIndex(points.Count, out var jumped))
                        (index, scroll, lines) = Move(points, jumped);
                    break;
                case ConsoleKey.T:
                    if (TryAskTime(points, out var matched))
                        (index, scroll, lines) = Move(points, matched);
                    break;
            }
        }
    }

    private static (int Index, int Scroll, string[] Lines) Move(IReadOnlyList<HistoryPoint> points, int index)
    {
        index = Math.Clamp(index, 0, points.Count - 1);
        return (index, 0, Load(points[index]));
    }

    private static void Draw(IReadOnlyList<HistoryPoint> points, int index, string[] lines, int scroll, int window)
    {
        Console.Clear();
        var point = points[index];
        var from = lines.Length == 0 ? 0 : scroll + 1;
        var to = Math.Min(lines.Length, scroll + window);
        Console.WriteLine($"{index + 1}/{points.Count}  {point.TakenAt:yyyy-MM-dd HH:mm:ss.fff}  строки {from}–{to} из {lines.Length}");
        Console.WriteLine("←→ точка   Ctrl+Home/End край   g номер   t время   ↑↓ PgUp/PgDn Home/End   q выход");

        for (var i = 0; i < window; i++)
        {
            var lineIndex = scroll + i;
            Console.WriteLine(lineIndex < lines.Length ? Fit(lines[lineIndex]) : string.Empty);
        }
    }

    private static bool TryAskIndex(int count, out int index)
    {
        index = 0;
        Console.Clear();
        Console.Write($"Номер точки от 1 до {count} (пусто — отмена): ");
        var text = Console.ReadLine();
        if (string.IsNullOrWhiteSpace(text))
            return false;

        if (!int.TryParse(text.Trim(), out var number) || number < 1 || number > count)
        {
            Console.WriteLine($"Нет точки {text.Trim()}. В истории {count}.");
            WaitEnter();
            return false;
        }

        index = number - 1;
        return true;
    }

    private static bool TryAskTime(IReadOnlyList<HistoryPoint> points, out int index)
    {
        index = 0;
        Console.Clear();
        Console.Write("Время или часть имени файла (пусто — отмена): ");
        var text = Console.ReadLine();
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var matches = HistoryArchive.Find(points, text.Trim());
        if (matches.Count == 0)
        {
            Console.WriteLine("Такой точки нет.");
            WaitEnter();
            return false;
        }

        if (matches.Count == 1)
        {
            index = matches[0];
            return true;
        }

        Console.WriteLine("Найдено несколько точек:");
        foreach (var match in matches)
            Console.WriteLine(HistoryArchive.Describe(points, match));

        Console.Write("Номер точки (пусто — отмена): ");
        var choice = Console.ReadLine();
        if (string.IsNullOrWhiteSpace(choice) || !int.TryParse(choice.Trim(), out var number))
            return false;

        index = number - 1;
        if (matches.Contains(index))
            return true;

        Console.WriteLine("Это не одна из найденных точек.");
        WaitEnter();
        return false;
    }

    private static void WaitEnter()
    {
        Console.Write("Enter...");
        Console.ReadLine();
    }

    private static string[] Load(HistoryPoint point)
    {
        var text = File.ReadAllText(point.FilePath).Replace("\r\n", "\n").Replace('\r', '\n');
        return text.Split('\n');
    }

    private static int VisibleRows()
    {
        var height = 24;
        try
        {
            height = Console.WindowHeight;
        }
        catch (IOException)
        {
        }

        return Math.Max(1, height - 3);
    }

    private static string Fit(string line)
    {
        var width = 120;
        try
        {
            width = Math.Max(1, Console.WindowWidth - 1);
        }
        catch (IOException)
        {
        }

        return line.Length <= width ? line : line[..width];
    }
}
