using CommunityToolkit.Mvvm.ComponentModel;

namespace MonitoringWidget.ViewModels;

public sealed partial class PeriodOption : ObservableObject
{
    public required string Key { get; init; }

    public required string Label { get; init; }

    [ObservableProperty]
    private bool _isSelected;
}
