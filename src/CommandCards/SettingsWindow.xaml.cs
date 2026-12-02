using System.Windows;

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
        DisplayBox.ItemsSource = DisplayKindText.Choices;
        DisplayBox.SelectedValue = settings.Display;
        if (DisplayBox.SelectedIndex < 0)
            DisplayBox.SelectedIndex = 0;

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
        if (!CardForm.TryCreate(
                FileNameBox.Text,
                TitleBox.Text,
                CommandBox.Text,
                IntervalBox.Text,
                TimeoutBox.Text,
                display,
                UnitBox.Text,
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
