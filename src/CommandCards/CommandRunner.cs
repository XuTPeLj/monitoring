using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace CommandCards;

internal sealed record CommandResult(
    int ExitCode,
    string Output,
    string Error,
    bool TimedOut,
    bool Cancelled,
    string? Failure)
{
    public static CommandResult Failed(string message) => new(1, "", "", false, false, message);
}

internal static class CommandRunner
{
    internal const int MaxOutputChars = 20_000;

    private static readonly Encoding Utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    public static ProcessStartInfo Create(string command)
    {
        var script = "$ProgressPreference = 'SilentlyContinue'\r\n$OutputEncoding = [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding $false\r\n" + command;
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
        var info = new ProcessStartInfo
        {
            FileName = "powershell.exe",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Utf8,
            StandardErrorEncoding = Utf8,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden
        };
        info.ArgumentList.Add("-NoProfile");
        info.ArgumentList.Add("-NonInteractive");
        info.ArgumentList.Add("-ExecutionPolicy");
        info.ArgumentList.Add("Bypass");
        info.ArgumentList.Add("-EncodedCommand");
        info.ArgumentList.Add(encoded);
        return info;
    }

    public static string ScriptOf(ProcessStartInfo info)
    {
        var index = info.ArgumentList.IndexOf("-EncodedCommand");
        var bytes = Convert.FromBase64String(info.ArgumentList[index + 1]);
        return Encoding.Unicode.GetString(bytes);
    }

    public static async Task<CommandResult> RunAsync(string command, int timeoutSeconds, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command))
            return CommandResult.Failed("Команда не задана.");

        timeoutSeconds = Math.Clamp(timeoutSeconds, 1, CardSettings.MaxTimeoutSeconds);
        using var process = new Process { StartInfo = Create(command) };
        try
        {
            if (!process.Start())
                return CommandResult.Failed("Не удалось запустить PowerShell.");
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            return CommandResult.Failed("Не удалось запустить PowerShell.");
        }

        var outputTask = ReadCappedAsync(process.StandardOutput);
        var errorTask = ReadCappedAsync(process.StandardError);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);

        try
        {
            await process.WaitForExitAsync(linked.Token);
        }
        catch (OperationCanceledException)
        {
            var cancelled = cancellationToken.IsCancellationRequested;
            TryKill(process);
            await WaitExit(process);
            return new CommandResult(
                ExitCodeOf(process),
                await outputTask,
                await errorTask,
                TimedOut: !cancelled,
                Cancelled: cancelled,
                Failure: null);
        }

        return new CommandResult(
            ExitCodeOf(process),
            await outputTask,
            await errorTask,
            false,
            false,
            null);
    }

    private static async Task<string> ReadCappedAsync(StreamReader reader)
    {
        var buffer = new char[4096];
        var builder = new StringBuilder();
        try
        {
            while (builder.Length < MaxOutputChars)
            {
                var want = Math.Min(buffer.Length, MaxOutputChars - builder.Length);
                var count = await reader.ReadAsync(buffer.AsMemory(0, want));
                if (count == 0)
                    return Normalize(builder.ToString());

                builder.Append(buffer, 0, count);
            }

            var extra = await reader.ReadAsync(buffer.AsMemory(0, 1));
            if (extra == 0)
                return Normalize(builder.ToString());
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
        {
            return Normalize(builder.ToString());
        }

        _ = DrainAsync(reader);
        var text = Normalize(builder.ToString());
        return text.Length == 0 ? "… вывод обрезан" : text + "\n… вывод обрезан";
    }

    private static async Task DrainAsync(StreamReader reader)
    {
        try
        {
            await reader.ReadToEndAsync();
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
        {
        }
    }

    private static string Normalize(string text) =>
        text.Replace("\r\n", "\n").Replace('\r', '\n').Trim();

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
        }
    }

    private static async Task WaitExit(Process process)
    {
        try
        {
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(2));
        }
        catch (Exception ex) when (ex is TimeoutException or InvalidOperationException)
        {
        }
    }

    private static int ExitCodeOf(Process process)
    {
        try
        {
            return process.HasExited ? process.ExitCode : -1;
        }
        catch (InvalidOperationException)
        {
            return -1;
        }
    }
}
