using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace CoolCurve;

interface IEcPort : IDisposable
{
    byte Read(byte register);
    void Write(byte register, byte value);
}

// Standard ACPI embedded controller, reached through the separately installed PawnIO driver and its
// signed LpcACPIEC module. Neither is shipped with coolcurve.
sealed class PawnIoEc : IEcPort
{
    public const string ModuleName = "LpcACPIEC.bin";
    const uint LoadBinary = 41394u << 16 | 0x821 << 2, ExecuteFn = 41394u << 16 | 0x841 << 2;
    const ushort DataPort = 0x62, CommandPort = 0x66;
    const byte ReadCommand = 0x80, WriteCommand = 0x81, OutputFull = 1, InputFull = 2;

    readonly SafeFileHandle _device;
    readonly Mutex _mutex = new(false, @"Global\Access_EC"); // shared by hardware tools

    public PawnIoEc(string modulePath)
    {
        if (!File.Exists(modulePath))
            throw new IOException(L.T($"{ModuleName} bulunamadı. Yeri: {modulePath}", $"{ModuleName} was not found. Expected at: {modulePath}"));
        _device = CreateFile(@"\\?\GLOBALROOT\Device\PawnIO", 0xC0000000, 3, 0, 3, 0, 0);
        if (_device.IsInvalid)
            throw new IOException(L.T("PawnIO sürücüsü kurulu değil veya açılamadı (pawnio.eu).", "The PawnIO driver is not installed or could not be opened (pawnio.eu)."));
        Control(LoadBinary, File.ReadAllBytes(modulePath), []);
    }

    void Control(uint code, byte[] input, byte[] output)
    {
        if (!DeviceIoControl(_device, code, input, input.Length, output, output.Length, out _, 0))
            throw new IOException($"PawnIO: {new Win32Exception().Message}");
    }

    ulong Execute(string function, int results, params ulong[] cells)
    {
        var input = new byte[32 + cells.Length * 8];
        Encoding.ASCII.GetBytes(function, input);
        Buffer.BlockCopy(cells, 0, input, 32, cells.Length * 8);
        var output = new byte[results * 8];
        Control(ExecuteFn, input, output);
        return results > 0 ? BitConverter.ToUInt64(output) : 0;
    }

    byte In(ushort port) => (byte)Execute("ioctl_pio_read", 1, port);
    void Out(ushort port, byte value) => Execute("ioctl_pio_write", 0, port, value);

    void WaitFor(byte flag, bool set)
    {
        var clock = Stopwatch.StartNew();
        while ((In(CommandPort) & flag) != 0 != set)
            if (clock.ElapsedMilliseconds > 100)
                throw new IOException(L.T("Gömülü denetleyici yanıt vermedi.", "The embedded controller did not answer."));
    }

    void Send(ushort port, byte value)
    {
        WaitFor(InputFull, false);
        Out(port, value);
    }

    T Locked<T>(Func<T> action)
    {
        for (var attempt = 1; ; attempt++)
        {
            var owned = false;
            try
            {
                try { owned = _mutex.WaitOne(1000); }
                catch (AbandonedMutexException) { owned = true; }
                if (!owned) throw new IOException(L.T("Başka bir program donanımı kullanıyor.", "Another program is using the hardware."));
                return action();
            }
            catch (IOException) when (attempt < 3) { }
            finally { if (owned) _mutex.ReleaseMutex(); }
        }
    }

    public byte Read(byte register) => Locked(() =>
    {
        Send(CommandPort, ReadCommand);
        Send(DataPort, register);
        WaitFor(OutputFull, true);
        return In(DataPort);
    });

    public void Write(byte register, byte value) => Locked(() =>
    {
        Send(CommandPort, WriteCommand);
        Send(DataPort, register);
        Send(DataPort, value);
        WaitFor(InputFull, false);
        return 0;
    });

    public void Dispose()
    {
        _device.Dispose();
        _mutex.Dispose();
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern SafeFileHandle CreateFile(string name, uint access, uint share, nint security, uint disposition, uint flags, nint template);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool DeviceIoControl(SafeFileHandle device, uint code, byte[] input, int inputSize, byte[] output, int outputSize, out int returned, nint overlapped);
}
