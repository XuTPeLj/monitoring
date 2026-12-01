using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace MonitoringWidget.ViewModels;

public sealed partial class MetricGroupViewModel : ObservableObject
{
    public MetricGroupViewModel(string name)
    {
        Name = name;
    }

    public string Name { get; }

    public ObservableCollection<MetricCardViewModel> Cards { get; } = new();

    [ObservableProperty]
    private bool _isShown = true;
}
