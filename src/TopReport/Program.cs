using System.Text;

Console.OutputEncoding = Encoding.UTF8;

var capture = await TopLaunch.CaptureAsync(ExistsOnPath("top"));
return TopSession.Show(capture, Console.Out, Console.Error, IsInteractive());

static bool IsInteractive()
{
    try
    {
        return !Console.IsInputRedirected && !Console.IsOutputRedirected;
    }
    catch (IOException)
    {
        return false;
    }
}

static bool ExistsOnPath(string name)
{
    var path = Environment.GetEnvironmentVariable("PATH");
    if (string.IsNullOrEmpty(path))
        return false;

    foreach (var directory in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
    {
        var candidate = Path.Combine(directory, name);
        if (File.Exists(candidate) || File.Exists(candidate + ".exe"))
            return true;
    }

    return false;
}
