using System.Windows;
using System.Windows.Media;

namespace Hype;

// Project the keyboard and display onto two planes in a 450 × 200 drawing.
public sealed class LaptopArt : FrameworkElement
{
    protected override void OnRender(DrawingContext dc)
    {
        static SolidColorBrush Ink(string hex) => new((Color)ColorConverter.ConvertFromString("#" + hex));
        static Pen PenFor(string hex, double width = 1) => new(Ink(hex), width);
        static StreamGeometry Shape(params Point[] points)
        {
            var path = new StreamGeometry();
            using var g = path.Open();
            g.BeginFigure(points[0], true, true);
            g.PolyLineTo(points[1..], true, false);
            return path;
        }
        static Point Deck(double u, double v) => new(157 + 195 * u - 103 * v, 107 + 30 * u + 42 * v);
        static Point Panel(double u, double v) => new(157 + 195 * u + 21 * v, 107 + 30 * u - 103 * v);
        static Geometry RectOn(Func<double, double, Point> map, double x, double y, double w, double h) =>
            Shape(map(x, y), map(x + w, y), map(x + w, y + h), map(x, y + h));

        dc.PushTransform(new ScaleTransform(ActualWidth / 450, ActualHeight / 200));
        var dots = Ink("343538");
        for (int i = 0; i < 45; i++)
            for (int j = 0; j < 19; j++)
                dc.DrawEllipse(dots, null, new Point(5 + 10 * i, 10 + 10 * j), 0.75, 0.75);
        var guide = PenFor("424449", .65);
        foreach (var x in new[] { 35, 404 })
            foreach (var y in new[] { 30, 170 })
            {
                dc.DrawLine(guide, new(x - 4, y), new(x + 4, y));
                dc.DrawLine(guide, new(x, y - 4), new(x, y + 4));
            }
        dc.DrawGeometry(Ink("0B0C0E"), null, Shape(new(44, 157), new(258, 192), new(370, 143), new(159, 106)));
        var edge = PenFor("ACAFB2", .9);
        dc.DrawGeometry(Ink("37393C"), edge, Shape(new(54, 149), new(249, 179), new(352, 137), new(351, 141), new(249, 184), new(58, 154)));
        dc.DrawGeometry(new LinearGradientBrush(Ink("606266").Color, Ink("25262A").Color, 20), edge, RectOn(Deck, 0, 0, 1, 1));
        var keys = Ink("131417");
        var outline = PenFor("797A7E", .45);
        for (int row = 0; row < 6; row++)
        {
            int count = row == 0 ? 16 : 14;
            for (int i = 0; i < count; i++)
            {
                if (row == 5 && i > 3 && i < 10) continue;
                double step = .92 / count;
                dc.DrawGeometry(keys, outline, RectOn(Deck, .04 + i * step, .08 + row * .091,
                    step * (row == 5 && i == 3 ? 6.89 : .89), .076));
            }
        }
        dc.DrawGeometry(Ink("3D3F42"), outline, RectOn(Deck, .32, .662, .36, .29));
        dc.DrawLine(PenFor("16171A", 1.6), new(309, 157), new(319, 153));
        dc.DrawLine(PenFor("16171A", 1.6), new(327, 150), new(335, 147));
        dc.DrawGeometry(Ink("141416"), edge, RectOn(Panel, 0, 0, 1, 1));
        var screen = RectOn(Panel, .018, .054, .964, .914);
        dc.DrawGeometry(new LinearGradientBrush(Ink("311911").Color, Ink("100F10").Color, 120), null, screen);
        dc.PushClip(screen);
        for (int i = 0; i < 52; i++)
        {
            double t = i / 51d;
            var curve = new StreamGeometry();
            using (var g = curve.Open())
            {
                g.BeginFigure(Panel(0, .15 + t * .88), false, false);
                g.BezierTo(Panel(.26, .98 - t * .95), Panel(.49, -.29 + t * .5), Panel(.7, .46 + .33 * t), true, true);
                g.BezierTo(Panel(.84, .96 + .33 * t), Panel(.92, .82 - .62 * t), Panel(1, .76 - .9 * t), true, true);
            }
            dc.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromRgb(255, (byte)(69 + t * 94), (byte)(20 + t * 77))), .68), curve);
        }
        dc.Pop();
        dc.DrawEllipse(Ink("979797"), null, Panel(.5, .983), .9, .9);
        dc.Pop();
    }
}
