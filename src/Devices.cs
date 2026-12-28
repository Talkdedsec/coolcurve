using System.IO;
using System.Management;

namespace CoolCurve;

record FanReading(string Name, int Percent, int? Rpm);

record Reading(int Cpu, int? Gpu, IReadOnlyList<FanReading> Fans);

// All members are called from the engine thread only.
interface IFanDevice : IDisposable
{
    string Name { get; }
    Reading Read();
    void Auto();
    void Max();
    // Returns false when a newer request made this one stale.
    bool Curve(int[] points, Func<bool> stale);
    // Runs after every reading while the fans are ours. A returned text means: give the fans back, and why.
    string? Supervise(Reading reading, FanMode mode, int[] points);
    // After sleep the controller may have lost what was written.
    void Forget();
}

// Uniwill/Tongfang boards (Monster, XMG, Tuxedo and others). The curve lives in the controller itself.
sealed class UniwillDevice : IFanDevice
{
    readonly Ec _ec;
    Status? _last;
    CurveGuard _guard1 = new(), _guard2 = new();

    public string Name { get; }

    UniwillDevice(Ec ec, string name) => (_ec, Name) = (ec, name);

    public static UniwillDevice? Detect(string model)
    {
        var ec = new Ec();
        try
        {
            if (ec.CanFanCurve && ec.CanFanBoost && ec.ReadStatus().Cpu is > 10 and < 115) return new(ec, model);
        }
        catch (Exception e) when (e is ManagementException or IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException) { }
        ec.Dispose();
        return null;
    }

    public Reading Read()
    {
        var s = _last = _ec.ReadStatus();
        return new(s.Cpu, s.Gpu > 0 ? s.Gpu : null,
            [new("CPU", Math.Min(100, s.Duty1 / 2), s.Fan1), new("GPU", Math.Min(100, s.Duty2 / 2), s.Fan2)]);
    }

    public void Auto()
    {
        // Both are tried even if the first one fails.
        try { _ec.DisableCurve(); }
        finally { _ec.SetBit(Ec.FanBoostBit, false); }
    }

    public void Max()
    {
        _ec.DisableCurve();
        _ec.SetBit(Ec.FanBoostBit, true);
    }

    public bool Curve(int[] points, Func<bool> stale)
    {
        (_guard1, _guard2) = (new(), new());
        _ec.SetBit(Ec.FanBoostBit, false);
        return _ec.EnableCurve(points, stale);
    }

    public string? Supervise(Reading reading, FanMode mode, int[] points) =>
        mode == FanMode.Curve && _last is { } s && _guard1.Failing(s.Cpu, s.Duty1) | _guard2.Failing(s.Gpu, s.Duty2)
            ? L.T("Sıcaklık yüksek ama fan eğriye uymuyor.", "It is hot but the fan does not follow the curve.")
            : null;

    public void Forget() => _ec.ForgetTables();
    public void Dispose() => _ec.Dispose();
}

// Any laptop that has a profile. The controller knows no curve here, so this class sets the speed on every reading.
sealed class ProfileDevice(FanProfile profile, IEcPort port, Func<double> temperature) : IFanDevice
{
    const int CoolDown = 4; // degrees the CPU must drop before the fan slows
    const int StuckAfter = 90; // identical readings in a row, about three minutes

    readonly Dictionary<FanSpec, int> _original = [];
    bool _started;
    int _speed;
    double _lastTemp;
    int _same;

    public string Name => profile.Model;

    int ReadRaw(int register) => profile.Words
        ? port.Read((byte)register) | port.Read((byte)(register + 1)) << 8
        : port.Read((byte)register);

    void WriteRaw(int register, int value)
    {
        port.Write((byte)register, (byte)value);
        if (profile.Words) port.Write((byte)(register + 1), (byte)(value >> 8));
    }

    void Apply(int register, int value, WriteMode mode) => port.Write((byte)register, (byte)(mode switch
    {
        WriteMode.And => port.Read((byte)register) & value,
        WriteMode.Or => port.Read((byte)register) | value,
        _ => value,
    }));

    public Reading Read()
    {
        var temp = temperature();
        _same = temp == _lastTemp ? _same + 1 : 0;
        _lastTemp = temp;
        return new((int)Math.Round(temp), null, [.. profile.Fans.Select(f => new FanReading(f.Name, f.ToPercent(ReadRaw(f.ReadRegister)), null))]);
    }

