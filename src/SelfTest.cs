using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace CoolCurve;

// Checks that need no hardware. Results go to a file because a window program has no console.
static class SelfTest
{
    public static int Run(string report, string? profileFolder)
    {
        var lines = new List<string>();
        void Check(bool ok, string name) => lines.Add($"{(ok ? "ok  " : "FAIL")} {name}");
        void Part(string name, Action action)
        {
            try { action(); }
            catch (Exception e) { lines.Add($"FAIL {name}: {e}"); }
        }

        Part("curve", () => Curve(Check));
        Part("presets", () => Check(Choices.All.All(c => Choices.Preset(c) is not { } p || FanCurve.Normalize(p).SequenceEqual(p) && Choices.Of(FanMode.Curve, p) == c), "presets respect the limits"));
        Part("uniwill", () => Uniwill(Check));
        Part("profile", () => Profile(Check));
        Part("engine", () => EngineRules(Check));
        Part("window", () => Window(Check));
        if (profileFolder != null) Part("folder", () =>
        {
            var bad = new List<string>();
            var files = Directory.GetFiles(profileFolder, "*.xml");
            foreach (var f in files)
                try
                {
                    var p = FanProfile.Parse(File.ReadAllText(f));
                    if (FanProfile.Parse(p.ToJson()).ToJson() != p.ToJson()) bad.Add($"{Path.GetFileName(f)}: round trip");
                }
                catch (InvalidDataException e) { bad.Add($"{Path.GetFileName(f)}: {e.Message} {e.InnerException?.Message}"); }
            lines.Add($"info {files.Length - bad.Count}/{files.Length} profiles accepted");
            lines.AddRange(bad.Select(b => "info rejected " + b));
        });
        File.WriteAllLines(report, lines);
        return lines.Any(l => l.StartsWith("FAIL")) ? 1 : 0;
    }

    // Reads this machine without writing anything.
    public static int Probe(string report)
    {
        var lines = new List<string> { $"model: {Machine.Model()}" };
        try { lines.Add($"thermal zone: {Machine.ThermalZone():0.0}"); }
        catch (Exception e) { lines.Add($"thermal zone: {e.Message}"); }
        using (var device = UniwillDevice.Detect("uniwill"))
            lines.Add(device?.Read() is { } r ? $"uniwill: cpu {r.Cpu} gpu {r.Gpu} fans {string.Join(", ", r.Fans)}" : "uniwill: not available (or no admin rights)");
        try { using var ec = new PawnIoEc(Path.Combine(Settings.Dir, PawnIoEc.ModuleName)); lines.Add("pawnio: ok"); }
        catch (Exception e) { lines.Add($"pawnio: {e.Message}"); }
        File.WriteAllLines(report, lines);
        return 0;
    }

    static readonly int[] A = [30, 40, 55, 75, 100], B = [30, 40, 60, 75, 100];

    static bool Throws<T>(Action a) where T : Exception
    {
        try { a(); return false; }
        catch (T) { return true; }
    }

    static void Curve(Action<bool, string> check)
    {
        var zones = FanCurve.Table(A);
        check(zones[0] == (0, 50, 60) && zones[8] == (85, 90, 200) && zones[9] == (90, 115, 200), "curve zones");
        check(zones.Zip(zones.Skip(1)).All(z => z.First.End == z.Second.Start && z.First.Speed <= z.Second.Speed), "curve contiguous and rising");
        check(FanCurve.Normalize([0, 0, 0, 0, 0]).SequenceEqual(FanCurve.Floors) && FanCurve.Normalize([1]).Length == 5, "curve floors");
        check(FanCurve.With(A, 1, 80).SequenceEqual([30, 80, 80, 80, 100]), "curve neighbours");
        check(FanCurve.At(A, 20) == 30 && FanCurve.At(A, 50) == 30 && FanCurve.At(A, 65) == 48 && FanCurve.At(A, 90) == 100, "curve lookup");
        check(FanCurve.At([25, 25, 35, 50, 70], 90) == 70 && FanCurve.At([25, 25, 35, 50, 70], 91) == 100, "curve full speed above 90");
    }

