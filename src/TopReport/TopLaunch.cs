using System.Diagnostics;
using System.Text;

internal static class TopLaunch
{
    public static ProcessStartInfo Create(IReadOnlyList<string> parts)
    {
        var info = new ProcessStartInfo
        {
            FileName = parts[0],
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            CreateNoWindow = true
        };

        for (var i = 1; i < parts.Count; i++)
            info.ArgumentList.Add(parts[i]);

        return info;
    }

    public static ProcessStartInfo CreateScript(string scriptPath) =>
        Create(["powershell.exe", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", scriptPath]);

    public static ProcessStartInfo CreateCommand(string command) =>
        Create(["powershell.exe", "-NoProfile", "-ExecutionPolicy", "Bypass", "-Command", command]);

    public static async Task<TopCapture> CaptureAsync(string? directory = null, Action<int>? onCommand = null)
    {
        var scriptPath = CommandFile.Ensure(directory ?? AppContext.BaseDirectory);
        var commands = CommandFile.ReadCommands(scriptPath);
        if (commands.Count == 0)
            return new TopCapture(1, string.Empty, ["В command.ps1 нет команды."]);

        var output = new StringBuilder();
        var errors = new List<string>();
        var code = 0;
        for (var i = 0; i < commands.Count; i++)
        {
            onCommand?.Invoke(i);
            var step = await RunAsync(CreateCommand(commands[i]));
            if (step.Output.Length > 0)
            {
                if (output.Length > 0)
                    output.Append('\n');
                output.Append(step.Output);
            }

            errors.AddRange(step.Errors);
            if (step.ExitCode != 0)
                code = step.ExitCode;
        }

        return new TopCapture(code, output.ToString(), errors);
    }

    private static async Task<TopCapture> RunAsync(ProcessStartInfo startInfo)
    {
        using var process = new Process { StartInfo = startInfo };

        try
        {
            if (!process.Start())
                return new TopCapture(1, string.Empty, ["Не удалось запустить command.ps1."]);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return new TopCapture(1, string.Empty, ["Не удалось запустить command.ps1."]);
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
