using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace CommandCards;

internal enum SettingsOutcome
{
    Cancel,
    Saved,
    Deleted
}

public partial class SettingsWindow : Window
{
    private readonly string _folder;
    private readonly string _previousPath;

    public SettingsWindow(string folder, string previousPath, string fileName, CardSettings settings, bool allowDelete)
    {
        _folder = folder;
        _previousPath = previousPath;
        InitializeComponent();
        FileNameBox.Text = fileName;
        TitleBox.Text = settings.Title;
        CommandBox.Text = settings.Command;
        IntervalBox.Text = settings.IntervalSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
        TimeoutBox.Text = settings.TimeoutSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
        UnitBox.Text = settings.Unit;
        WidthBox.Text = settings.Width.ToString(System.Globalization.CultureInfo.InvariantCulture);
        DisplayBox.ItemsSource = DisplayKindText.Choices;
        DisplayBox.SelectionChanged += (_, _) => UpdateResultPathVisibility();
        DisplayBox.SelectedValue = settings.Display;
        if (DisplayBox.SelectedIndex < 0)
            DisplayBox.SelectedIndex = 0;

        ResultPathBox.Text = settings.ResultPath;
        FilterBox.Text = string.Join("\n", settings.FilterList);
        GroupBox.Text = string.Join("\n", settings.GroupList);
        KeepHistoryBox.IsChecked = settings.KeepHistory;
        UpdateResultPathVisibility();

        if (settings.ReplacementList.Length == 0)
            ReplacementsPanel.Children.Clear();
        else
        {
            foreach (var replacement in settings.ReplacementList)
                AddReplacementEditor(replacement);
        }

        if (settings.RuleList.Length == 0)
            RulesPanel.Children.Clear();
        else
        {
            foreach (var rule in settings.RuleList)
                AddRuleEditor(rule);
        }

        DeleteButton.Visibility = allowDelete ? Visibility.Visible : Visibility.Collapsed;
        Loaded += (_, _) =>
        {
            CommandBox.Focus();
            CommandBox.CaretIndex = CommandBox.Text.Length;
        };
    }

    internal SettingsOutcome Outcome { get; private set; } = SettingsOutcome.Cancel;

    internal static SettingsOutcome Show(
        Window owner,
        string folder,
        string previousPath,
        string fileName,
        CardSettings settings,
        bool allowDelete,
        out string savedPath)
    {
        var window = new SettingsWindow(folder, previousPath, fileName, settings, allowDelete)
        {
            Owner = owner
        };
        window.ShowDialog();
        savedPath = window.SavedPath;
        return window.Outcome;
    }

    private string SavedPath { get; set; } = "";

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var display = DisplayBox.SelectedValue is DisplayKind kind ? kind : DisplayKind.LastValue;
        if (!TryReadRules(out var rules, out var ruleError))
        {
            ErrorText.Text = ruleError;
            return;
        }

        if (!TryReadReplacements(out var replacements, out var replacementError))
        {
            ErrorText.Text = replacementError;
            return;
        }

        if (!CardForm.TryCreate(
                FileNameBox.Text,
                TitleBox.Text,
                CommandBox.Text,
                IntervalBox.Text,
                TimeoutBox.Text,
                display,
                UnitBox.Text,
                WidthBox.Text,
                ResultPathBox.Text,
                FilterBox.Text,
                GroupBox.Text,
                rules,
                replacements,
                KeepHistoryBox.IsChecked == true,
                out var settings,
                out var fileName,
                out var error))
        {
            ErrorText.Text = error;
            return;
        }

        if (CardFolder.ExistsOther(_folder, _previousPath, fileName))
        {
            ErrorText.Text = "Файл с таким именем уже есть.";
            return;
        }

        try
        {
            SavedPath = CardFolder.Save(_folder, _previousPath, fileName, settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ErrorText.Text = "Не удалось записать файл настроек.";
            return;
        }

        Outcome = SettingsOutcome.Saved;
        DialogResult = true;
    }

    private void UpdateResultPathVisibility()
    {
        ResultPathPanel.Visibility = DisplayBox.SelectedValue is DisplayKind.Append
            ? Visibility.Visible
            : Visibility.Collapsed;
        KeepHistoryPanel.Visibility = DisplayBox.SelectedValue is DisplayKind.List
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void ChooseResult_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Файл результата",
            Filter = "Текст|*.txt;*.log|Все файлы|*.*",
            FileName = Path.GetFileName(ResultPathBox.Text.Trim()),
            CheckFileExists = false,
            OverwritePrompt = false
        };
        var folder = Path.GetDirectoryName(ResultPathBox.Text.Trim());
        if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
            dialog.InitialDirectory = folder;

