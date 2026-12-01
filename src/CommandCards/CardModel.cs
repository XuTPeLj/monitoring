using System.ComponentModel;

namespace CommandCards;

public sealed class CardModel : INotifyPropertyChanged
{
    private string _clock = "";
    private string _settledState = "Ожидание";
    private bool _forceText;

    internal CardModel(CardDocument document)
    {
        FilePath = document.FilePath;
        FileName = document.FileName;
        Settings = document.Settings;
        LoadError = document.LoadError;
        if (document.LoadError is not null)
            ShowLoadError(document.LoadError);
        else
            ClearResult();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string FilePath { get; private set; }
    public string FileName { get; private set; }
    public string CommandText => Settings.Command;
    public string Heading => string.IsNullOrWhiteSpace(Settings.Title)
        ? Path.GetFileNameWithoutExtension(FileName)
        : Settings.Title;

    public bool IsAutomatic { get; private set; }

    public string Meta
    {
        get
        {
            var mode = IsAutomatic ? "авто" : "вручную";
            var text = $"{mode} · каждые {Settings.IntervalSeconds} с · {StateLabel}";
            return string.IsNullOrEmpty(_clock) ? text : $"{text} · {_clock}";
        }
    }

    public string StateLabel { get; private set; } = "Ожидание";
    public string BodyText { get; private set; } = "";
    public string Headline { get; private set; } = "";
    public string Detail { get; private set; } = "";
    public string UnitText { get; private set; } = "";
    public bool ShowUnit => UnitText.Length > 0;
    public IReadOnlyList<string> Lines { get; private set; } = [];
    public bool IsRunning { get; private set; }
    public bool CanRun => !IsRunning;
    public bool HasResult { get; private set; }
    public bool Ok { get; private set; }
    public bool Failed { get; private set; }
    public bool ShowPlaceholder => !HasResult;
    public bool ShowText => HasResult && (_forceText || LoadError != null || Settings.Display == DisplayKind.Text);
    public bool ShowLastLine => HasResult && !_forceText && LoadError == null && Settings.Display == DisplayKind.LastLine;
    public bool ShowNumber => HasResult && !_forceText && LoadError == null && Settings.Display == DisplayKind.Number;
    public bool ShowLines => HasResult && !_forceText && LoadError == null && Settings.Display == DisplayKind.Lines && Lines.Count > 0;
    public bool ShowEmptyLines => HasResult && !_forceText && LoadError == null && Settings.Display == DisplayKind.Lines && Lines.Count == 0;
    public bool ShowStatus => HasResult && !_forceText && LoadError == null && Settings.Display == DisplayKind.Status;
    public bool ShowDetail => !string.IsNullOrEmpty(Detail);

    internal CardSettings Settings { get; private set; }
    internal string? LoadError { get; private set; }
    internal int Generation { get; private set; }

    internal bool Replace(CardDocument document, bool keepResult)
    {
        var unitChanged = Settings.Unit != document.Settings.Unit;
        var changed = LoadError != document.LoadError
            || Settings.Command != document.Settings.Command
            || Settings.Display != document.Settings.Display;
        FilePath = document.FilePath;
        FileName = document.FileName;
        Settings = document.Settings;
        LoadError = document.LoadError;

        if (!keepResult || changed)
        {
            Generation++;
            if (document.LoadError is not null)
                ShowLoadError(document.LoadError);
            else
                ClearResult();
        }
        else if (unitChanged && HasResult && Settings.Display == DisplayKind.Number)
        {
            UnitText = Settings.Unit;
        }

        Notify();
        return changed;
    }

    internal void SetAutomatic(bool value)
    {
        if (IsAutomatic == value)
            return;

        IsAutomatic = value;
        Notify();
    }

    internal void MarkRunning()
    {
        IsRunning = true;
        StateLabel = "Выполняется…";
        Notify();
    }

    internal void Show(PresentedOutput output, int generation)
    {
        if (generation != Generation)
            return;

        _forceText = false;
        HasResult = true;
        Ok = output.Ok;
        Failed = output.Failed;
        StateLabel = output.State;
        _settledState = output.State;
        _clock = DateTime.Now.ToString("HH:mm:ss");
        BodyText = output.Text;
        Headline = output.Headline;
        Detail = output.Detail;
        UnitText = output.Unit;
        Lines = output.Lines;
        Notify();
    }

    internal void ShowMessage(string state, string text, bool failed)
    {
        _forceText = true;
        HasResult = true;
        Ok = false;
        Failed = failed;
        StateLabel = state;
        _settledState = state;
        _clock = DateTime.Now.ToString("HH:mm:ss");
        BodyText = text;
        Headline = "—";
        Detail = text;
        UnitText = "";
        Lines = [];
        Notify();
    }

    internal void MarkFinished(int generation)
    {
        IsRunning = false;
        if (generation == Generation && StateLabel == "Выполняется…")
            StateLabel = _settledState;

        Notify();
    }

    private void ShowLoadError(string message)
    {
        HasResult = true;
        Ok = false;
        Failed = true;
        StateLabel = "Файл не читается";
        _settledState = StateLabel;
        _clock = "";
        BodyText = message;
        Headline = "—";
        Detail = message;
        UnitText = "";
        Lines = [];
    }

    private void ClearResult()
    {
        _forceText = false;
        HasResult = false;
        Ok = false;
        Failed = false;
        StateLabel = "Ожидание";
        _settledState = StateLabel;
        _clock = "";
        BodyText = "";
        Headline = "";
        Detail = "";
        UnitText = "";
        Lines = [];
    }

    private void Notify() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
}
