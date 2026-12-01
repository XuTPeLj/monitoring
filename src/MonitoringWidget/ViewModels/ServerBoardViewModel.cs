using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace MonitoringWidget.ViewModels;

public sealed partial class ServerBoardViewModel : ObservableObject
{
    public ServerBoardViewModel(string id, string title)
    {
        Id = id;
        Title = title;
        DashTitle = "— " + title;
    }

    public string Id { get; }

    public string Title { get; }

    public string DashTitle { get; }

    public ObservableCollection<MetricCardViewModel> Pings { get; } = new();

    public ObservableCollection<MetricGroupViewModel> Groups { get; } = new();

    [ObservableProperty]
    private bool _isShown = true;
}
