namespace CoolCurve;

// Five user points expanded to the EC's own 16-zone table, so the EC keeps following temperature even if this app dies.
static class FanCurve
{
    public const int MaxSpeed = 200; // EC speed unit is half a percent

    public static readonly int[] Temps = [50, 60, 70, 80, 90];
    // Lowest percent accepted per point. Above the last point the table always asks for full speed.
    public static readonly int[] Floors = [25, 25, 35, 50, 70];
    static readonly int[] Default = [30, 40, 55, 75, 100];

    // Settings come from an editable file: wrong length falls back, low or falling values are lifted.
    public static int[] Normalize(int[]? points)
    {
        if (points?.Length != Temps.Length) return [.. Default];
        var result = new int[Temps.Length];
        for (var i = 0; i < result.Length; i++)
            result[i] = Math.Clamp(Math.Max(points[i], i > 0 ? result[i - 1] : 0), Floors[i], 100);
        return result;
    }

    // Moving one point drags its neighbours along, so the curve never falls as it gets hotter.
    public static int[] With(int[] points, int index, int percent)
    {
        var value = Math.Clamp(percent, Floors[index], 100);
        return Normalize([.. points.Select((p, i) => i < index ? Math.Min(p, value) : i == index ? value : p)]);
    }

    // Percent wanted at a temperature, straight lines between the points; the same shape Table gives the EC.
    public static int At(int[] points, double temp)
    {
        points = Normalize(points);
        if (temp > Temps[^1]) return 100;
        if (temp <= Temps[0]) return points[0];
        var i = (int)((temp - Temps[0]) / 10);
        if (i == Temps.Length - 1) return points[^1];
        return (int)Math.Ceiling(points[i] + (points[i + 1] - points[i]) * (temp - Temps[i]) / 10);
    }

    // Zones: 0-50, eight 5° steps up to 90, 90-115 at full speed, then unreachable one-degree fillers.
    public static (byte Start, byte End, byte Speed)[] Table(int[] points)
    {
        points = Normalize(points);
        var zones = new (byte, byte, byte)[16];
        for (var i = 0; i < zones.Length; i++)
            zones[i] = i switch
            {
                0 => (0, 50, (byte)(points[0] * 2)),
                <= 8 => ((byte)(45 + 5 * i), (byte)(50 + 5 * i), (byte)(points[i / 2] + points[(i + 1) / 2])),
                9 => (90, 115, MaxSpeed),
                _ => ((byte)(105 + i), (byte)(106 + i), MaxSpeed),
            };
        return zones;
    }

    // EC layout: end temps, start temps, speeds; the same curve for the CPU and the GPU table.
    public static byte[] Bytes(int[] points)
    {
        var zones = Table(points);
        byte[] table = [.. zones.Select(z => z.End), .. zones.Select(z => z.Start), .. zones.Select(z => z.Speed)];
        return [.. table, .. table];
    }
}

// Watches one fan. From 92° the table asks for full speed and the fan ramps up slowly, so "failing" means
// hot, below full speed and no real gain for five samples (ten seconds).
sealed class CurveGuard
{
    int _peak, _count;

    public bool Failing(int temp, int duty)
    {
        if (temp < 92 || duty >= FanCurve.MaxSpeed * 9 / 10)
        {
            (_peak, _count) = (0, 0);
            return false;
        }
        if (duty > _peak + 3) (_peak, _count) = (duty, 0);
        else _count++;
        return _count >= 5;
    }
}