        if (dialog.ShowDialog(this) == true)
            ResultPathBox.Text = dialog.FileName;
    }

    private void AddReplacement_Click(object sender, RoutedEventArgs e) =>
        AddReplacementEditor(null);

    private void AddReplacementEditor(LineReplacement? replacement)
    {
        var pattern = new TextBox
        {
            Style = (Style)FindResource("FieldBox"),
            Text = replacement?.Pattern ?? "",
            Margin = new Thickness(0, 0, 0, 8),
            FontFamily = new FontFamily("Consolas")
        };
        var text = new TextBox
        {
            Style = (Style)FindResource("FieldBox"),
            Text = replacement?.Text ?? "",
            Margin = new Thickness(0, 0, 0, 8)
        };
        var remove = new Button
        {
            Content = "Удалить подмену",
            Style = (Style)FindResource("ActionButton"),
            HorizontalAlignment = HorizontalAlignment.Left
        };
        var label = (Style)FindResource("FieldLabel");
        var box = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
        box.Children.Add(new TextBlock { Text = "Регулярка", Style = label });
        box.Children.Add(pattern);
        box.Children.Add(new TextBlock { Text = "Текст", Style = label });
        box.Children.Add(text);
        box.Children.Add(remove);
        var holder = new Border
        {
            BorderBrush = (Brush)FindResource("Line"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10),
            Margin = new Thickness(0, 0, 0, 8),
            Child = box,
            Tag = new ReplacementEditor(pattern, text)
        };
        remove.Click += (_, _) => ReplacementsPanel.Children.Remove(holder);
        ReplacementsPanel.Children.Add(holder);
    }

    private bool TryReadReplacements(out LineReplacement[] replacements, out string error)
    {
        var list = new List<LineReplacement>();
        foreach (var child in ReplacementsPanel.Children)
        {
            if (child is not Border { Tag: ReplacementEditor editor })
                continue;

            if (string.IsNullOrWhiteSpace(editor.Pattern.Text) && string.IsNullOrEmpty(editor.Text.Text))
                continue;

            list.Add(new LineReplacement(editor.Pattern.Text.Trim(), editor.Text.Text));
        }

        replacements = list.ToArray();
        error = "";
        return true;
    }

    private sealed record ReplacementEditor(TextBox Pattern, TextBox Text);

    private void AddRule_Click(object sender, RoutedEventArgs e) =>
        AddRuleEditor(null);

    private void AddRuleEditor(LineRule? rule)
    {
        var city = rule?.Actions.Any(action => action.Kind == "city") ?? true;
        var copy = rule?.Actions.FirstOrDefault(action => action.Kind == "copy");
        var text = (Brush)FindResource("Text");
        var pattern = new TextBox
        {
            Style = (Style)FindResource("FieldBox"),
            Text = rule?.Pattern ?? LineText.DefaultPattern,
            Margin = new Thickness(0, 0, 0, 8),
            FontFamily = new FontFamily("Consolas")
        };
        var cityBox = new CheckBox
        {
            Content = "Город этого IP",
            IsChecked = rule is null || city,
            Foreground = text,
            Margin = new Thickness(0, 0, 0, 8)
        };
        var copyBox = new CheckBox
        {
            Content = "Копировать команду блокирования",
            IsChecked = rule is null || copy is not null,
            Foreground = text,
            Margin = new Thickness(0, 0, 0, 8)
        };
        var command = new TextBox
        {
            Style = (Style)FindResource("FieldBox"),
            Text = copy?.Command ?? LineText.DefaultBlockCommand,
            Margin = new Thickness(0, 0, 0, 8),
            FontFamily = new FontFamily("Consolas")
        };
        var remove = new Button
        {
            Content = "Удалить правило",
            Style = (Style)FindResource("ActionButton"),
            HorizontalAlignment = HorizontalAlignment.Left
        };
        var label = (Style)FindResource("FieldLabel");
        var box = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
        box.Children.Add(new TextBlock { Text = "Регулярное выражение", Style = label });
        box.Children.Add(pattern);
        box.Children.Add(cityBox);
        box.Children.Add(copyBox);
        box.Children.Add(new TextBlock { Text = "Команда блокирования", Style = label });
        box.Children.Add(command);
        box.Children.Add(remove);
        var holder = new Border
        {
            BorderBrush = (Brush)FindResource("Line"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10),
            Margin = new Thickness(0, 0, 0, 8),
            Child = box,
            Tag = new RuleEditor(pattern, cityBox, copyBox, command)
        };
        remove.Click += (_, _) => RulesPanel.Children.Remove(holder);
        RulesPanel.Children.Add(holder);
    }

    private bool TryReadRules(out LineRule[] rules, out string error)
    {
        var list = new List<LineRule>();
        foreach (var child in RulesPanel.Children)
        {
            if (child is not Border { Tag: RuleEditor editor })
                continue;

            var actions = new List<LineAction>();
            if (editor.City.IsChecked == true)
                actions.Add(new LineAction("Город этого IP", "city", ""));
            if (editor.Copy.IsChecked == true)
                actions.Add(new LineAction("Копировать команду блокирования", "copy", editor.Command.Text.Trim()));

            if (string.IsNullOrWhiteSpace(editor.Pattern.Text) && actions.Count == 0)
                continue;

            list.Add(new LineRule(editor.Pattern.Text.Trim(), actions));
        }

        rules = list.ToArray();
        error = "";
        return true;
    }

    private sealed record RuleEditor(TextBox Pattern, CheckBox City, CheckBox Copy, TextBox Command);

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        var answer = MessageBox.Show(
            this,
            "Удалить карточку и её файл настроек?",
            "Карточки команд",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes)
            return;

        try
        {
            if (!string.IsNullOrEmpty(_previousPath) && File.Exists(_previousPath))
                File.Delete(_previousPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ErrorText.Text = "Не удалось удалить файл настроек.";
            return;
        }

        Outcome = SettingsOutcome.Deleted;
        DialogResult = true;
    }
}
