using System.Windows;
using System.Windows.Media;

namespace CoolCurve;

// The logo's fan, turning at a pace that follows the real fan speed.
sealed class Rotor : FrameworkElement
{
    // Same blade as assets/coolcurve.svg, on a 512 grid.
    static readonly Geometry Blade = Geometry.Parse("M 229.4 206.7 C 206 132 252 58 344 50 C 304 90 290 146 303.2 225.8 A 56 56 0 0 0 229.4 206.7 Z");
    double _angle;

    public int Percent { get; set; }

    // 25 steps a second. The top speed stays under half a blade per step, or it would seem to turn backwards.
    public void Step()
    {
        if (Percent <= 0) return;
        _angle = (_angle + 3 + Percent * 0.2) % 360;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var brush = Percent > 0 ? Theme.Accent : Theme.Muted;
        dc.PushTransform(new ScaleTransform(ActualWidth / 440, ActualHeight / 440));
        dc.PushTransform(new TranslateTransform(-36, -36));
        dc.PushTransform(new RotateTransform(_angle, 256, 256));
        for (var i = 0; i < 5; i++)
        {
            dc.PushTransform(new RotateTransform(72 * i, 256, 256));
            dc.DrawGeometry(brush, null, Blade);
            dc.Pop();
        }
        dc.DrawEllipse(brush, null, new(256, 256), 34, 34);
    }
}
