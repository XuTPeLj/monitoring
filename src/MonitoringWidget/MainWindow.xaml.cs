using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using MonitoringWidget.Infrastructure;
using MonitoringWidget.ViewModels;

namespace MonitoringWidget;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private bool _allowClose;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Icon = AppIcon.WindowIcon;
        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        Loaded += OnLoaded;
    }

    public void ShowFromTray()
    {
        ShowInTaskbar = true;
        Show();
        if (WindowState == WindowState.Minimized)
            WindowState = WindowState.Normal;

        Activate();
    }

    public void ExitApplication()
    {
        _allowClose = true;
        System.Windows.Application.Current.Shutdown();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_allowClose)
        {
            e.Cancel = true;
            Hide();
            ShowInTaskbar = false;
            return;
        }

        base.OnClosing(e);
    }

    protected override void OnStateChanged(EventArgs e)
    {
        if (WindowState == WindowState.Maximized)
            WindowState = WindowState.Normal;

        base.OnStateChanged(e);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ApplyLayout();
        var area = SystemParameters.WorkArea;
        Left = Math.Max(area.Left + 8, area.Right - Width - 16);
        Top = area.Top + 16;
        if (Top + Height > area.Bottom)
            Top = Math.Max(area.Top, area.Bottom - Height - 8);
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.IsCompact))
            ApplyLayout();

        if (e.PropertyName == nameof(MainViewModel.DisplayRevision))
            FitServerColumns();
    }

    private void ApplyLayout()
    {
        var area = SystemParameters.WorkArea;
        if (_viewModel.IsCompact)
        {
            MinWidth = 480;
            MinHeight = 520;
            ListColumn.MinWidth = 0;
            ListColumn.Width = new GridLength(1, GridUnitType.Star);
            SplitColumn.Width = new GridLength(0);
            ChartColumn.MinWidth = 0;
            ChartColumn.Width = new GridLength(0);
            PaneSplit.Visibility = Visibility.Collapsed;
            ChartHost.Visibility = Visibility.Collapsed;
            Width = 840;
            Height = Math.Min(820, Math.Max(520, area.Height - 24));
        }
        else
        {
            var width = Math.Min(area.Width - 32, Math.Max(ActualWidth, 1480));
            MinWidth = Math.Min(900, area.Width - 16);
            MinHeight = 560;
            ListColumn.MinWidth = 240;
            ChartColumn.MinWidth = 320;
            ListColumn.Width = new GridLength(1, GridUnitType.Star);
            SplitColumn.Width = GridLength.Auto;
            ChartColumn.Width = new GridLength(1, GridUnitType.Star);
            PaneSplit.Visibility = Visibility.Visible;
            ChartHost.Visibility = Visibility.Visible;
            Width = width;
            Height = Math.Min(780, Math.Max(560, area.Height - 24));
        }

        if (!double.IsNaN(Left) && Left + Width > area.Right)
            Left = Math.Max(area.Left + 8, area.Right - Width - 8);
        if (!double.IsNaN(Top) && Top + Height > area.Bottom)
            Top = Math.Max(area.Top + 8, area.Bottom - Height - 8);
    }

    private void BoardScroll_SizeChanged(object sender, SizeChangedEventArgs e) => FitServerColumns();

    private void FitServerColumns()
    {
        var count = Math.Max(1, _viewModel.Servers.Count(server => server.IsShown));
        const double minColumn = 230;
        var viewport = BoardScroll.ViewportWidth;
        if (double.IsNaN(viewport) || viewport <= 1)
            viewport = BoardScroll.ActualWidth;

        if (double.IsNaN(viewport) || viewport <= 1)
            return;

        var horizontalMargin = ServerColumns.Margin.Left + ServerColumns.Margin.Right;
        ServerColumns.Width = Math.Max(1, Math.Max(viewport - horizontalMargin, count * minColumn));
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source || FindAncestor<System.Windows.Controls.Button>(source) is not null)
            return;

        if (e.ClickCount == 2)
        {
            _viewModel.ToggleCompactCommand.Execute(null);
            return;
        }

        try
        {
            DragMove();
        }
        catch (InvalidOperationException)
        {
        }
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState.Minimized;

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private static T? FindAncestor<T>(DependencyObject? node) where T : DependencyObject
    {
        while (node is not null)
        {
            if (node is T match)
                return match;

            node = VisualTreeHelper.GetParent(node);
        }

        return null;
    }
}
