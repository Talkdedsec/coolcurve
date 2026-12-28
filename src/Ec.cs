using System.IO;
using System.Management;

namespace CoolCurve;

// Embedded controller access through the vendor WMI method, the same path the stock Control Center uses.
// Writable: turbo / fan boost bits, the three switches custom fan tables need, and the tables. Nothing else.
sealed class Ec : IDisposable
{
    public const ushort ModeByte = 0x751;
    public const byte TurboBit = 0x10, FanBoostBit = 0x40;

    const ushort CpuTemp = 0x43E, GpuTemp = 0x44F;
    const ushort Fan1Rpm = 0x464, Fan2Rpm = 0x46B; // fan 1 is high byte first, fan 2 low byte first
    const ushort SupportByte1 = 0x765;
    const byte FanBoostSupported = 0x80;
    const ushort Fan1Duty = 0x75B;

    // Custom fan tables; layout and write order follow tuxedo-drivers (uw_init_fan / uw_set_fan_auto).
    const ushort FanSupport = 0x78E, ManualControl = 0x741, SplitTables = 0x7C5, CustomTables = 0x7C6;
    const byte FanTableSupported = 0x40, ManualControlBit = 0x01, SplitTablesBit = 0x80, CustomTablesBit = 0x04;
    const ushort CpuTable = 0xF00; // CPU then GPU, each: 16 end temps, 16 start temps, 16 speeds
    const int TablesSize = 0x60;
    const uint EcError = 0xFEFEFEFE;

    readonly Func<ulong, uint> _io;
    ManagementObject? _wmi;
    readonly Lock _lock = new();
    ManagementBaseObject? _input;
    byte[]? _tables; // what the EC is known to hold
    bool _enabled;

    // Argument layout: byte0-1 address, byte2 data, byte5 = 1 for read.
    public static ulong Pack(ushort addr, byte value, bool read) =>
        addr | (ulong)value << 16 | (read ? 1UL << 40 : 0);

    public static int Rpm(byte hi, byte lo) => hi << 8 | lo;

    public Ec() => _io = Wmi;

    // For the self test: a fake EC.
    public Ec(Func<ulong, uint> io) => _io = io;

    uint Wmi(ulong data)
    {
        _wmi ??= new(@"root\WMI", @"AcpiTest_MULong.InstanceName='ACPI\PNP0C14\1_1'", null);
        _input ??= _wmi.GetMethodParameters("GetSetULong");
        _input["Data"] = data;
        using var output = _wmi.InvokeMethod("GetSetULong", _input, null);
        return (uint)output["Return"];
    }

