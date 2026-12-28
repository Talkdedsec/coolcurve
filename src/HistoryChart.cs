using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace CoolCurve;

// CPU and graphics temperature over the last five minutes.
sealed class HistoryChart : FrameworkElement
{
    const double Label = 30;
    static readonly Typeface Face = new("Segoe UI");
    IReadOnlyCollection<Reading> _readings = [];

    public void Show(IReadOnlyCollection<Reading> readings)
    {
        _readings = readings;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (_readings.Count < 2) return;
        var all = _readings.Select(r => r.Cpu).Concat(_readings.Select(r => r.Gpu).OfType<int>()).ToList();
        // Round limits, at least 20 degrees apart, so small wobbles do not look dramatic.
        var low = Math.Min(all.Min() / 10 * 10, 90);
        var high = Math.Max((all.Max() + 9) / 10 * 10, low + 20);
        double Y(int temp) => 8 + (double)(high - temp) / (high - low) * (ActualHeight - 16);
        double X(int i) => Label + (ActualWidth - Label) * (1 - (double)(_readings.Count - 1 - i) / (Host.HistoryLength - 1));

        foreach (var t in new[] { high, low })
        {
            dc.DrawLine(Theme.Pen(Theme.Line, 1), new(Label, Y(t)), new(ActualWidth, Y(t)));
            var text = new FormattedText($"{t}°", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, 12, Theme.Muted, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(text, new(0, Y(t) - text.Height / 2));
        }
        void Line(Func<Reading, int?> value, Brush brush)
        {
            Point? last = null;
            var pen = Theme.Pen(brush, 1.75);
            var i = 0;
            foreach (var r in _readings)
            {
                Point? next = value(r) is { } v ? new Point(X(i), Y(v)) : null;
                if (last is { } a && next is { } b) dc.DrawLine(pen, a, b);
                last = next;
                i++;
            }
        }
        Line(r => r.Gpu, Theme.Muted);
        Line(r => r.Cpu, Theme.Accent);
    }
}
