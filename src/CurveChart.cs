using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace CoolCurve;

// The fan curve as an editable chart: drag a point, or use the arrow keys.
sealed class CurveChart : FrameworkElement
{
    const double Left = 44, Right = 16, Top = 14, Bottom = 30, MinTemp = 40, MaxTemp = 100;
    static readonly Typeface Face = new("Segoe UI");
    static readonly Brush Accent = Theme.Accent, Muted = Theme.Muted, Hot = Theme.Hot;
    static readonly Pen Grid = Theme.Pen(Theme.Line, 1);

    int[] _points = FanCurve.Normalize(null);
    int _selected;
    bool _dragging, _active;
    int? _temp, _percent;
    int _hover = -1;

    public event Action<int[]>? Edited;

    public CurveChart()
    {
        Focusable = true;
        FocusVisualStyle = null;
        Cursor = Cursors.SizeNS;
        System.Windows.Automation.AutomationProperties.SetName(this, L.T("Fan eğrisi", "Fan curve"));
        System.Windows.Automation.AutomationProperties.SetHelpText(this,
            L.T("Sol ve sağ ok nokta seçer, yukarı ve aşağı ok hızı değiştirir.", "Left and right pick a point, up and down change its speed."));
    }

    public void Show(int[] points, bool active)
    {
        if (!_dragging) _points = points;
        _active = active;
        InvalidateVisual();
    }

    // Where the machine is right now: the CPU temperature and what the first fan really does.
    public void ShowNow(int temp, int? percent)
    {
        (_temp, _percent) = (temp, percent);
        InvalidateVisual();
    }

    double X(double temp) => Left + (Math.Clamp(temp, MinTemp, MaxTemp) - MinTemp) / (MaxTemp - MinTemp) * (ActualWidth - Left - Right);
    double Y(double percent) => Top + (100 - percent) / 100 * (ActualHeight - Top - Bottom);

    void Text(DrawingContext dc, string text, double x, double y, Brush brush, bool rightAlign = false, bool center = false)
    {
        var t = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, 12, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.DrawText(t, new(x - (rightAlign ? t.Width : center ? t.Width / 2 : 0), y - t.Height / 2));
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.Transparent, null, new(RenderSize)); // hit area
        for (var p = 0; p <= 100; p += 25)
        {
            dc.DrawLine(Grid, new(Left, Y(p)), new(ActualWidth - Right, Y(p)));
            Text(dc, L.Percent(p), Left - 10, Y(p), Muted, rightAlign: true);
        }
        for (var t = 40; t <= 100; t += 10) Text(dc, $"{t}°", X(t), ActualHeight - 10, Muted, center: true);

        var line = new StreamGeometry();
        using (var g = line.Open())
        {
            g.BeginFigure(new(X(MinTemp), Y(_points[0])), false, false);
            for (var i = 0; i < _points.Length; i++) g.LineTo(new(X(FanCurve.Temps[i]), Y(_points[i])), true, true);
            g.LineTo(new(X(FanCurve.Temps[^1]), Y(100)), true, true);
            g.LineTo(new(X(MaxTemp), Y(100)), true, true);
        }
        var brush = _active ? Accent : Muted;
        var area = new StreamGeometry();
        using (var g = area.Open())
        {
            g.BeginFigure(new(X(MinTemp), Y(0)), true, true);
            g.LineTo(new(X(MinTemp), Y(_points[0])), false, false);
            for (var i = 0; i < _points.Length; i++) g.LineTo(new(X(FanCurve.Temps[i]), Y(_points[i])), false, false);
            g.LineTo(new(X(FanCurve.Temps[^1]), Y(100)), false, false);
            g.LineTo(new(X(MaxTemp), Y(100)), false, false);
            g.LineTo(new(X(MaxTemp), Y(0)), false, false);
        }
        dc.PushOpacity(_active ? 0.12 : 0.06);
        dc.DrawGeometry(brush, null, area);
        dc.Pop();
        dc.DrawGeometry(null, Theme.Pen(brush, 2.5), line);

        if (_temp is { } now)
        {
            var hot = now >= 90 ? Hot : Theme.Text;
            dc.PushOpacity(0.5);
            dc.DrawLine(Theme.Pen(hot, 1), new(X(now), Top), new(X(now), ActualHeight - Bottom));
            dc.Pop();
            var at = new Point(X(now), Y(_percent ?? 0));
            if (_percent != null) dc.DrawEllipse(hot, Theme.Pen(Theme.Surface, 3), at, 7, 7);
            var flip = at.X > ActualWidth - 150;
            Text(dc, L.T($"Şu an {now}°", $"Now {now}°") + (_percent is { } p ? $", {L.Percent(p)}" : ""), at.X + (flip ? -10 : 10), ActualHeight - Bottom - 12, hot, rightAlign: flip);
        }
        for (var i = 0; i < _points.Length; i++)
        {
            var c = new Point(X(FanCurve.Temps[i]), Y(_points[i]));
            var selected = i == _hover || i == _selected && (IsKeyboardFocused || _dragging);
            dc.DrawEllipse(selected ? brush : Theme.Surface, Theme.Pen(brush, 2.5), c, selected ? 8 : 6, selected ? 8 : 6);
            if (selected) Text(dc, L.Percent(_points[i]), c.X, c.Y + (_points[i] > 85 ? 22 : -22), Theme.Text, center: true);
        }
    }

    int Nearest(double x) => Enumerable.Range(0, _points.Length).MinBy(i => Math.Abs(X(FanCurve.Temps[i]) - x));

    void Move(int percent)
    {
        var next = FanCurve.With(_points, _selected, percent);
        if (next.SequenceEqual(_points)) return;
        _points = next;
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        Focus();
        if (CaptureMouse()) Pick(e.GetPosition(this));
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var at = e.GetPosition(this);
        if (_dragging) Drag(at);
        Hover(_dragging ? -1 : Nearest(at.X));
    }

    protected override void OnMouseLeave(MouseEventArgs e) => Hover(-1);

    void Hover(int index)
    {
        if (_hover == index) return;
        _hover = index;
        InvalidateVisual();
    }

    public void Pick(Point at)
    {
        _selected = Nearest(at.X);
        _dragging = true;
        Drag(at);
    }

    public void Drag(Point at)
    {
        var y = (at.Y - Top) / (ActualHeight - Top - Bottom);
        Move((int)Math.Round((1 - y) * 20) * 5);
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) => ReleaseMouseCapture();

    protected override void OnLostMouseCapture(MouseEventArgs e) => Release();

    public void Release()
    {
        if (!_dragging) return;
        _dragging = false;
        Edited?.Invoke(_points);
        InvalidateVisual();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Left: _selected = Math.Max(0, _selected - 1); break;
            case Key.Right: _selected = Math.Min(_points.Length - 1, _selected + 1); break;
            case Key.Up or Key.Down:
                Move(_points[_selected] + (e.Key == Key.Up ? 5 : -5));
                Edited?.Invoke(_points);
                break;
            default: return;
        }
        e.Handled = true;
        InvalidateVisual();
    }

    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e) => InvalidateVisual();
    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e) => InvalidateVisual();
}
