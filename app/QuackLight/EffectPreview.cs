using System.Windows;
using System.Windows.Media;

namespace QuackLight;

/// <summary>Small still pictures that hint at what each effect looks like, in the chosen colour.</summary>
public static class EffectPreview
{
    static readonly Color Dark = Color.FromRgb(0x11, 0x13, 0x1D);

    public static Brush Create(Effect effect, double hue, double sat)
    {
        Color c = ColorWheel.FromHsv(hue, sat, 1);
        Color shifted = ColorWheel.FromHsv(hue + 70, sat, 1);
        Brush brush = (effect.Look != 0 ? effect.Look : effect.Id) switch
        {
            1 => new SolidColorBrush(c),
            30 => Dots(40, i => i % 3 == 0 ? c : ColorWheel.FromHsv(hue + 40 + i * 23, Math.Max(sat, 0.6), 1)),
            31 => Dots(40, i => Mix(ColorWheel.FromHsv(i * 67, 0.9, 1), Dark, 0.5)),
            32 => Linear(0, [(Dark, 0.1), (Mix(Colors.Blue, Dark, 0.5), 0.35), (Colors.Magenta, 0.55), (Colors.Orange, 0.75), (Dark, 0.8)]),
            33 => Dots(40, i => Mix(ColorWheel.FromHsv(i * 67, 0.9, 1), Dark, i % 4 == 0 ? 0.8 : 0)),
            34 => Dots(40, i => ColorWheel.FromHsv(200 + i * 4, 0.9, 1)),
            35 => Dots(9, i => i % 4 == 0 ? Color.FromRgb(0xA5, 0xC3, 0xFF) : i % 4 == 1 ? Color.FromRgb(0xFF, 0xAF, 0x5F) : Colors.White),
            2 => Linear(0, [(c, 0), (c, 0.68), (shifted, 0.68), (shifted, 1)]),
            3 => Linear(90, [(c, 0), (shifted, 1)]),
            4 => Linear(0, [(c, 0), (shifted, 1)]),
            5 => Radial(0.5, 0.5, [(c, 0), (Mix(c, Dark, 0.85), 1)]),
            17 => Radial(0.5, 0.5, [(c, 0), (shifted, 1)]),
            6 => Linear(0, [(Mix(c, Colors.White, 0.85), 0), (c, 0.5), (Mix(c, Colors.White, 0.85), 1)]),
            7 or 27 => Linear(0, [(Dark, 0.05), (c, 0.5), (Dark, 0.95)]),
            28 => Linear(180, Rainbow()),
            29 => Linear(0, [(Dark, 0.12), (Mix(c, Dark, 0.6), 0.5), (c, 0.74), (Dark, 0.8)]),
            13 => Linear(25, [(c, 0), (Dark, 0.5), (ColorWheel.FromHsv(hue + 180, sat, 1), 1)]),
            8 => Linear(0, Rainbow(1, 0.3)),
            9 => Linear(0, Rainbow()),
            10 => Linear(90, Rainbow()),
            11 => Linear(35, Rainbow()),
            12 => Radial(0.5, 0.5, Rainbow()),
            14 => Radial(0.2, 0.5, Rainbow()),
            15 => Linear(-35, Rainbow(2)),
            26 => Linear(-35, [(Colors.Red, 0), (Dark, 0.12), (Colors.Yellow, 0.25), (Colors.Lime, 0.38), (Dark, 0.5), (Colors.Cyan, 0.62), (Colors.Blue, 0.75), (Dark, 0.88), (Colors.Magenta, 1)]),
            16 => Dots(11, i => ColorWheel.FromHsv(hue + (i % 4) * 45, Math.Max(sat, 0.5), 1)),
            18 => Dots(18, i => ColorWheel.FromHsv(i * 67, 1, 1)),
            20 => Radial(0.5, 0.5, [(c, 0), (c, 0.12), (Dark, 0.28)]),
            21 => Radial(0.5, 0.5, [(shifted, 0), (c, 0.2), (Dark, 0.4)]),
            22 => Radial(0.5, 0.5, [(c, 0), (Mix(c, Dark, 0.5), 0.45), (Dark, 0.9)]),
            19 => Radial(0.5, 0.5, [(Colors.Red, 0), (Colors.Yellow, 0.25), (Colors.Lime, 0.45), (Colors.Blue, 0.7), (Dark, 1)]),
            25 => Radial(0.5, 0.5, [(Dark, 0.3), (c, 0.48), (Dark, 0.68)]),
            23 => Radial(0.5, 0.5, [(Dark, 0.22), .. Rainbow(1, 1, 0.3, 0.62), (Dark, 0.72)]),
            24 => Radial(0.3, 0.45, [(Dark, 0.1), .. Rainbow(1, 1, 0.16, 0.4), (Dark, 0.46), (Dark, 0.56), .. Rainbow(1, 1, 0.62, 0.86), (Dark, 0.94)]),
            _ => new SolidColorBrush(Dark),
        };
        brush.Freeze();
        return brush;
    }

    static (Color, double)[] Rainbow(int repeats = 1, double span = 1, double from = 0, double to = 1)
    {
        const int steps = 12;
        var stops = new (Color, double)[steps + 1];
        for (int i = 0; i <= steps; i++)
            stops[i] = (ColorWheel.FromHsv(360.0 * repeats * span * i / steps, 1, 1), from + (to - from) * i / steps);
        return stops;
    }

    static LinearGradientBrush Linear(double angle, (Color color, double offset)[] stops)
    {
        var b = new LinearGradientBrush { StartPoint = new Point(0, 0.5), EndPoint = new Point(1, 0.5) };
        if (angle != 0) b.RelativeTransform = new RotateTransform(angle, 0.5, 0.5);
        foreach (var (color, offset) in stops) b.GradientStops.Add(new GradientStop(color, offset));
        return b;
    }

    static RadialGradientBrush Radial(double cx, double cy, (Color color, double offset)[] stops)
    {
        // the tile is wider than tall; a wide radius keeps rings roughly round
        var b = new RadialGradientBrush { Center = new Point(cx, cy), GradientOrigin = new Point(cx, cy), RadiusX = 0.42, RadiusY = 1.0 };
        foreach (var (color, offset) in stops) b.GradientStops.Add(new GradientStop(color, offset));
        return b;
    }

    static DrawingBrush Dots(int count, Func<int, Color> color)
    {
        const double w = 132, h = 56, key = 9;
        var rnd = new Random(7);
        var group = new DrawingGroup();
        using (var dc = group.Open())
        {
            dc.DrawRectangle(new SolidColorBrush(Dark), null, new Rect(0, 0, w, h));
            for (int i = 0; i < count; i++)
            {
                double x = Math.Floor(rnd.NextDouble() * (w - key) / 11) * 11 + 2, y = Math.Floor(rnd.NextDouble() * (h - key) / 11) * 11 + 2;
                dc.DrawRoundedRectangle(new SolidColorBrush(color(i)), null, new Rect(x, y, key, key), 2, 2);
            }
        }
        return new DrawingBrush(group) { Stretch = Stretch.Fill };
    }

    static Color Mix(Color a, Color b, double t) => Color.FromRgb(
        (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
}
