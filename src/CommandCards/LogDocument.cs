using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace CommandCards;

internal static class LogDocument
{
    public static readonly DependencyProperty LinesProperty = DependencyProperty.RegisterAttached(
        "Lines",
        typeof(object),
        typeof(LogDocument),
        new PropertyMetadata(null, OnLinesChanged));

    public static readonly DependencyProperty VersionProperty = DependencyProperty.RegisterAttached(
        "Version",
        typeof(int),
        typeof(LogDocument),
        new PropertyMetadata(0, OnVersionChanged));

    private static readonly DependencyProperty HookProperty = DependencyProperty.RegisterAttached(
        "Hook",
        typeof(NotifyCollectionChangedEventHandler),
        typeof(LogDocument),
        new PropertyMetadata(null));

    public static object? GetLines(DependencyObject element) => element.GetValue(LinesProperty);

    public static void SetLines(DependencyObject element, object? value) => element.SetValue(LinesProperty, value);

    public static int GetVersion(DependencyObject element) => (int)element.GetValue(VersionProperty);

    public static void SetVersion(DependencyObject element, int value) => element.SetValue(VersionProperty, value);

    private static void OnLinesChanged(DependencyObject element, DependencyPropertyChangedEventArgs args)
    {
        if (element is not RichTextBox box)
            return;

        if (box.GetValue(HookProperty) is NotifyCollectionChangedEventHandler previous
            && args.OldValue is INotifyCollectionChanged oldSource)
        {
            oldSource.CollectionChanged -= previous;
            box.ClearValue(HookProperty);
        }

        Rebuild(box);
        if (args.NewValue is not INotifyCollectionChanged source)
            return;

        NotifyCollectionChangedEventHandler hook = (_, change) => Apply(box, change);
        source.CollectionChanged += hook;
        box.SetValue(HookProperty, hook);
        box.SizeChanged -= FitOnResize;
        box.SizeChanged += FitOnResize;
    }

    private static void OnVersionChanged(DependencyObject element, DependencyPropertyChangedEventArgs args)
    {
        if (element is RichTextBox box)
            AttachScroll(box);
    }

    private static void Apply(RichTextBox box, NotifyCollectionChangedEventArgs change)
    {
        switch (change.Action)
        {
            case NotifyCollectionChangedAction.Add when change.NewItems is not null:
                foreach (var item in change.NewItems)
                {
                    if (item is LogLine line)
                        box.Document.Blocks.Add(ParagraphOf(line, box));
                }

                break;
            case NotifyCollectionChangedAction.Remove when change.OldItems is not null:
                for (var i = 0; i < change.OldItems.Count && box.Document.Blocks.FirstBlock is { } block; i++)
                    box.Document.Blocks.Remove(block);
                break;
            default:
                Rebuild(box);
                break;
        }

        Fit(box);
        AttachScroll(box);
    }

    private static void Rebuild(RichTextBox box)
    {
        var document = NewDocument(box);
        if (box.GetValue(LinesProperty) is System.Collections.IEnumerable lines)
        {
            foreach (var item in lines)
            {
                if (item is LogLine line)
                    document.Blocks.Add(ParagraphOf(line, box));
            }
        }

        box.Document = document;
        Fit(box);
        AttachScroll(box);
    }

    private static FlowDocument NewDocument(RichTextBox box) => new()
    {
        PagePadding = new Thickness(0),
        FontFamily = box.FontFamily,
        FontSize = box.FontSize,
        Foreground = Brushes.White,
        Background = Brushes.Transparent,
        TextAlignment = TextAlignment.Left
    };

    private static Paragraph ParagraphOf(LogLine line, RichTextBox box)
    {
        var paragraph = new Paragraph { Margin = new Thickness(0, 0, 0, 2) };
        var accent = box.TryFindResource("Accent") as Brush ?? Brushes.DeepSkyBlue;
        if (line.Pieces.Count == 0)
        {
            paragraph.Inlines.Add(new Run(""));
            return paragraph;
        }

        foreach (var piece in line.Pieces)
        {
            var run = new Run(piece.Text) { Tag = piece, Foreground = Brushes.White };
            if (piece.IsMatch)
            {
                run.Foreground = accent;
                run.TextDecorations = TextDecorations.Underline;
                run.Cursor = Cursors.Hand;
            }

            paragraph.Inlines.Add(run);
        }

        return paragraph;
    }

    private static void FitOnResize(object sender, SizeChangedEventArgs args)
    {
        if (sender is RichTextBox box)
            Fit(box);
    }

    private static void Fit(RichTextBox box)
    {
        if (box.ActualWidth > 16)
            box.Document.PageWidth = box.ActualWidth - 8;
    }

    private static void AttachScroll(RichTextBox box)
    {
        box.ApplyTemplate();
        if (box.Template?.FindName("PART_ContentHost", box) is not ScrollViewer viewer)
        {
            box.Loaded -= AttachWhenLoaded;
            box.Loaded += AttachWhenLoaded;
            return;
        }

        TailScroll.SetFollow(viewer, true);
        var version = GetVersion(box);
        if (TailScroll.GetVersion(viewer) != version)
            TailScroll.SetVersion(viewer, version);
    }

    private static void AttachWhenLoaded(object sender, RoutedEventArgs args)
    {
        if (sender is RichTextBox box)
        {
            box.Loaded -= AttachWhenLoaded;
            AttachScroll(box);
        }
    }
}
