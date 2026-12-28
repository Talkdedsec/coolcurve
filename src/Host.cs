using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using Drawing = System.Drawing;
using WF = System.Windows.Forms;

namespace CoolCurve;

// Lives as long as the program: picks the device, owns the engine and the tray icon. The window comes and goes.
sealed class Host : IDisposable
{
    public const int HistoryLength = 150; // five minutes of two-second readings
    const string TaskName = "coolcurve";

    readonly Dispatcher _ui = Dispatcher.CurrentDispatcher;
    readonly WF.NotifyIcon _tray = new() { Text = "CoolCurve" };
    readonly Settings _settings;
    MainWindow? _window;
    public MainWindow? Window => _window;
    readonly Hotkey _hotkey;
    bool _hintShown, _onBattery;
    long _hotSince, _lastSample = Environment.TickCount64;
    int _shownTemp;
    DateTime _lastAlert;

    readonly Queue<Reading> _history = new();

    public IReadOnlyCollection<Reading> History => _history;
    public Settings Settings => _settings;
    public bool UsesProfile { get; private set; }
    public Choice Current => Engine is { } e ? Choices.Of(e.Mode, e.Points) : Choice.Auto;
    public Engine? Engine { get; private set; }
    public string? Problem { get; private set; }
    public Reading? Last { get; private set; }
    public string? LastNotice { get; private set; }
    public bool Startup { get; private set; }

    public Host(bool demo)
    {
        _settings = demo ? new() { InMemory = true } : Settings.Load();
        if (_settings.Turkish is { } tr) L.Turkish = tr;
        Startup = !demo && Schtasks($"/Query /TN {TaskName}") == 0;
        _tray.DoubleClick += (_, _) => ShowWindow();
        TrayMenu();
        TrayIcon(null);
        _tray.Visible = true;
        _hotSince = _lastSample;
        _hotkey = new Hotkey(Next);
        if (_settings.Hotkey) _hotkey.Enable(true);
        var device = demo ? new DemoDevice() : FindDevice();
        if (demo) for (var i = 0; i < 110; i++) _history.Enqueue(device!.Read()); // so the history chart has something to show
        Start(device);
    }

    IFanDevice? FindDevice()
    {
        try
        {
            if (File.Exists(Settings.ProfilePath)) return Open(FanProfile.Parse(File.ReadAllText(Settings.ProfilePath)));
            return UniwillDevice.Detect(Machine.Model());
        }
        catch (Exception e)
        {
            Problem = e.Message;
            return null;
        }
    }

    static ProfileDevice Open(FanProfile profile)
    {
        Machine.ThermalZone(); // no temperature, no fan control
        return new(profile, new PawnIoEc(Path.Combine(Settings.Dir, PawnIoEc.ModuleName)), Machine.ThermalZone);
    }

    void Start(IFanDevice? device)
    {
        if (device == null) return;
        Problem = null;
        UsesProfile = device is ProfileDevice;
        Engine = new Engine(device, _settings);
        Engine.Sampled += r => _ui.BeginInvoke(() => OnSample(r));
        Engine.Changed += () => _ui.BeginInvoke(OnChanged);
        Engine.Notice += t => _ui.BeginInvoke(() => Notify(t));
        if (Engine.Mode != FanMode.Auto && Conflict() is { } other)
        {
            Engine.Set(FanMode.Auto);
            Notify(other);
        }
        Engine.Relaxed = _window == null;
        Engine.Start();
        OnChanged();
    }

    // Two programs writing the same fan registers would fight each other.
    static string? Conflict()
    {
        foreach (var name in new[] { "tlk-control", "tlk-fan" })
        {
            var running = Process.GetProcessesByName(name);
            foreach (var p in running) p.Dispose();
            if (running.Length > 0) return L.T($"{name} açık. Önce onu kapat, sonra modu değiştir.", $"{name} is running. Close it first, then change the mode.");
        }
        return null;
    }

    public void SetMode(FanMode mode, int[]? points = null)
    {
        if (Engine == null) return;
        if (mode != FanMode.Auto && Conflict() is { } other)
        {
            Notify(other);
            OnChanged();
            return;
        }
        LastNotice = null;
        Engine.Set(mode, points);
    }

    // A pick made by hand ends the battery rule until the charger is unplugged again.
    public void Pick(Choice choice)
    {
        _settings.BeforeBattery = null;
        Apply(choice);
    }

    void Next()
    {
        if (Engine == null) return;
        var choices = Choices.All.Where(c => c != Choice.Custom || _settings.Custom != null).ToList();
        var next = choices[(choices.IndexOf(Current) + 1) % choices.Count];
        Pick(next);
        if (Current == next) _tray.ShowBalloonTip(1500, "CoolCurve", Choices.Name(next), WF.ToolTipIcon.None);
    }

