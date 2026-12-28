using System.Windows.Media;

namespace CoolCurve;

static class Theme
{
    public static readonly Brush Bg = Make("#141414"), Surface = Make("#1C1C1C"), Raised = Make("#2A2A2A"), Line = Make("#303030"),
        Text = Make("#F2F2EE"), Muted = Make("#9C9C96"), Accent = Make("#B6FF00"), Hot = Make("#FF6B5E");

    static Brush Make(string hex)
    {
        var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        b.Freeze();
        return b;
    }

    public static Pen Pen(Brush brush, double width)
    {
        var p = new Pen(brush, width) { LineJoin = PenLineJoin.Round };
        p.Freeze();
        return p;
    }
}
