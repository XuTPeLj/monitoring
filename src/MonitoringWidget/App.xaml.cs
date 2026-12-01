using System.Windows;
using MonitoringWidget.Infrastructure;
using MonitoringWidget.Services;
using MonitoringWidget.ViewModels;

namespace MonitoringWidget;

public partial class App : Application
{
    private TrayController? _tray;
    private MainViewModel? _viewModel;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        _viewModel = new MainViewModel(new FakeMetricsSource());
        var window = new MainWindow(_viewModel);
        _tray = new TrayController(window, _viewModel);
        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        _viewModel?.Dispose();
        base.OnExit(e);
    }
}