    public void OnPower(bool onBattery)
    {
        var unplugged = onBattery && !_onBattery;
        _onBattery = onBattery;
        if (Engine == null) return;
        if (_settings.BeforeBattery is { } before)
        {
            if (onBattery && _settings.QuietOnBattery) return;
            _settings.BeforeBattery = null;
            Apply(before);
        }
        else if (unplugged && _settings.QuietOnBattery && Current != Choice.Quiet)
        {
            _settings.BeforeBattery = Current;
            Apply(Choice.Quiet);
        }
    }

    public void SetQuietOnBattery(bool on)
    {
        _settings.QuietOnBattery = on;
        var now = _onBattery;
        _onBattery = false; // so that turning it on while unplugged works at once
        OnPower(now);
        SaveSettings();
    }

    public void SetHeatAlert(bool on)
    {
        _settings.HeatAlert = on;
        SaveSettings();
    }

    public void SetHotkey(bool on)
    {
        _settings.Hotkey = _hotkey.Enable(on) && on;
        if (on && !_settings.Hotkey) Notify(L.T("Ctrl+Alt+F başka bir programda kullanılıyor.", "Ctrl+Alt+F is used by another program."));
        SaveSettings();
    }

    void SaveSettings()
    {
        try { _settings.Save(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Notify(e.Message); }
    }

    void Alert(int temp)
    {
        var now = Environment.TickCount64;
        if (temp < 95) _hotSince = now;
        if (!_settings.HeatAlert || now - _hotSince < 10_000 || DateTime.Now - _lastAlert < TimeSpan.FromMinutes(10)) return;
        _lastAlert = DateTime.Now;
        _tray.ShowBalloonTip(5000, "CoolCurve", L.T($"İşlemci {temp}°. Havalandırma kapalı olabilir, Tam hız'ı dene.", $"The CPU is at {temp}°. A vent may be blocked; try Full speed."), WF.ToolTipIcon.Warning);
    }

    void Apply(Choice choice)
    {
        if (choice is Choice.Auto or Choice.Max) SetMode(choice == Choice.Auto ? FanMode.Auto : FanMode.Max);
        else SetMode(FanMode.Curve, Choices.Preset(choice) ?? FanCurve.Normalize(_settings.Custom));
    }

    public void SetCustom(int[] points)
    {
        _settings.Custom = points;
        _settings.BeforeBattery = null;
        SetMode(FanMode.Curve, points);
    }

    public void ForgetNotice() => LastNotice = null;

    public void UseProfile(FanProfile profile)
    {
        // The old engine must give the fans back before another device touches them.
        Engine?.Dispose();
        Engine = null;
        Last = null;
        _history.Clear();
        _settings.Mode = FanMode.Auto;
        IFanDevice device;
        try { device = Open(profile); }
        catch
        {
            Start(FindDevice());
            throw;
        }
        Directory.CreateDirectory(Settings.Dir);
        File.WriteAllText(Settings.ProfilePath, profile.ToJson());
        Start(device);
    }

    void OnSample(Reading r)
    {
        Last = r;
        // One entry per two seconds, also when the readings come less often.
        var now = Environment.TickCount64;
        for (var i = Math.Clamp((now - _lastSample + 1000) / 2000, 1, HistoryLength); i > 0; i--) _history.Enqueue(r);
        _lastSample = now;
        while (_history.Count > HistoryLength) _history.Dequeue();
        var fans = string.Join(" / ", r.Fans.Select(f => f.Rpm?.ToString() ?? L.Percent(f.Percent)));
        var tip = $"CoolCurve\n{r.Cpu}°C · {fans}";
        _tray.Text = tip.Length > 127 ? tip[..127] : tip;
        if (r.Cpu != _shownTemp) TrayIcon(r.Cpu);
        _shownTemp = r.Cpu;
        _window?.Show(r);
        Alert(r.Cpu);
        if (!_settings.InMemory) OnPower(WF.SystemInformation.PowerStatus.PowerLineStatus == WF.PowerLineStatus.Offline);
    }

    void OnChanged()
    {
        TrayMenu();
        _window?.Refresh();
    }

    void Notify(string text)
    {
        LastNotice = text;
        if (_window is { WindowState: not WindowState.Minimized } w) w.Say(text);
        else _tray.ShowBalloonTip(4000, "CoolCurve", text, WF.ToolTipIcon.Info);
    }

    public void SetTurkish(bool turkish)
    {
        _settings.Turkish = L.Turkish = turkish;
        SaveSettings();
        TrayMenu();
    }

    void TrayMenu()
    {
        var menu = new WF.ContextMenuStrip();
        menu.Items.Add(L.T("Aç", "Open"), null, (_, _) => ShowWindow());
        if (Engine != null)
        {
            menu.Items.Add(new WF.ToolStripSeparator());
            foreach (var c in Choices.All)
                menu.Items.Add(new WF.ToolStripMenuItem(Choices.Name(c), null, (_, _) => Pick(c)) { Checked = c == Current });
        }
        menu.Items.Add(new WF.ToolStripSeparator());
        menu.Items.Add(L.T("Çıkış", "Exit"), null, (_, _) => Application.Current.Shutdown());
        var old = _tray.ContextMenuStrip;
        _tray.ContextMenuStrip = menu;
        if (old != null) _ui.BeginInvoke(old.Dispose); // later: a click on the old menu may still be running
    }

    void TrayIcon(int? temp)
    {
        using var bmp = new Drawing.Bitmap(32, 32);
        using (var g = Drawing.Graphics.FromImage(bmp))
        using (var font = new Drawing.Font("Segoe UI", 21, Drawing.FontStyle.Bold, Drawing.GraphicsUnit.Pixel))
        using (var center = new Drawing.StringFormat { Alignment = Drawing.StringAlignment.Center, LineAlignment = Drawing.StringAlignment.Center, FormatFlags = Drawing.StringFormatFlags.NoWrap })
        using (var back = new Drawing.SolidBrush(temp >= 90 ? Drawing.Color.FromArgb(0xFF, 0x6B, 0x5E) : Drawing.Color.FromArgb(0xB6, 0xFF, 0x00)))
        {
            g.TextRenderingHint = Drawing.Text.TextRenderingHint.AntiAlias;
            g.FillRectangle(back, 0, 0, 32, 32);
            g.DrawString(temp?.ToString() ?? "–", font, Drawing.Brushes.Black, new Drawing.RectangleF(-4, 1, 40, 32), center);
        }
        var handle = bmp.GetHicon();
        var old = _tray.Icon;
        using (var icon = Drawing.Icon.FromHandle(handle)) _tray.Icon = (Drawing.Icon)icon.Clone();
        DestroyIcon(handle);
        old?.Dispose();
    }

    public void ShowWindow()
    {
        if (_window == null)
        {
            _window = new MainWindow(this);
            _window.Closed += (_, _) =>
            {
                _window = null;
                if (Engine != null) Engine.Relaxed = true;
                if (!_hintShown) _tray.ShowBalloonTip(3000, "CoolCurve", L.T("Arka planda çalışıyor. Kapatmak için simgeye sağ tıkla, Çıkış'ı seç.", "Still running. To quit, right-click the icon and pick Exit."), WF.ToolTipIcon.Info);
                _hintShown = true;
            };
            if (Engine != null) Engine.Relaxed = false;
            _window.Show();
        }
        if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
        _window.Activate();
    }

    public bool SetStartup(bool on)
    {
        var ok = on ? CreateStartupTask() : Schtasks($"/Delete /TN {TaskName} /F") == 0;
        if (ok) Startup = on;
        return ok;
    }

    static bool CreateStartupTask()
    {
        var file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, StartupXml(Environment.ProcessPath!), System.Text.Encoding.Unicode);
            return Schtasks($"/Create /TN {TaskName} /XML \"{file}\" /F") == 0;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
        finally { File.Delete(file); }
    }

