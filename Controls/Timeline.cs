using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Hype;

public sealed class Timeline : FrameworkElement
{
    readonly List<(double Time, double? Value)> points = [];
    public int SpanSeconds { get; private set; } = 60;
    public int MaxGap { get; set; } = 4;
    public Brush Accent { get; set; } = Brushes.OrangeRed;
    public string Summary { get; private set; } = "";
    Point? cursor;

    public void Update(IEnumerable<(double Time, double? Value)> series, int seconds)
    {
        SpanSeconds = seconds;
        points.Clear();
        points.AddRange(series);
        if (points.Count > 0)
        {
            double cutoff = points[^1].Time - seconds;
            points.RemoveAll(p => p.Time < cutoff);
        }
        int count = 0;
        double total = 0, peak = 0;
        foreach (var point in points)
        {
            if (point.Value is not double value) continue;
            count++;
            total += value;
            peak = Math.Max(peak, value);
        }
        Summary = count == 0 ? "Menunggu data" :
            $"Rata-rata  {total / count:F0}%       Puncak  {peak:F0}%";
        InvalidateVisual();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        cursor = e.GetPosition(this);
        InvalidateVisual();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        cursor = null;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth - 46, h = ActualHeight - 40;
        if (w < 90 || h < 20) return;
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        var grey = new SolidColorBrush(Color.FromRgb(159, 163, 168));
        var line = new Pen(new SolidColorBrush(Color.FromRgb(55, 57, 60)), 1);
        void Label(string text, double x, double y, double anchor = 0, Brush? ink = null)
        {
            var ft = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface("Consolas"), 12, ink ?? grey, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(ft, new Point(x - anchor * ft.Width, y));
        }
        for (int i = 0; i <= 4; i++)
        {
            double y = 10 + i * h / 4;
            dc.DrawLine(line, new(4, y), new(w + 4, y));
            Label($"{100 - i * 25}%", ActualWidth, y - 7, 1);
            int age = SpanSeconds * (4 - i) / 4;
            Label(age == 0 ? "Terbaru" : $"-{age} dtk", 4 + w * i / 4, h + 23, i == 0 ? 0 : i == 4 ? 1 : .5);
        }
        if (points.Count == 0) return;
        var color = ((SolidColorBrush)Accent).Color;
        var fade = new LinearGradientBrush(Color.FromArgb(66, color.R, color.G, color.B),
            Color.FromArgb(0, color.R, color.G, color.B), 90);
        var pen = new Pen(Accent, 2) { LineJoin = PenLineJoin.Round };
        var segment = new List<Point>();
        void Finish()
        {
            if (segment.Count == 0) return;
            var area = new StreamGeometry();
            using (var g = area.Open())
            {
                g.BeginFigure(new Point(segment[0].X, h + 10), true, true);
                g.PolyLineTo(segment, true, false);
                g.LineTo(new Point(segment[^1].X, h + 10), true, false);
            }
            var path = new StreamGeometry();
            using (var g = path.Open())
            {
                g.BeginFigure(segment[0], false, false);
                g.PolyLineTo(segment.Skip(1).ToArray(), true, false);
            }
            dc.DrawGeometry(fade, null, area);
            dc.DrawGeometry(null, pen, path);
            dc.DrawEllipse(Accent, null, segment[^1], 3.5, 3.5);
            segment.Clear();
        }
        double last = double.NegativeInfinity;
        (Point P, double Value, double Age)? nearest = null;
        foreach (var (time, value) in points)
        {
            if (time - last > MaxGap || value == null) Finish();
            if (value is not double v) continue;
            double age = points[^1].Time - time;
            var p = new Point(4 + w * (1 - age / SpanSeconds), 10 + h * (1 - v / 100));
            segment.Add(p);
            last = time;
            if (cursor is Point c && (nearest == null || Math.Abs(c.X - p.X) < Math.Abs(c.X - nearest.Value.P.X)))
                nearest = (p, v, age);
        }
        Finish();
        if (nearest is { } n && cursor is Point m && Math.Abs(m.X - n.P.X) < Math.Max(12, w * MaxGap / SpanSeconds))
        {
            dc.DrawLine(new Pen(grey, 1), new(n.P.X, 10), new(n.P.X, h + 10));
            dc.DrawEllipse(Accent, new Pen(Brushes.White, 1.5), n.P, 4, 4);
            double x = Math.Clamp(n.P.X - 54, 0, w - 88), y = n.P.Y > 55 ? n.P.Y - 38 : n.P.Y + 9;
            dc.DrawRoundedRectangle(Brushes.WhiteSmoke, null, new Rect(x, y, 108, 26), 4, 4);
            Label($"{n.Value:F0}%   -{n.Age:F0} dtk", x + 54, y + 6, .5, Brushes.Black);
        }
    }
}
