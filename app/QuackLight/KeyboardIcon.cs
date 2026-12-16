using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace QuackLight;

/// <summary>The keyboard outline used in the popup header and as the tray icon.</summary>
public static class KeyboardIcon
{
    static readonly Color Accent = Color.FromRgb(0x8B, 0x5C, 0xF6);

    /// <summary>Vector drawing on a 40 x 28 canvas.</summary>
    public static DrawingImage Create()
    {
        var brush = new SolidColorBrush(Accent);
        var group = new DrawingGroup();
        using (var dc = group.Open())
        {
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 40, 28));       // fixes the canvas size
            dc.DrawRoundedRectangle(null, new Pen(brush, 2.6), new Rect(1.5, 1.5, 37, 25), 4.5, 4.5);
            foreach (double y in new[] { 6.6, 12.0 })
                for (int i = 0; i < 6; i++)
                    dc.DrawRectangle(brush, null, new Rect(6.0 + i * 4.95, y, 3.3, 3.3));
            dc.DrawRectangle(brush, null, new Rect(6.0, 17.6, 3.3, 3.3));
            dc.DrawRectangle(brush, null, new Rect(10.95, 17.6, 18.15, 3.3));
            dc.DrawRectangle(brush, null, new Rect(30.75, 17.6, 3.3, 3.3));
        }
        var image = new DrawingImage(group);
        image.Freeze();
        return image;
    }

    /// <summary>The same drawing as a Windows icon at the given pixel size.</summary>
    public static System.Drawing.Icon CreateIcon(int size)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            double h = size * 28.0 / 40.0;
            dc.DrawImage(Create(), new Rect(0, (size - h) / 2, size, h));
        }
        var bmp = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(visual);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bmp));
        using var ms = new MemoryStream();
        encoder.Save(ms);
        ms.Position = 0;
        using var gdi = new System.Drawing.Bitmap(ms);
        return System.Drawing.Icon.FromHandle(gdi.GetHicon());
    }
}
