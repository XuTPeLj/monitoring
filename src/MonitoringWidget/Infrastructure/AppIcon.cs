using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MonitoringWidget.Infrastructure;

public static class AppIcon
{
    private static readonly Icon SharedIcon = CreateIcon();

    public static Icon TrayIcon => SharedIcon;

    public static ImageSource WindowIcon { get; } = CreateWindowIcon();

    private static Icon CreateIcon()
    {
        using var bitmap = Draw();
        var handle = bitmap.GetHicon();
        try
        {
            using var icon = Icon.FromHandle(handle);
            return (Icon)icon.Clone();
        }
        finally
        {
            DestroyIcon(handle);
        }
    }

    private static ImageSource CreateWindowIcon()
    {
        using var bitmap = Draw();
        using var stream = new MemoryStream();
        bitmap.Save(stream, ImageFormat.Png);
        stream.Position = 0;

        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = stream;
        image.EndInit();
        image.Freeze();
        return image;
    }

    private static Bitmap Draw()
    {
        var bitmap = new Bitmap(32, 32);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.Clear(System.Drawing.Color.FromArgb(14, 20, 27));
        using var pen = new System.Drawing.Pen(System.Drawing.Color.FromArgb(62, 198, 255), 2.2f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };
        graphics.DrawLines(pen, new[]
        {
            new System.Drawing.Point(5, 22),
            new System.Drawing.Point(11, 16),
            new System.Drawing.Point(16, 19),
            new System.Drawing.Point(22, 9),
            new System.Drawing.Point(28, 12)
        });
        using var brush = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(61, 220, 151));
        graphics.FillEllipse(brush, 22, 3, 7, 7);
        return bitmap;
    }

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool DestroyIcon(IntPtr handle);
}
