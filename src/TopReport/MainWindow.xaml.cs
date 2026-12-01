using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace TopReport;

public partial class MainWindow : Window
{
    private readonly DispatcherTimer _timer;
    private readonly HashSet<string> _hidden = ColumnSettings.Load();
    private IReadOnlyList<HistoryPoint> _points = [];
    private string[] _columnNames = [];
    private string _currentText = string.Empty;
    private bool _capturing;
    private bool _auto;
    private bool _buildingColumns;

    public MainWindow()
    {
        InitializeComponent();
        _timer = new DispatcherTimer();
        _timer.Tick += (_, _) => BeginCapture(save: false);
        RefreshTitle();
        Reload();
    }

    public string SnapshotText => _currentText;

    public void BeginCapture(bool save = true)
    {
        if (_capturing)
            return;

        _capturing = true;
        UpdateAutoButtons();
        RefreshTitle(0);
        if (!_auto)
            StatusLine.Text = "Снимаю…";

        _ = CaptureAsync(save);
    }

    public void StartAuto()
    {
        if (_auto)
            return;

        _auto = true;
        _timer.Interval = TimeSpan.FromSeconds(IntervalSeconds());
        _timer.Start();
        UpdateAutoButtons();
        StatusLine.Text = "Автообновление. В историю пишется только «Запустить один раз».";
        BeginCapture(save: false);
    }

    public void StopAuto()
    {
        if (!_auto)
            return;

        _auto = false;
        _timer.Stop();
        UpdateAutoButtons();
        StatusLine.Text = "Автообновление остановлено.";
    }

    public void GoTo(string query)
    {
        var hits = HistoryArchive.Find(_points, query.Trim());
        if (hits.Count == 0)
        {
            StatusLine.Text = "Такой точки нет.";
            return;
        }

        SelectIndex(hits[^1]);
        if (hits.Count > 1)
            StatusLine.Text = $"{PositionLabel(hits[^1])}  найдено {hits.Count}, показана последняя";
    }

    protected override void OnClosed(EventArgs e)
    {
        _timer.Stop();
        base.OnClosed(e);
    }

    private async Task CaptureAsync(bool save)
    {
        string? error = null;
        var output = string.Empty;
        try
        {
            var capture = await TopLaunch.CaptureAsync(onCommand: index =>
                Dispatcher.Invoke(() => RefreshTitle(index)));
            output = capture.Output;
            if (capture.ExitCode == 0 && output.Length > 0)
            {
                if (save)
                    HistoryArchive.Save(output);
            }
            else if (capture.Errors.Count > 0)
                error = string.Join(Environment.NewLine, capture.Errors);
            else if (capture.ExitCode != 0)
                error = "Команда завершилась с ошибкой.";
            else
                error = "Команда ничего не вывела.";
        }
        catch (Exception ex)
        {
            error = ex.Message;
        }

        if (save)
            Reload();
        else if (output.Length > 0)
            ShowText(output);

        if (error is not null)
            StatusLine.Text = error;
        else if (!save && output.Length > 0)
            StatusLine.Text = "Автообновление. В историю пишется только «Запустить один раз».";

        _capturing = false;
        RefreshTitle();
        UpdateAutoButtons();
    }

    private void Reload()
    {
        _points = HistoryArchive.Load();
        var rows = new List<HistoryRow>(_points.Count);
        for (var i = 0; i < _points.Count; i++)
            rows.Add(new HistoryRow(i, HistoryArchive.Describe(_points, i)));

        PointList.ItemsSource = rows;
        if (rows.Count == 0)
        {
            ShowText(string.Empty);
            StatusLine.Text = "Снимков пока нет. Нажмите «Запустить один раз».";
            return;
        }

        SelectIndex(rows.Count - 1);
    }

    private void SelectIndex(int index)
    {
        if (PointList.Items.Count == 0)
            return;

        index = Math.Clamp(index, 0, PointList.Items.Count - 1);
        PointList.SelectedIndex = index;
        PointList.ScrollIntoView(PointList.SelectedItem);
    }

    private void ShowIndex(int index)
    {
        if (_auto && !_capturing)
            StopAuto();

        var point = _points[index];
        ShowText(File.ReadAllText(point.FilePath));
        StatusLine.Text = PositionLabel(index);
    }

    private void ShowText(string text)
    {
        _currentText = text;
        var table = text.Length == 0 ? null : TopTable.Parse(text);
        if (table is null)
        {
            SummaryBlock.Text = string.Empty;
            SummaryBlock.Visibility = Visibility.Collapsed;
            ProcessGrid.Columns.Clear();
            ProcessGrid.ItemsSource = null;
            ProcessGrid.Visibility = Visibility.Collapsed;
            RawBox.Text = text;
            RawBox.Visibility = Visibility.Visible;
            return;
        }

        SummaryBlock.Text = string.Join(Environment.NewLine, table.Summary);
        SummaryBlock.Visibility = Visibility.Visible;
        RawBox.Visibility = Visibility.Collapsed;
        ProcessGrid.Visibility = Visibility.Visible;
        EnsureColumnChecks(table.Columns);
        BindGrid(table);
    }