    static void Uniwill(Action<bool, string> check)
    {
        var mem = new byte[0x10000];
        int failFrom = -1, failCount = 0, calls = 0;
        using var ec = new Ec(data =>
        {
            var n = calls++;
            if (failFrom >= 0 && n >= failFrom && n < failFrom + failCount) return 0xFEFEFEFE;
            var addr = (ushort)data;
            if ((data >> 40 & 1) == 0) mem[addr] = (byte)(data >> 16);
            return (uint)(mem[addr] | mem[addr + 1] << 8);
        });
        void Fail(int from, int count) => (failFrom, failCount) = (calls + from, count);
        bool Off() => mem[0x7C6] == 0 && mem[0x7C5] == 0 && (mem[0x741] & 1) == 0;
        bool Holds(int[] p) => mem.AsSpan(0xF00, 0x60).SequenceEqual(FanCurve.Bytes(p)) && mem[0x7C6] == 4 && mem[0x7C5] == 0x80 && mem[0x741] == 5;

        check(Ec.CanWrite(0x751) && Ec.CanWrite(0xF5F) && !Ec.CanWrite(0xF60) && !Ec.CanWrite(0x783) && !Ec.CanWrite(0x1804), "uniwill write allow list");
        (mem[0x43E], mem[0x44F], mem[0x464], mem[0x465], mem[0x46B], mem[0x46C], mem[0x75B], mem[0x75C]) = (71, 54, 0x0C, 0xE1, 0x28, 0x0A, 90, 80);
        check(ec.ReadStatus() == new Status(71, 54, 3297, 2600, 90, 80) && calls == 5, "uniwill reads everything in five calls");
        mem[0x741] = 4; // an unrelated bit that must survive
        check(ec.EnableCurve(A) && Holds(A), "uniwill curve on");
        calls = 0;
        check(ec.EnableCurve(B) && Holds(B) && calls < 30, "uniwill edit writes only changes");
        Array.Clear(mem, 0xF00, 0x60);
        ec.ForgetTables();
        check(ec.EnableCurve(B) && Holds(B), "uniwill table rebuilt after sleep");
        Fail(0, 2);
        ec.DisableCurve();
        check(Off() && mem[0x741] == 4, "uniwill off survives two failed calls");
        Fail(70, 3);
        Array.Clear(mem, 0xF00, 0x60);
        check(Throws<IOException>(() => ec.EnableCurve(A)) && Off(), "uniwill failed write hands fans back");
        ec.EnableCurve(A);
        Fail(0, 3);
        check(Throws<IOException>(ec.DisableCurve) && mem[0x7C5] == 0 && mem[0x741] == 4, "uniwill one stuck switch does not block the others");
        bool Trips(int temp, params int[] duty) { var g = new CurveGuard(); return duty.Any(d => g.Failing(temp, d)); }
        check(Trips(95, 139, 139, 138, 135, 137, 139, 138) && !Trips(95, 80, 90, 100, 110, 120, 130, 140, 150, 160, 170, 180, 200), "uniwill guard");
    }

    sealed class FakePort : IEcPort
    {
        public readonly byte[] Mem = new byte[256];
        public byte Read(byte register) => Mem[register];
        public void Write(byte register, byte value) => Mem[register] = value;
        public void Dispose() { }
    }

    // Made up for this test; it belongs to no real laptop.
    const string Xml = """
        <?xml version="1.0"?>
        <FanControlConfigV2>
          <NotebookModel>Test Book</NotebookModel>
          <ReadWriteWords>false</ReadWriteWords>
          <CriticalTemperature>85</CriticalTemperature>
          <FanConfigurations>
            <FanConfiguration>
              <ReadRegister>16</ReadRegister><WriteRegister>17</WriteRegister>
              <MinSpeedValue>200</MinSpeedValue><MaxSpeedValue>100</MaxSpeedValue>
              <ResetRequired>true</ResetRequired><FanSpeedResetValue>255</FanSpeedResetValue>
              <FanSpeedPercentageOverrides><FanSpeedPercentageOverride>
                <FanSpeedPercentage>100</FanSpeedPercentage><FanSpeedValue>90</FanSpeedValue><TargetOperation>Write</TargetOperation>
              </FanSpeedPercentageOverride></FanSpeedPercentageOverrides>
            </FanConfiguration>
            <FanConfiguration>
              <ReadRegister>18</ReadRegister><WriteRegister>18</WriteRegister>
              <MinSpeedValue>0</MinSpeedValue><MaxSpeedValue>50</MaxSpeedValue>
            </FanConfiguration>
          </FanConfigurations>
          <RegisterWriteConfigurations><RegisterWriteConfiguration>
            <WriteMode>Or</WriteMode><WriteOccasion>OnInitialization</WriteOccasion><Register>32</Register><Value>1</Value>
            <ResetRequired>true</ResetRequired><ResetValue>254</ResetValue><ResetWriteMode>And</ResetWriteMode>
          </RegisterWriteConfiguration></RegisterWriteConfigurations>
        </FanControlConfigV2>
        """;

