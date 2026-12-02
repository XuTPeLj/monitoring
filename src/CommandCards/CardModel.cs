using System.Collections.ObjectModel;
using System.ComponentModel;
using LiveChartsCore;
using LiveChartsCore.Defaults;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using SkiaSharp;

namespace CommandCards;

public sealed class CardModel : INotifyPropertyChanged
{
    private readonly ObservableCollection<DateTimePoint> _points = new();
    private string _clock = "";
    private string _settledState = "Ожидание";
    private bool _forceText;
    private bool _numeric;

    internal const int ChartPoints = 60;

    internal CardModel(CardDocument document)
    {
        Series =
        [
            new LineSeries<DateTimePoint>
            {
                Name = "Значение",
                Values = _points,
                GeometrySize = 6,
                GeometryStroke = null,
                LineSmoothness = 0.2,
                Fill = null,
                Stroke = new SolidColorPaint(SKColor.Parse("#3EC6FF")) { StrokeThickness = 2.2f },
                GeometryFill = new SolidColorPaint(SKColor.Parse("#3EC6FF"))
            }
        ];
        XAxes =
        [
            new DateTimeAxis(TimeSpan.FromSeconds(10), date => date.ToString("HH:mm:ss"))
            {
                TextSize = 11,
                LabelsRotation = 15,
                AnimationsSpeed = TimeSpan.Zero,
                LabelsPaint = new SolidColorPaint(SKColor.Parse("#8EA0B3")),
                SeparatorsPaint = new SolidColorPaint(SKColor.Parse("#243140")) { StrokeThickness = 1 }
            }
        ];
        YAxes =
        [
            new Axis
            {
                TextSize = 11,
                AnimationsSpeed = TimeSpan.Zero,
                Labeler = value => value.ToString("0"),
                LabelsPaint = new SolidColorPaint(SKColor.Parse("#8EA0B3")),
                SeparatorsPaint = new SolidColorPaint(SKColor.Parse("#243140")) { StrokeThickness = 1 }
            }
        ];
        FilePath = document.FilePath;
        FileName = document.FileName;
        Settings = document.Settings;
        LoadError = document.LoadError;
        if (document.LoadError is not null)
            ShowLoadError(document.LoadError);
        else
        {
            ClearResult();
            LoadSavedResult();
        }
    }

    public ObservableCollection<LogLine> AppendLines { get; } = new();
    public int TailVersion { get; private set; }
    public int CardWidth => CardSettings.NormalizeWidth(Settings.Width);
    public ISeries[] Series { get; }
    public Axis[] XAxes { get; }
    public Axis[] YAxes { get; }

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
    public string ListText => string.Join("\n", Lines);
    public bool IsRunning { get; private set; }
    public bool CanRun => !IsRunning;
    public bool HasResult { get; private set; }
    public bool Ok { get; private set; }
    public bool Failed { get; private set; }
    public bool ShowPlaceholder => !HasResult;
    public bool ShowText => HasResult && (_forceText || LoadError != null);
    public bool ShowLastNumber => HasResult && !_forceText && LoadError == null && Settings.Display == DisplayKind.LastValue && _numeric;
    public bool ShowLastText => HasResult && !_forceText && LoadError == null && Settings.Display == DisplayKind.LastValue && !_numeric;
    public bool ShowList => HasResult && !_forceText && LoadError == null && Settings.Display == DisplayKind.List && Lines.Count > 0;
    public bool ShowEmptyList => HasResult && !_forceText && LoadError == null && Settings.Display == DisplayKind.List && Lines.Count == 0;
    public bool ShowChart => HasResult && !_forceText && LoadError == null && Settings.Display == DisplayKind.Chart;
    public bool ShowAppend => !_forceText && LoadError == null && Settings.Display == DisplayKind.Append && AppendLines.Count > 0;
    public bool KeepHistory => Settings.KeepHistory;
    public bool ShowDetail => !string.IsNullOrEmpty(Detail);

    internal CardSettings Settings { get; private set; }
    internal string? LoadError { get; private set; }
    internal int Generation { get; private set; }

