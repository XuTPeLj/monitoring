using System.Diagnostics;
using System.Text;

internal static class TopLaunch
{
    public static string[] DefaultArguments { get; } = ["-b", "-n", "1", "-w", "200"];

    public static ProcessStartInfo Create(string[] topArguments, bool topOnPath)
    {
        var info = new ProcessStartInfo
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            CreateNoWindow = true
        };

        if (OperatingSystem.IsWindows() && !topOnPath)
        {
            info.FileName = "wsl.exe";
            info.ArgumentList.Add("--cd");
            info.ArgumentList.Add("/");
            info.ArgumentList.Add("-e");
            info.ArgumentList.Add("top");
        }
        else
        {
            info.FileName = "top";
        }

        foreach (var argument in topArguments)
            info.ArgumentList.Add(argument);

        return info;
    }

    public static async Task<TopCapture> CaptureAsync(bool topOnPath)
    {
        using var process = new Process { StartInfo = Create(DefaultArguments, topOnPath) };

        try
        {
            if (!process.Start())
                return new TopCapture(1, string.Empty, ["Не удалось запустить top."]);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return new TopCapture(1, string.Empty, ["Команда top не найдена. На Windows нужен WSL с установленным top."]);
        }

        var outputTask = process.StandardOutput.ReadToEndAsync();
        var errorTask = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();

        return new TopCapture(process.ExitCode, await outputTask, FilterErrors(await errorTask).ToArray());
    }

    public static IEnumerable<string> FilterErrors(string error)
    {
        foreach (var line in error.Split('\n'))
        {
            var trimmed = line.TrimEnd('\r');
            if (trimmed.Length == 0 || trimmed.StartsWith("wsl:", StringComparison.OrdinalIgnoreCase))
                continue;

            yield return trimmed;
        }
    }
}

internal sealed record TopCapture(int ExitCode, string Output, IReadOnlyList<string> Errors);
