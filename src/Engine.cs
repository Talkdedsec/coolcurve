namespace CoolCurve;

// Owns the hardware. One thread does every hardware call, so requests and readings never overlap.
sealed class Engine : IDisposable
{
    readonly IFanDevice _device;
    readonly Settings _settings;
    readonly int _interval;
    readonly Thread _thread;
    readonly AutoResetEvent _wake = new(false);
    readonly Lock _lock = new();
    volatile bool _stop;
    volatile int _request;
    int _done, _missed;
    bool _handBack;
    FanMode _held; // what the hardware currently does

    // Nobody is looking and the laptop runs its own fans: three times fewer readings.
    volatile bool _relaxed;
    public bool Relaxed
    {
        set
        {
            _relaxed = value;
            if (!value) _wake.Set();
        }
    }

    public FanMode Mode { get; private set; }
    public int[] Points { get; private set; }
    public bool Busy => _request != Volatile.Read(ref _done);
    public string Name => _device.Name;

    // Raised on the engine thread.
    public event Action<Reading>? Sampled;
    public event Action? Changed;
    public event Action<string>? Notice;

    public Engine(IFanDevice device, Settings settings, int interval = 2000)
    {
        (_device, _settings, _interval) = (device, settings, interval);
        (Mode, Points) = (settings.Mode, FanCurve.Normalize(settings.Points));
        // Nothing is written at launch unless the user left a mode on or the last run did not finish.
        _handBack = settings.Held && Mode == FanMode.Auto;
        if (Mode != FanMode.Auto) _request = 1;
        _thread = new Thread(Loop) { IsBackground = true, Name = "fan engine" };
    }

    public void Start() => _thread.Start();

    public void Set(FanMode mode, int[]? points = null)
    {
        lock (_lock)
        {
            (Mode, Points) = (mode, points ?? Points);
            _request++;
            Remember();
        }
        Changed?.Invoke();
        _wake.Set();
    }

    void Remember()
    {
        (_settings.Mode, _settings.Points) = (Mode, Points);
        Save();
    }

    void Save()
    {
        try { _settings.Save(); }
        catch (Exception e) { Notice?.Invoke(L.T("Ayarlar kaydedilemedi: ", "Settings could not be saved: ") + e.Message); }
    }

    void Hold(bool held)
    {
        if (_settings.Held == held) return;
        _settings.Held = held;
        Save();
    }

    void Loop()
    {
        while (!_stop)
        {
            if (_handBack) HandBack();
            if (Busy) Apply();
            Sample();
            var before = Environment.TickCount64;
            var wait = _relaxed && _held == FanMode.Auto && !_handBack ? _interval * 3 : _interval;
            _wake.WaitOne(wait);
            // Modern Standby sends no reliable resume message; a hole in the waiting is the signal.
            if (Environment.TickCount64 - before > wait + 13_000 && _held != FanMode.Auto)
            {
                _device.Forget();
                _request++;
            }
        }
        if (_held != FanMode.Auto || _handBack)
            for (var i = 0; i < 3 && !HandBack(); i++) Thread.Sleep(200);
    }

    void Apply()
    {
        FanMode mode;
        int[] points;
        int request;
        lock (_lock) (mode, points, request) = (Mode, Points, _request);
        try
        {
            if (mode == FanMode.Auto) HandBack();
            else
            {
                Hold(true);
                _held = mode;
                if (mode == FanMode.Max) _device.Max();
                else if (!_device.Curve(points, () => _stop || request != _request)) return;
                _handBack = false;
            }
        }
        catch (Exception e) { GiveUp(e.Message, request); }
        Volatile.Write(ref _done, request);
        Changed?.Invoke();
    }

    // Retried on every round until it works.
    bool HandBack()
    {
        try
        {
            _device.Auto();
            (_held, _handBack) = (FanMode.Auto, false);
            Hold(false);
            return true;
        }
        catch (Exception e)
        {
            if (!_handBack) Notice?.Invoke(L.T("Fanlar otomatiğe döndürülemedi, yeniden deneniyor: ", "The fans could not be returned to automatic, retrying: ") + e.Message);
            _handBack = true;
            return false;
        }
    }

    void GiveUp(string reason, int request)
    {
        lock (_lock)
            // A failed request must not switch off a newer one.
            if (request == _request)
            {
                Mode = FanMode.Auto;
                Remember();
            }
        Notice?.Invoke(reason + L.T(" Fanlar otomatiğe bırakılıyor.", " The fans go back to automatic."));
        HandBack();
        Changed?.Invoke();
    }

    void Sample()
    {
        var request = _request;
        try
        {
            var reading = _device.Read();
            _missed = 0;
            if (_held != FanMode.Auto && !Busy && _device.Supervise(reading, _held, Points) is { } problem) GiveUp(problem, request);
            Sampled?.Invoke(reading);
        }
        catch (Exception e)
        {
            // One missed reading is harmless; about ten seconds without data is not.
            if (++_missed != 5) return;
            if (_held != FanMode.Auto) GiveUp(e.Message, request);
            else Notice?.Invoke(L.T("Sensör okunamıyor: ", "The sensors cannot be read: ") + e.Message);
        }
    }

    // Returns only after the fans are back on automatic (or that failed three times).
    public void Dispose()
    {
        _stop = true;
        _wake.Set();
        if (_thread.IsAlive) _thread.Join(TimeSpan.FromSeconds(15));
        _device.Dispose();
    }
}
