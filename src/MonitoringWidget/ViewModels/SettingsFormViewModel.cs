using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MonitoringWidget.Models;
using MonitoringWidget.Services;

namespace MonitoringWidget.ViewModels;

public sealed partial class MetricOptionViewModel : ObservableObject
{
    public MetricOptionViewModel(string name, string title, bool isChecked)
    {
        Name = name;
        Title = title;
        IsChecked = isChecked;
    }

    public string Name { get; }

    public string Title { get; }

    [ObservableProperty]
    private bool _isChecked;
}

public sealed partial class MetricOptionGroupViewModel : ObservableObject
{
    public MetricOptionGroupViewModel(string name, IEnumerable<MetricOptionViewModel> options)
    {
        Name = name;
        Options = new ObservableCollection<MetricOptionViewModel>(options);
    }

    public string Name { get; }

    public ObservableCollection<MetricOptionViewModel> Options { get; }

    [RelayCommand]
    private void SelectAll()
    {
        foreach (var option in Options)
            option.IsChecked = true;
    }

    [RelayCommand]
    private void SelectNone()
    {
        foreach (var option in Options)
            option.IsChecked = false;
    }
}

public sealed partial class SettingsFormViewModel : ObservableObject
{
    public SettingsFormViewModel()
    {
        Groups = new ObservableCollection<MetricOptionGroupViewModel>();
    }

    [ObservableProperty]
    private string _apiBaseUrl = string.Empty;

    [ObservableProperty]
    private string _apiToken = string.Empty;

    [ObservableProperty]
    private string _refreshSecondsText = "3";

    [ObservableProperty]
    private string _timeoutSecondsText = "10";

    [ObservableProperty]
    private string _errorText = string.Empty;

    [ObservableProperty]
    private bool _hasError;

    public ObservableCollection<MetricOptionGroupViewModel> Groups { get; }

    public static SettingsFormViewModel From(AppSettings settings)
    {
        var form = new SettingsFormViewModel
        {
            ApiBaseUrl = settings.ApiBaseUrl,
            ApiToken = settings.ApiToken,
            RefreshSecondsText = settings.RefreshSeconds.ToString(),
            TimeoutSecondsText = settings.TimeoutSeconds.ToString()
        };

        foreach (var groupName in MetricCatalog.GroupOrder)
        {
            var options = MetricCatalog.All
                .Where(profile => profile.Group == groupName)
                .Select(profile => new MetricOptionViewModel(
                    profile.Name,
                    profile.Title,
                    !settings.VisibleMetrics.TryGetValue(profile.Name, out var visible) || visible));
            form.Groups.Add(new MetricOptionGroupViewModel(groupName, options));
        }

        return form;
    }

    public bool TryBuild(out AppSettings settings)
    {
        settings = new AppSettings();
        var url = ApiBaseUrl.Trim();
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
        {
            SetError("Адрес должен начинаться с http:// или https://");
            return false;
        }

        if (!int.TryParse(RefreshSecondsText.Trim(), out var refresh) || refresh is < 1 or > 300)
        {
            SetError("Интервал обновления — число от 1 до 300 секунд");
            return false;
        }

        if (!int.TryParse(TimeoutSecondsText.Trim(), out var timeout) || timeout is < 1 or > 120)
        {
            SetError("Таймаут — число от 1 до 120 секунд");
            return false;
        }

        var visible = new Dictionary<string, bool>(StringComparer.Ordinal);
        foreach (var group in Groups)
        {
            foreach (var option in group.Options)
                visible[option.Name] = option.IsChecked;
        }

        settings = new AppSettings
        {
            ApiBaseUrl = url.TrimEnd('/'),
            ApiToken = ApiToken.Trim(),
            RefreshSeconds = refresh,
            TimeoutSeconds = timeout,
            VisibleMetrics = visible
        };
        SetError(string.Empty);
        return true;
    }

    private void SetError(string message)
    {
        ErrorText = message;
        HasError = message.Length > 0;
    }
}