    static void Profile(Action<bool, string> check)
    {
        var p = FanProfile.Parse(Xml);
        check(p.Model == "Test Book" && p.Fans.Count == 2 && p.CriticalTemp == 85, "profile xml");
        check(FanProfile.Parse(p.ToJson()).ToJson() == p.ToJson(), "profile json round trip");
        check(p.Fans[0].ToRaw(50) == 150 && p.Fans[0].ToRaw(100) == 90 && p.Fans[0].ToPercent(150) == 50 && p.Fans[0].ToPercent(90) == 100, "profile inverted scale and override");
        foreach (var (text, name) in new[]
        {
            ("nonsense", "text"), ("{}", "empty json"), ("<a/>", "other xml"),
            (Xml.Replace("<ReadRegister>16<", "<ReadRegister>300<"), "register out of range"),
            (Xml.Replace("<MaxSpeedValue>50<", "<MaxSpeedValue>0<"), "equal limits"),
            (Xml.Replace("<?xml version=\"1.0\"?>", "<!DOCTYPE a [<!ENTITY b \"c\">]>"), "doctype"),
        })
            check(Throws<InvalidDataException>(() => FanProfile.Parse(text)), $"profile rejects {name}");

        var port = new FakePort();
        port.Mem[18] = 7;
        port.Mem[32] = 0x40;
        var temp = 60.0;
        using var d = new ProfileDevice(p, port, () => temp);
        d.Curve(A, () => false);
        check(port.Mem[17] == 160 && port.Mem[18] == 20 && port.Mem[32] == 0x41, "profile curve written");
        string? Step(double t) { temp = t; return d.Supervise(d.Read(), FanMode.Curve, A); }
        Step(70);
        check(port.Mem[18] == 28, "profile speeds up at once");
        Step(68);
        check(port.Mem[18] == 28, "profile holds after a small drop");
        Step(60);
        check(port.Mem[18] is > 20 and < 28, "profile slows after a real drop");
        Step(86);
        check(port.Mem[17] == 90 && port.Mem[18] == 50, "profile critical temperature is full speed");
        string? stuck = null;
        for (var i = 0; i < 95; i++) stuck ??= Step(60);
        check(stuck != null, "profile notices a frozen sensor");
        d.Auto();
        check(port.Mem[17] == 255 && port.Mem[18] == 7 && port.Mem[32] == 0x40, "profile hands everything back");
    }

    sealed class FakeDevice : IFanDevice
    {
        public readonly List<string> Log = [];
        public volatile bool NoSensor, NoAuto, NoCurve;
        public volatile string? Trouble;
        public string Name => "fake";
        void Add(string s) { lock (Log) Log.Add(s); }
        public bool Has(string s) { lock (Log) return Log.Contains(s); }
        public string? LastCall { get { lock (Log) return Log.LastOrDefault(); } }
        public Reading Read() => NoSensor ? throw new IOException("sensor") : new(60, null, []);
        public void Auto() { Add(NoAuto ? "auto failed" : "auto"); if (NoAuto) throw new IOException("auto"); }
        public void Max() => Add("max");
        public bool Curve(int[] points, Func<bool> stale) { Add("curve"); return NoCurve ? throw new IOException("curve") : true; }
        public string? Supervise(Reading r, FanMode mode, int[] points) => Trouble;
        public void Forget() => Add("forget");
        public void Dispose() => Add("disposed");
    }