    void Start()
    {
        if (_started) return;
        foreach (var f in profile.Fans) _original.TryAdd(f, ReadRaw(f.WriteRegister));
        _started = true; // before the first write, so a failure below is undone by Auto
        foreach (var w in profile.Writes.Where(w => !w.EverySpeedWrite)) Apply(w.Register, w.Value, w.Mode);
        _speed = 0;
    }

    void SetSpeed(int percent)
    {
        Start();
        foreach (var w in profile.Writes.Where(w => w.EverySpeedWrite)) Apply(w.Register, w.Value, w.Mode);
        foreach (var f in profile.Fans) WriteRaw(f.WriteRegister, f.ToRaw(percent));
        _speed = percent;
    }

    // Every register is tried even if another one fails.
    public void Auto()
    {
        Exception? error = null;
        void Try(Action action)
        {
            try { action(); }
            catch (Exception e) { error ??= e; }
        }
        foreach (var f in profile.Fans)
            if (f.ResetValue is { } value) Try(() => WriteRaw(f.WriteRegister, value));
            else if (_original.TryGetValue(f, out var before)) Try(() => WriteRaw(f.WriteRegister, before));
        foreach (var w in profile.Writes)
            if (w.ResetValue is { } value) Try(() => Apply(w.Register, value, w.ResetMode));
        if (error != null) throw new IOException(error.Message, error);
        _started = false;
        _original.Clear();
    }

    public void Max() => SetSpeed(100);

    public bool Curve(int[] points, Func<bool> stale)
    {
        SetSpeed(FanCurve.At(points, temperature()));
        return true;
    }

    public string? Supervise(Reading reading, FanMode mode, int[] points)
    {
        if (_same >= StuckAfter)
            return L.T("Sıcaklık okuması hiç değişmiyor, güvenilir değil.", "The temperature reading never changes, so it cannot be trusted.");
        SetSpeed(mode == FanMode.Max || reading.Cpu >= profile.CriticalTemp ? 100 : Next(points, reading.Cpu));
        return null;
    }

    // Speeds up at once, slows down only after a real drop, so the fan does not hunt.
    int Next(int[] points, int temp) =>
        Math.Max(FanCurve.At(points, temp), Math.Min(_speed, FanCurve.At(points, temp + CoolDown)));

    public void Forget() => _started = false;
    public void Dispose() => port.Dispose();
}

// Invented numbers for trying the interface without touching hardware.
sealed class DemoDevice : IFanDevice
{
    int _tick, _speed = 38;
    int? _target;
    public string Name => L.T("Deneme cihazı (donanıma dokunmaz)", "Demo device (no hardware)");

    public Reading Read()
    {
        var cpu = 68 + (int)Math.Round(9 * Math.Sin(_tick++ / 6.0));
        _speed += Math.Sign((_target ?? 38) - _speed) * Math.Min(8, Math.Abs((_target ?? 38) - _speed));
        return new(cpu, cpu - 11, [new("CPU", _speed, _speed * 52), new("GPU", Math.Max(0, _speed - 6), _speed * 48)]);
    }

    public void Auto() => _target = null;
    public void Max() => _target = 100;
    public bool Curve(int[] points, Func<bool> stale) => true;
    public string? Supervise(Reading r, FanMode mode, int[] points)
    {
        if (mode == FanMode.Curve) _target = FanCurve.At(points, r.Cpu);
        return null;
    }
    public void Forget() { }
    public void Dispose() { }
}

static class Machine
{
    // Hottest ACPI thermal zone. Works without a driver, but some laptops report a fixed value; ProfileDevice watches for that.
    public static double ThermalZone()
    {
        double max = 0;
        using var searcher = new ManagementObjectSearcher("SELECT HighPrecisionTemperature FROM Win32_PerfFormattedData_Counters_ThermalZoneInformation");
        using var results = searcher.Get();
        foreach (var o in results) max = Math.Max(max, Convert.ToDouble(o["HighPrecisionTemperature"]) / 10 - 273.15);
        return max is > 15 and < 115 ? max : throw new IOException(L.T("Bu laptopta sıcaklık okunamıyor.", "The temperature cannot be read on this laptop."));
    }

    public static string Model()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Vendor, Name FROM Win32_ComputerSystemProduct");
            using var results = searcher.Get();
            foreach (var o in results) return $"{o["Vendor"]} {o["Name"]}".Trim();
        }
        catch (ManagementException) { }
        return "?";
    }
}