    internal bool Replace(CardDocument document, bool keepResult)
    {
        var unitChanged = Settings.Unit != document.Settings.Unit;
        var pathChanged = !string.Equals(Settings.ResultPath, document.Settings.ResultPath, StringComparison.OrdinalIgnoreCase);
        var filtersChanged = !SameFilters(Settings.FilterList, document.Settings.FilterList);
        var groupsChanged = !SameFilters(Settings.GroupList, document.Settings.GroupList);
        var replacementsChanged = !Settings.ReplacementList.SequenceEqual(document.Settings.ReplacementList);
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
            {
                ClearResult();
                LoadSavedResult();
            }
        }
        else if (pathChanged)
        {
            LoadSavedResult();
        }
        else if (filtersChanged || groupsChanged || replacementsChanged)
        {
            RefilterShown();
        }
        else if (unitChanged && HasResult && Settings.Display is DisplayKind.LastValue or DisplayKind.Chart)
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
        if (value)
            LoadSavedResult();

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
        BodyText = LineReplace.Apply(output.Text, Settings.ReplacementList);
        Headline = LineReplace.Apply(output.Headline, Settings.ReplacementList);
        Detail = LineReplace.Apply(output.Detail, Settings.ReplacementList);
        UnitText = output.Unit;
        _numeric = output.Numeric;
        Lines = LineReplace.Apply(output.Lines, Settings.ReplacementList);
        if (Settings.Display == DisplayKind.Chart && output.ChartValue is double chartValue)
            AppendChartPoint(chartValue);
        if (Settings.Display == DisplayKind.Append)
        {
            var kept = VisibleLines(output.Lines, continueGroups: true);
            if (kept.Count > 0)
            {
                foreach (var line in kept)
                    AppendLines.Add(LineText.Split(line, Settings.RuleList));

                while (AppendLines.Count > LineText.MaxAppendLines)
                    AppendLines.RemoveAt(0);

                if (IsAutomatic && output.Ok)
                    TryAppendResult(kept);

                TailVersion++;
            }

            HasResult = AppendLines.Count > 0;
        }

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
        _numeric = false;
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
        _numeric = false;
        Lines = [];
    }

    private void ClearResult()
    {
        _forceText = false;
        _numeric = false;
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
        AppendLines.Clear();
        _points.Clear();
    }

    private void LoadSavedResult()
    {
        if (LoadError != null || Settings.Display != DisplayKind.Append)
            return;

        var path = ResultFile.Resolve(Settings.ResultPath, FilePath);
        if (path.Length == 0)
            return;

        IReadOnlyList<string> lines;
        try
        {
            lines = ResultFile.ReadLines(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return;
        }

        lines = VisibleLines(lines, continueGroups: false);
        if (lines.Count > LineText.MaxAppendLines)
            lines = lines.Skip(lines.Count - LineText.MaxAppendLines).ToArray();

        AppendLines.Clear();
        foreach (var line in lines)
            AppendLines.Add(LineText.Split(line, Settings.RuleList));

        TailVersion++;
        if (AppendLines.Count == 0)
            return;

        _forceText = false;
        HasResult = true;
        Ok = true;
        Failed = false;
        StateLabel = "Из файла";
        _settledState = StateLabel;
    }

    private void RefilterShown()
    {
        if (Settings.Display != DisplayKind.Append)
            return;

        var path = ResultFile.Resolve(Settings.ResultPath, FilePath);
        if (path.Length > 0 && File.Exists(path))
        {
            LoadSavedResult();
            return;
        }

        var kept = VisibleLines(
            AppendLines.Select(line => string.Concat(line.Pieces.Select(piece => piece.Text))).ToArray(),
            continueGroups: false);
        AppendLines.Clear();
        foreach (var line in kept)
            AppendLines.Add(LineText.Split(line, Settings.RuleList));

        TailVersion++;
        HasResult = AppendLines.Count > 0;
    }

    private IReadOnlyList<string> VisibleLines(IReadOnlyList<string> lines, bool continueGroups)
    {
        var kept = LineFilter.Keep(lines, Settings.FilterList);
        var prior = continueGroups
            ? AppendLines.Select(line => string.Concat(line.Pieces.Select(piece => piece.Text))).ToArray()
            : [];
        return LineReplace.Apply(LineGroup.Collapse(kept, Settings.GroupList, prior), Settings.ReplacementList);
    }

    private static bool SameFilters(string[] left, string[] right)
    {
        if (left.Length != right.Length)
            return false;

        for (var i = 0; i < left.Length; i++)
        {
            if (!string.Equals(left[i], right[i], StringComparison.Ordinal))
                return false;
        }

        return true;
    }

    private void TryAppendResult(IReadOnlyList<string> lines)
    {
        try
        {
            ResultFile.AppendLines(ResultFile.Resolve(Settings.ResultPath, FilePath), lines);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private void AppendChartPoint(double value)
    {
        _points.Add(new DateTimePoint(DateTime.Now, value));
        while (_points.Count > ChartPoints)
            _points.RemoveAt(0);
    }

    private void Notify() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
}