    // The real window on the demo device, off screen.
    static void Window(Action<bool, string> check)
    {
        System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        using var host = new Host(demo: true);
        var engine = host.Engine!;
        host.ShowWindow();
        var w = host.Window!;
        w.Left = -5000;
        void Pump(int ms)
        {
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
            timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
            timer.Start();
            Dispatcher.PushFrame(frame);
        }
        void Press(Key key) => w.Chart.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(w.Chart)!, 0, key) { RoutedEvent = Keyboard.KeyDownEvent });

        Pump(500);
        check(w.Cpu.Text.EndsWith('°') && w.Fans.Children.Count == 2 && w.Selected == Choice.Auto, "window shows readings");
        var (width, height) = (w.Chart.ActualWidth, w.Chart.ActualHeight);
        w.Chart.Pick(new(width / 2, height / 2)); // the 70° point is the nearest
        w.Chart.Drag(new(width / 2, 0));
        w.Chart.Release();
        Pump(300);
        check(engine.Mode == FanMode.Curve && engine.Points.SequenceEqual([30, 40, 100, 100, 100]) && w.Selected == Choice.Custom, "window drag edits the curve and turns it on");
        Press(Key.Left);
        Press(Key.Up);
        Pump(300);
        check(engine.Points[1] == 45, "window arrow keys edit the curve");
        host.Pick(Choice.Quiet);
        Pump(300);
        check(w.Selected == Choice.Quiet && engine.Points.SequenceEqual(Choices.Preset(Choice.Quiet)!), "window follows a preset from the tray");
        host.Pick(Choice.Custom);
        Pump(300);
        check(w.Selected == Choice.Custom && engine.Points[1] == 45, "window keeps the user's curve while a preset is on");
        host.Pick(Choice.Auto);
        Pump(300);
        check(w.Selected == Choice.Auto && engine.Mode == FanMode.Auto, "window returns to automatic");
        host.OnPower(true);
        check(host.Current == Choice.Auto, "battery rule is off by default");
        host.SetQuietOnBattery(true);
        check(host.Current == Choice.Quiet, "battery rule starts at once when unplugged");
        host.OnPower(false);
        check(host.Current == Choice.Auto, "battery rule goes back with the charger");
        host.OnPower(true);
        host.Pick(Choice.Cool);
        host.OnPower(true);
        host.OnPower(false);
        check(host.Current == Choice.Cool, "battery rule respects a pick made by hand");
        host.SetQuietOnBattery(false);
        host.Pick(Choice.Auto);
        w.SettingsPopup.IsOpen = true;
        Pump(200);
        check(w.SettingsPopup.Child.RenderSize.Height > 200, "settings open");
        w.SettingsPopup.IsOpen = false;
        w.Say("x");
        w.BannerClose.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        check(w.Banner.Visibility == Visibility.Collapsed, "window message can be dismissed");
        var before = w.CpuLabel.Text;
        w.LanguageButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        check(before != w.CpuLabel.Text, "window changes language");
        w.Close();
        host.ShowWindow();
        check(host.Window is { } again && again != w && engine.Mode == FanMode.Auto, "window can be reopened from the tray");
        app.Shutdown();
    }

    static void EngineRules(Action<bool, string> check)
    {
        static bool Until(Func<bool> done)
        {
            for (var i = 0; i < 300 && !done(); i++) Thread.Sleep(10);
            return done();
        }
        void Case(Settings s, Action<FakeDevice> setup, Action<FakeDevice, Engine> body)
        {
            var d = new FakeDevice();
            setup(d);
            using var e = new Engine(d, s, 10);
            e.Start();
            body(d, e);
        }
        Settings Mem(FanMode mode = FanMode.Auto, bool held = false) => new() { InMemory = true, Mode = mode, Held = held };

        FakeDevice? kept = null;
        var settings = Mem();
        Case(settings, _ => { }, (d, e) =>
        {
            kept = d;
            Thread.Sleep(100);
            check(d.LastCall == null, "engine writes nothing on a fresh start");
            e.Set(FanMode.Curve);
            check(Until(() => d.LastCall == "curve") && settings.Held, "engine applies the curve and remembers holding the fans");
        });
        check(kept!.Log.SequenceEqual(["curve", "auto", "disposed"]) && !settings.Held, "engine hands the fans back on exit");

        Case(Mem(), _ => { }, (d, e) =>
        {
            var n = 0;
            e.Sampled += _ => Interlocked.Increment(ref n);
            int In(int ms) { Thread.Sleep(50); var a = n; Thread.Sleep(ms); return n - a; }
            var normal = In(600);
            e.Relaxed = true;
            var relaxed = In(600);
            e.Set(FanMode.Curve);
            var held = In(600);
            check(relaxed < normal * 0.6 && held > relaxed * 1.5, "engine reads less when idle, never while it holds the fans");
        });
        Case(Mem(held: true), _ => { }, (d, _) => check(Until(() => d.LastCall == "auto"), "engine cleans up after a crash"));
        Case(Mem(FanMode.Max), _ => { }, (d, _) => check(Until(() => d.LastCall == "max"), "engine restores the saved mode"));
        Case(Mem(FanMode.Curve), d => d.NoCurve = true, (d, e) => check(Until(() => d.LastCall == "auto") && Until(() => e.Mode == FanMode.Auto), "engine goes automatic when a write fails"));
        Case(Mem(), _ => { }, (d, e) =>
        {
            e.Set(FanMode.Curve);
            Until(() => d.Has("curve") && !e.Busy);
            d.NoSensor = true;
            check(Until(() => d.LastCall == "auto") && e.Mode == FanMode.Auto, "engine goes automatic when the sensor is lost");
        });
        Case(Mem(FanMode.Curve), d => d.Trouble = "x", (d, e) => check(Until(() => d.LastCall == "auto") && e.Mode == FanMode.Auto, "engine obeys the device guard"));
        Case(Mem(FanMode.Max), d => d.NoAuto = true, (d, e) =>
        {
            Until(() => d.Has("max") && !e.Busy);
            e.Set(FanMode.Auto);
            Until(() => d.Has("auto failed"));
            d.NoAuto = false;
            check(Until(() => d.LastCall == "auto"), "engine keeps retrying until the fans are back");
        });
    }
}