    // A single failed call is retried, so one hiccup cannot leave the fans half switched.
    uint Call(ulong data)
    {
        lock (_lock)
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    var result = _io(data);
                    if (result == EcError) throw new IOException($"EC 0x{(ushort)data:X4}: read failed");
                    return result;
                }
                catch (Exception e) when (attempt < 3 && e is IOException or ManagementException { ErrorCode: not ManagementStatus.AccessDenied }) { }
            }
    }

    public byte Read(ushort addr) => (byte)Call(Pack(addr, 0, true));

    public static bool CanWrite(ushort addr) => addr is ModeByte or ManualControl or SplitTables or CustomTables or (>= CpuTable and < CpuTable + TablesSize);

    void Write(ushort addr, byte value)
    {
        if (!CanWrite(addr)) throw new InvalidOperationException($"EC 0x{addr:X4}: not writable");
        Call(Pack(addr, value, false));
        Thread.Sleep(6); // the stock software waits this long after a write
    }

    // One EC call takes about 0.13 s, so callers skip values they know are already there.
    void WriteChecked(ushort addr, byte value)
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            Write(addr, value);
            if (Read(addr) == value) return;
        }
        throw new IOException($"EC 0x{addr:X4}: write failed");
    }

    bool SetSwitch(ushort addr, byte bit, bool on)
    {
        var current = Read(addr);
        var next = (byte)(on ? current | bit : current & ~bit);
        if (next != current) WriteChecked(addr, next);
        return next != current;
    }

    public bool CanFanBoost => (Read(SupportByte1) & FanBoostSupported) != 0;

    public bool CanFanCurve => (Read(FanSupport) & FanTableSupported) != 0;

    // Fan boost must be off: the EC ignores the tables while it is on.
    // Returns false when a newer request made this one stale before it finished.
    public bool EnableCurve(int[] points, Func<bool>? stale = null)
    {
        try
        {
            // Any switch that is not as we left it means the EC was reset, so the remembered table is not trusted.
            var reset = SetSwitch(ManualControl, ManualControlBit, true);
            reset |= SetSwitch(SplitTables, SplitTablesBit, true);
            reset |= _enabled && (Read(CustomTables) & CustomTablesBit) == 0;
            if (reset) _tables = null;
            if (_tables == null)
            {
                SetSwitch(CustomTables, CustomTablesBit, false); // never rebuild a table the EC is using
                _enabled = false;
                var read = new byte[TablesSize];
                for (var i = 0; i < read.Length; i += 2)
                {
                    if (stale?.Invoke() == true) return false;
                    var pair = Call(Pack((ushort)(CpuTable + i), 0, true)); // a read also returns the next byte
                    (read[i], read[i + 1]) = ((byte)pair, (byte)(pair >> 8));
                }
                _tables = read;
            }
            var want = FanCurve.Bytes(points);
            for (var i = 0; i < want.Length; i++)
            {
                if (_tables[i] == want[i]) continue;
                if (stale?.Invoke() == true) return false;
                WriteChecked((ushort)(CpuTable + i), want[i]);
                _tables[i] = want[i];
            }
            SetSwitch(CustomTables, CustomTablesBit, true);
            return _enabled = true;
        }
        catch
        {
            DisableCurve();
            throw;
        }
    }

    // After sleep the EC may have dropped the table while keeping the switches.
    public void ForgetTables() => _tables = null;

    // Hands the fans back to the EC's built-in control. Every switch is tried even if another one fails.
    public void DisableCurve()
    {
        _enabled = false;
        _tables = null;
        Exception? error = null;
        foreach (var (addr, bit) in new[] { (CustomTables, CustomTablesBit), (SplitTables, SplitTablesBit), (ManualControl, ManualControlBit) })
            try { SetSwitch(addr, bit, false); }
            catch (Exception e) { error ??= e; }
        if (error != null) throw new IOException(error.Message, error);
    }

    public bool GetBit(byte bit) => (Read(ModeByte) & bit) != 0;

    public void SetBit(byte bit, bool on)
    {
        var current = Read(ModeByte);
        var next = (byte)(on ? current | bit : current & ~bit);
        for (var attempt = 0; attempt < 3 && next != current; attempt++)
        {
            Write(ModeByte, next);
            if (GetBit(bit) == on) return;
        }
        if (next != current) throw new IOException("EC mode byte: write failed");
    }

    public Status ReadStatus()
    {
        // A read also returns the next byte, which saves a slow call for every pair.
        (byte First, byte Next) Pair(ushort addr) { var v = Call(Pack(addr, 0, true)); return ((byte)v, (byte)(v >> 8)); }
        var (fan1, fan2, duty) = (Pair(Fan1Rpm), Pair(Fan2Rpm), Pair(Fan1Duty));
        return new(Read(CpuTemp), Read(GpuTemp), Rpm(fan1.First, fan1.Next), Rpm(fan2.Next, fan2.First), duty.First, duty.Next);
    }

    public void Dispose()
    {
        _input?.Dispose();
        _wmi?.Dispose();
    }

    // Diagnostics for the self tests.
    public string FanSwitches() => $"751={Read(ModeByte):X2} 741={Read(ManualControl):X2} 7C5={Read(SplitTables):X2} 7C6={Read(CustomTables):X2}";
}

record Status(int Cpu, int Gpu, int Fan1, int Fan2, int Duty1, int Duty2);