    // XML because "schtasks /SC ONLOGON" tasks do not start on battery, stop when unplugged and are killed after 3 days.
    public static string StartupXml(string exe) => $"""
        <?xml version="1.0" encoding="UTF-16"?>
        <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
          <Triggers><LogonTrigger><Enabled>true</Enabled></LogonTrigger></Triggers>
          <Principals><Principal id="Author">
            <GroupId>S-1-5-32-544</GroupId>
            <RunLevel>HighestAvailable</RunLevel>
          </Principal></Principals>
          <Settings>
            <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
            <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
            <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
            <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
          </Settings>
          <Actions Context="Author"><Exec>
            <Command>{System.Security.SecurityElement.Escape(exe)}</Command>
            <Arguments>--tray</Arguments>
          </Exec></Actions>
        </Task>
        """;

    // Full path, so that a file of the same name next to this elevated program is never run instead.
    static int Schtasks(string args)
    {
        var file = Path.Combine(Environment.SystemDirectory, "schtasks.exe");
        using var p = Process.Start(new ProcessStartInfo(file, args) { CreateNoWindow = true, UseShellExecute = false })!;
        p.WaitForExit();
        return p.ExitCode;
    }

    public void Dispose()
    {
        Engine?.Dispose();
        _hotkey.Dispose();
        _tray.Visible = false;
        _tray.Icon?.Dispose();
        _tray.Dispose();
    }

    [DllImport("user32.dll")]
    static extern bool DestroyIcon(nint handle);
}
