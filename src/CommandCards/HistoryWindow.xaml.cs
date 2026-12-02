using System.Windows;
using System.Windows.Controls;

namespace CommandCards;

public partial class HistoryWindow : Window
{
    public HistoryWindow(string cardFilePath, string title)
    {
        InitializeComponent();
        Title = "История изменений — " + title;
        var entries = ChangeHistory.List(cardFilePath);
        Entries.ItemsSource = entries;
        if (entries.Count == 0)
        {
            Entries.Visibility = Visibility.Collapsed;
            Body.Visibility = Visibility.Collapsed;
            EmptyText.Visibility = Visibility.Visible;
            return;
        }

        Entries.SelectedIndex = 0;
    }

    private void Entries_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Entries.SelectedItem is not HistoryEntry entry)
            return;

        try
        {
            Body.Text = ChangeHistory.Read(entry.Path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Body.Text = "Не удалось прочитать запись.";
        }
    }
}