    private void EnsureColumnChecks(IReadOnlyList<TopColumn> columns)
    {
        var names = columns.Select(column => column.Name).ToArray();
        if (_columnNames.SequenceEqual(names))
            return;

        _buildingColumns = true;
        _columnNames = names;
        ColumnPanel.Children.Clear();
        HighlightColumn.ItemsSource = names;
        HighlightColumn.SelectedItem = names.Contains("%CPU") ? "%CPU" : names.FirstOrDefault();
        foreach (var name in names)
        {
            var box = new CheckBox
            {
                Content = name,
                IsChecked = !_hidden.Contains(name),
                Margin = new Thickness(0, 0, 14, 6),
                VerticalAlignment = VerticalAlignment.Center
            };
            box.Checked += ColumnCheck_Changed;
            box.Unchecked += ColumnCheck_Changed;
            ColumnPanel.Children.Add(box);
        }

        _buildingColumns = false;
    }

    private void BindGrid(TopTable table)
    {
        var highlight = HighlightColumn.SelectedItem as string;
        ProcessGrid.Columns.Clear();
        for (var i = 0; i < table.Columns.Count; i++)
        {
            var name = table.Columns[i].Name;
            if (_hidden.Contains(name))
                continue;

            ProcessGrid.Columns.Add(CopyableColumn(name, i, name == highlight));
        }

        ProcessGrid.ItemsSource = table.Processes;
    }

    private void RememberHiddenColumns()
    {
        _hidden.Clear();
        foreach (var child in ColumnPanel.Children)
        {
            if (child is CheckBox { IsChecked: not true, Content: string name })
                _hidden.Add(name);
        }

        ColumnSettings.Save(_hidden);
    }

    private string PositionLabel(int index)
    {
        var point = _points[index];
        return $"{index + 1} / {_points.Count}   {point.TakenAt:yyyy-MM-dd HH:mm:ss.fff}";
    }

    private double IntervalSeconds()
    {
        var text = IntervalBox.Text.Trim().Replace(',', '.');
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && value >= 1)
            return Math.Min(value, 3600);

        return 3;
    }

    private void RefreshTitle(int runningIndex = -1)
    {
        var commands = CommandFile.ReadCommands(CommandFile.Ensure(AppContext.BaseDirectory));
        Title = CommandFile.Title(commands, runningIndex);
    }

    private void UpdateAutoButtons()
    {
        StartAutoButton.IsEnabled = !_auto;
        StopAutoButton.IsEnabled = _auto;
        OnceButton.IsEnabled = !_capturing;
    }

    private void PointList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (PointList.SelectedItem is HistoryRow row)
            ShowIndex(row.Index);
    }

    private void Once_Click(object sender, RoutedEventArgs e) => BeginCapture(save: true);

    private void StartAuto_Click(object sender, RoutedEventArgs e) => StartAuto();

    private void StopAuto_Click(object sender, RoutedEventArgs e) => StopAuto();

    private void Find_Click(object sender, RoutedEventArgs e) => GoTo(QueryBox.Text);

    private void QueryBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;

        GoTo(QueryBox.Text);
        e.Handled = true;
    }

    private void ColumnCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (_buildingColumns)
            return;

        RememberHiddenColumns();
        ShowText(_currentText);
    }

    private void HighlightColumn_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_buildingColumns || _currentText.Length == 0)
            return;

        ShowText(_currentText);
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.OriginalSource is TextBox)
            return;

        if (e.Key == Key.Left)
        {
            SelectIndex(PointList.SelectedIndex - 1);
            e.Handled = true;
        }
        else if (e.Key == Key.Right)
        {
            SelectIndex(PointList.SelectedIndex + 1);
            e.Handled = true;
        }
    }

    private static DataGridTemplateColumn CopyableColumn(string name, int index, bool highlight)
    {
        var box = new FrameworkElementFactory(typeof(TextBox));
        box.SetValue(TextBox.IsReadOnlyProperty, true);
        box.SetValue(TextBox.IsReadOnlyCaretVisibleProperty, true);
        box.SetValue(TextBox.BorderThicknessProperty, new Thickness(0));
        box.SetValue(TextBox.BackgroundProperty, Brushes.Transparent);
        box.SetValue(TextBox.FontFamilyProperty, new FontFamily("Consolas"));
        box.SetValue(TextBox.FontSizeProperty, 13.0);
        box.SetValue(TextBox.PaddingProperty, new Thickness(4, 1, 4, 1));
        box.SetValue(TextBox.VerticalContentAlignmentProperty, VerticalAlignment.Center);
        box.SetBinding(TextBox.TextProperty, new Binding($"Cells[{index}]") { Mode = BindingMode.OneWay });
        box.AddHandler(UIElement.PreviewKeyDownEvent, new KeyEventHandler(CopyCell));
        if (highlight)
        {
            box.SetValue(TextBox.FontWeightProperty, FontWeights.Bold);
            box.SetValue(TextBox.ForegroundProperty, new SolidColorBrush(Color.FromRgb(180, 83, 9)));
        }

        return new DataGridTemplateColumn
        {
            Header = name,
            Width = new DataGridLength(1, DataGridLengthUnitType.Auto),
            ClipboardContentBinding = new Binding($"Cells[{index}]"),
            CellTemplate = new DataTemplate { VisualTree = box }
        };
    }

    private static void CopyCell(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox box || box.SelectionLength > 0)
            return;

        if (e.Key != Key.C || Keyboard.Modifiers != ModifierKeys.Control)
            return;

        if (box.Text.Length == 0)
            return;

        Clipboard.SetText(box.Text);
        e.Handled = true;
    }

    private sealed class HistoryRow(int index, string title)
    {
        public int Index { get; } = index;

        public override string ToString() => title;
    }
}
