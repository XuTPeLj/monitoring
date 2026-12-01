using System.Windows.Forms;
using MonitoringWidget.ViewModels;

namespace MonitoringWidget.Infrastructure;

public sealed class TrayController : IDisposable
{
    private readonly MainWindow _window;
    private readonly MainViewModel _viewModel;
    private readonly NotifyIcon _icon;
    private readonly ToolStripMenuItem _pinItem;

    public TrayController(MainWindow window, MainViewModel viewModel)
    {
        _window = window;
        _viewModel = viewModel;
        _pinItem = new ToolStripMenuItem("Закрепить")
        {
            Checked = viewModel.IsPinned
        };
        _pinItem.Click += (_, _) => viewModel.TogglePinCommand.Execute(null);

        var openItem = new ToolStripMenuItem("Открыть");
        openItem.Click += (_, _) => _window.ShowFromTray();

        var exitItem = new ToolStripMenuItem("Выход");
        exitItem.Click += (_, _) => _window.ExitApplication();

        var menu = new ContextMenuStrip();
        menu.Items.Add(openItem);
        menu.Items.Add(_pinItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(exitItem);

        _icon = new NotifyIcon
        {
            Icon = AppIcon.TrayIcon,
            Visible = true,
            Text = BuildTip(),
            ContextMenuStrip = menu
        };
        _icon.MouseClick += (_, args) =>
        {
            if (args.Button == MouseButtons.Left)
                _window.ShowFromTray();
        };

        viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    public void Dispose()
    {
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _icon.Visible = false;
        _icon.Dispose();
    }

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.IsPinned))
            _pinItem.Checked = _viewModel.IsPinned;

        if (e.PropertyName is nameof(MainViewModel.CriticalCount) or nameof(MainViewModel.HasStale))
            _icon.Text = BuildTip();
    }

    private string BuildTip()
    {
        if (_viewModel.CriticalCount > 0)
            return TrimTip($"Мониторинг — критичных: {_viewModel.CriticalCount}");

        return "Мониторинг";
    }

    private static string TrimTip(string text) => text.Length <= 63 ? text : text[..63];
}
