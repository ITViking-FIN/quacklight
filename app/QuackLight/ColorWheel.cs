using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace QuackLight;

/// <summary>
/// Round hue/saturation picker: hue around the rim, white at the centre.
/// Hue is in degrees (0-360), saturation 0-1.
/// </summary>
public sealed class ColorWheel : FrameworkElement
{
    // Where red sits on the wheel, in degrees counter-clockwise from "3 o'clock" (as in the design mock-up).
    const double RedAngle = 75;
    const double WellPadding = 12;

    double _hue, _sat = 1;
    BitmapSource? _bitmap;
    int _bitmapSize;

    public event EventHandler? ColorChanged;

    public double Hue => _hue;
    public double Saturation => _sat;

    public void SetColor(double hue, double saturation)
    {
        _hue = ((hue % 360) + 360) % 360;
        _sat = Compat.Clamp(saturation, 0, 1);
        InvalidateVisual();
    }

    public static Color FromHsv(double h, double s, double v)
    {
        h = ((h % 360) + 360) % 360;
        double c = v * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = v - c;
        var (r, g, b) = ((int)(h / 60)) switch
        {
            0 => (c, x, 0d),
            1 => (x, c, 0d),
            2 => (0d, c, x),
            3 => (0d, x, c),
            4 => (x, 0d, c),
            _ => (c, 0d, x),
        };
        return Color.FromRgb((byte)Math.Round((r + m) * 255), (byte)Math.Round((g + m) * 255), (byte)Math.Round((b + m) * 255));
    }

    double Radius => Math.Max(0, Math.Min(ActualWidth, ActualHeight) / 2 - WellPadding);
    Point Center => new(ActualWidth / 2, ActualHeight / 2);

    protected override void OnRender(DrawingContext dc)
    {
        double r = Radius;
        if (r <= 0) return;
        var c = Center;

        // recessed well behind the wheel
        dc.DrawEllipse((Brush)FindResource("Well"), new Pen((Brush)FindResource("PanelBorder"), 1), c, r + WellPadding - 1, r + WellPadding - 1);

        double scale = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        int size = Math.Max(2, (int)Math.Ceiling(r * 2 * scale));
        if (_bitmap is null || _bitmapSize != size)
        {
            _bitmap = Render(size);
            _bitmapSize = size;
        }
        dc.DrawImage(_bitmap, new Rect(c.X - r, c.Y - r, r * 2, r * 2));

        // handle: white ring filled with the picked colour
        double a = (_hue + RedAngle) * Math.PI / 180;
        var p = new Point(c.X + Math.Cos(a) * r * _sat, c.Y - Math.Sin(a) * r * _sat);
        dc.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(90, 0, 0, 0)), 5), p, 13, 13);
        dc.DrawEllipse(new SolidColorBrush(FromHsv(_hue, _sat, 1)), new Pen(Brushes.White, 3), p, 12, 12);
    }

    static BitmapSource Render(int size)
    {
        var px = new byte[size * size * 4];
        double half = size / 2.0, radius = half - 1;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                double dx = x + 0.5 - half, dy = y + 0.5 - half;
                double dist = Math.Sqrt(dx * dx + dy * dy);
                double alpha = Compat.Clamp(radius - dist + 0.5, 0, 1);      // soft edge
                if (alpha <= 0) continue;
                double hue = Math.Atan2(-dy, dx) * 180 / Math.PI - RedAngle;
                var col = FromHsv(hue, Math.Min(1, dist / radius), 1);
                int i = (y * size + x) * 4;                                 // premultiplied BGRA
                px[i] = (byte)(col.B * alpha);
                px[i + 1] = (byte)(col.G * alpha);
                px[i + 2] = (byte)(col.R * alpha);
                px[i + 3] = (byte)(255 * alpha);
            }
        }
        var bmp = BitmapSource.Create(size, size, 96, 96, PixelFormats.Pbgra32, null, px, size * 4);
        bmp.Freeze();
        return bmp;
    }

    void Pick(Point p)
    {
        var c = Center;
        double dx = p.X - c.X, dy = c.Y - p.Y, r = Radius;
        if (r <= 0) return;
        _hue = ((Math.Atan2(dy, dx) * 180 / Math.PI - RedAngle) % 360 + 360) % 360;
        _sat = Math.Min(1, Math.Sqrt(dx * dx + dy * dy) / r);
        InvalidateVisual();
        ColorChanged?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        var p = e.GetPosition(this);
        var c = Center;
        if ((p - c).Length > Radius + WellPadding) return;
        CaptureMouse();
        Pick(p);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (IsMouseCaptured) Pick(e.GetPosition(this));
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) => ReleaseMouseCapture();
}
