namespace CoolCurve;

enum Choice { Auto, Quiet, Balanced, Cool, Max, Custom }

// What the user picks. The engine only knows a mode and a curve.
static class Choices
{
    public static readonly Choice[] All = [Choice.Auto, Choice.Quiet, Choice.Balanced, Choice.Cool, Choice.Max, Choice.Custom];

    public static int[]? Preset(Choice c) => c switch
    {
        Choice.Quiet => [25, 30, 40, 60, 85],
        Choice.Balanced => [30, 40, 55, 75, 100],
        Choice.Cool => [45, 55, 70, 90, 100],
        _ => null,
    };

    public static Choice Of(FanMode mode, int[] points) => mode switch
    {
        FanMode.Auto => Choice.Auto,
        FanMode.Max => Choice.Max,
        _ => All.FirstOrDefault(c => Preset(c) is { } p && p.SequenceEqual(points), Choice.Custom),
    };

    public static string Name(Choice c) => c switch
    {
        Choice.Auto => L.T("Otomatik", "Automatic"),
        Choice.Quiet => L.T("Sessiz", "Quiet"),
        Choice.Balanced => L.T("Dengeli", "Balanced"),
        Choice.Cool => L.T("Serin", "Cool"),
        Choice.Max => L.T("Tam hız", "Full speed"),
        _ => L.T("Özel", "Custom"),
    };

    public static string Explain(Choice c) => c switch
    {
        Choice.Auto => L.T("Fanları laptop kendisi yönetiyor.", "The laptop runs its own fans."),
        Choice.Quiet => L.T("Fanlar geç hızlanır. Laptop biraz daha sıcak çalışır.", "The fans speed up late. The laptop runs a little warmer."),
        Choice.Balanced => L.T("Ses ve sıcaklık arasında orta yol.", "A middle way between noise and heat."),
        Choice.Cool => L.T("Fanlar erken hızlanır. Daha serin ama daha sesli.", "The fans speed up early. Cooler but louder."),
        Choice.Max => L.T("Fanlar sürekli tam hızda.", "The fans always run at full speed."),
        _ => L.T("Senin eğrin. Noktaları sürükleyerek değiştir.", "Your own curve. Drag the points to change it."),
    };
}
