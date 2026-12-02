using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace CommandCards;

internal static class TailScroll
{
    public static readonly DependencyProperty FollowProperty = DependencyProperty.RegisterAttached(
        "Follow",
        typeof(bool),
        typeof(TailScroll),
        new PropertyMetadata(false, OnFollowChanged));

    public static readonly DependencyProperty VersionProperty = DependencyProperty.RegisterAttached(
        "Version",
        typeof(int),
        typeof(TailScroll),
        new PropertyMetadata(0, OnVersionChanged));

    private static readonly DependencyProperty AtEndProperty = DependencyProperty.RegisterAttached(
        "AtEnd",
        typeof(bool),
        typeof(TailScroll),
        new PropertyMetadata(true));

    private static readonly DependencyProperty MovingProperty = DependencyProperty.RegisterAttached(
        "Moving",
        typeof(bool),
        typeof(TailScroll),
        new PropertyMetadata(false));

    public static bool GetFollow(DependencyObject element) => (bool)element.GetValue(FollowProperty);

    public static void SetFollow(DependencyObject element, bool value) => element.SetValue(FollowProperty, value);

    public static int GetVersion(DependencyObject element) => (int)element.GetValue(VersionProperty);

    public static void SetVersion(DependencyObject element, int value) => element.SetValue(VersionProperty, value);

    public static bool ShouldFollow(double offset, double viewport, double extent) =>
        extent <= viewport + 1 || offset + viewport >= extent - 16;

    private static void OnFollowChanged(DependencyObject element, DependencyPropertyChangedEventArgs args)
    {
        if (element is not ScrollViewer viewer)
            return;

        if (args.NewValue is true)
        {
            viewer.ScrollChanged += RememberEnd;
            viewer.PreviewMouseWheel += OnWheel;
        }
        else
        {
            viewer.ScrollChanged -= RememberEnd;
            viewer.PreviewMouseWheel -= OnWheel;
        }
    }

    private static void RememberEnd(object sender, ScrollChangedEventArgs args)
    {
        if (sender is not ScrollViewer viewer || viewer.GetValue(MovingProperty) is true)
            return;

        var pinned = viewer.GetValue(AtEndProperty) is true;
        if (pinned && args.ExtentHeightChange > 0)
        {
            ScrollToEnd(viewer);
            return;
        }

        viewer.SetValue(AtEndProperty, ShouldFollow(viewer.VerticalOffset, viewer.ViewportHeight, viewer.ExtentHeight));
    }

    private static void OnVersionChanged(DependencyObject element, DependencyPropertyChangedEventArgs args)
    {
        if (element is not ScrollViewer viewer || viewer.GetValue(AtEndProperty) is not true)
            return;

        viewer.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (viewer.GetValue(AtEndProperty) is true)
                ScrollToEnd(viewer);
        });
    }

    private static void OnWheel(object sender, MouseWheelEventArgs args)
    {
        if (sender is not ScrollViewer viewer || viewer.ScrollableHeight <= 0)
            return;

        var next = viewer.VerticalOffset - args.Delta / 3.0;
        if (next < 0)
            next = 0;
        if (next > viewer.ScrollableHeight)
            next = viewer.ScrollableHeight;
        if (Math.Abs(next - viewer.VerticalOffset) < 0.5)
            return;

        viewer.SetValue(
            AtEndProperty,
            ShouldFollow(next, viewer.ViewportHeight, viewer.ExtentHeight));
        viewer.ScrollToVerticalOffset(next);
        viewer.UpdateLayout();
        args.Handled = true;
    }

    private static void ScrollToEnd(ScrollViewer viewer)
    {
        viewer.SetValue(MovingProperty, true);
        viewer.ScrollToBottom();
        viewer.SetValue(MovingProperty, false);
        viewer.SetValue(AtEndProperty, true);
    }
}
