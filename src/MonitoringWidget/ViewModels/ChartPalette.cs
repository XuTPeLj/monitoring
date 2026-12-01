using SkiaSharp;

namespace MonitoringWidget.ViewModels;

public static class ChartPalette
{
    public static readonly SKColor Accent = SKColor.Parse("#3EC6FF");
    public static readonly SKColor Critical = SKColor.Parse("#FF5D73");
    public static readonly SKColor Stale = SKColor.Parse("#F0C14A");
    public static readonly SKColor Limit = SKColor.Parse("#F0C14A");
    public static readonly SKColor Label = SKColor.Parse("#8EA0B3");
    public static readonly SKColor Grid = SKColor.Parse("#243140");
    public static readonly SKColor TooltipText = SKColor.Parse("#F2F6FA");
    public static readonly SKColor TooltipBackground = SKColor.Parse("#1B2836");
}
