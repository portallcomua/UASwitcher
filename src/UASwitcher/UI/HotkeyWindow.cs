using System.Runtime.InteropServices;
namespace UASwitcher.UI;

/// <summary>Global Ctrl+Shift+J hotkey for explicitly requested selected-text correction.</summary>
internal sealed class HotkeyWindow : NativeWindow, IDisposable
{
    private const int WmHotkey = 0x0312;
    private const int HotkeyId = 0x5541;
    private const uint ModControl = 0x0002, ModShift = 0x0004;
    private const uint VkJ = 0x4A;
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(nint hwnd, int id, uint modifiers, uint key);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(nint hwnd, int id);
    public event Action? HotkeyPressed;

    public HotkeyWindow()
    {
        var cp = new CreateParams { Caption = "UASwitcher.ManualCorrection", Parent = new nint(-3) };
        CreateHandle(cp);
        if (!RegisterHotKey(Handle, HotkeyId, ModControl | ModShift, VkJ))
        {
            DestroyHandle();
            throw new InvalidOperationException("Could not register Ctrl+Shift+J. The hotkey may already be in use.");
        }
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmHotkey && m.WParam.ToInt32() == HotkeyId) HotkeyPressed?.Invoke();
        base.WndProc(ref m);
    }
    public void Dispose()
    {
        if (Handle != 0) { UnregisterHotKey(Handle, HotkeyId); DestroyHandle(); }
        GC.SuppressFinalize(this);
    }
}
