using System.Runtime.InteropServices;
using WF = System.Windows.Forms;

namespace CoolCurve;

// Message-only window that receives the global Ctrl+Alt+F hotkey.
sealed class Hotkey : WF.NativeWindow, IDisposable
{
    const int Id = 1, WmHotkey = 0x0312;
    const uint Alt = 0x1, Control = 0x2, NoRepeat = 0x4000;
    readonly Action _pressed;
    bool _on;

    public Hotkey(Action pressed)
    {
        _pressed = pressed;
        CreateHandle(new WF.CreateParams { Parent = -3 }); // HWND_MESSAGE
    }

    // False when another program already owns the keys.
    public bool Enable(bool on)
    {
        if (_on) UnregisterHotKey(Handle, Id);
        _on = on && RegisterHotKey(Handle, Id, Control | Alt | NoRepeat, (uint)WF.Keys.F);
        return _on == on;
    }

    protected override void WndProc(ref WF.Message m)
    {
        if (m.Msg == WmHotkey && m.WParam == Id) _pressed();
        else base.WndProc(ref m);
    }

    public void Dispose()
    {
        Enable(false);
        DestroyHandle();
    }

    [DllImport("user32.dll")]
    static extern bool RegisterHotKey(nint hWnd, int id, uint modifiers, uint vk);

    [DllImport("user32.dll")]
    static extern bool UnregisterHotKey(nint hWnd, int id);
}
