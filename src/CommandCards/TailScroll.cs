using System.Windows;
using System.Windows.Controls;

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
            viewer.ScrollChanged += RememberEnd;
        else
            viewer.ScrollChanged -= RememberEnd;
    }

    private static void RememberEnd(object sender, ScrollChangedEventArgs args)
    {
        if (sender is not ScrollViewer viewer)
            return;

        viewer.SetValue(AtEndProperty, ShouldFollow(viewer.VerticalOffset, viewer.ViewportHeight, viewer.ExtentHeight));
    }

    private static void OnVersionChanged(DependencyObject element, DependencyPropertyChangedEventArgs args)
    {
        if (element is not ScrollViewer viewer || viewer.GetValue(AtEndProperty) is not true)
            return;

        viewer.Dispatcher.BeginInvoke(() =>
        {
            if (viewer.GetValue(AtEndProperty) is true)
                viewer.ScrollToBottom();
        });
    }
}
