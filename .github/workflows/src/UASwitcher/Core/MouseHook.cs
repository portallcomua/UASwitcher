using System.Runtime.InteropServices;

namespace UASwitcher.Core;

public sealed class MouseHook : IDisposable
{
    private const int WhMouseLl = 14;
    private const int WmLButtonDown = 0x0201, WmRButtonDown = 0x0204, WmMButtonDown = 0x0207, WmXButtonDown = 0x020B;
    [StructLayout(LayoutKind.Sequential)] private struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct MouseData { public Point Point; public uint MouseDataValue, Flags, Time; public nuint ExtraInfo; }
    [DllImport("user32.dll", SetLastError = true)] private static extern nint SetWindowsHookEx(int id, HookProc callback, nint module, uint thread);
    [DllImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool UnhookWindowsHookEx(nint hook);
    [DllImport("user32.dll")] private static extern nint CallNextHookEx(nint hook, int code, nint wParam, nint lParam);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern nint GetModuleHandle(string? name);

    private delegate nint HookProc(int code, nint wParam, nint lParam);
    private readonly HookProc _callback;
    private nint _hook;
    public event EventHandler? Clicked;

    public MouseHook() { _callback = Callback; }

    public void Start()
    {
        if (_hook != 0) return;
        _hook = SetWindowsHookEx(WhMouseLl, _callback, GetModuleHandle(null), 0);
        if (_hook == 0)
            _hook = SetWindowsHookEx(WhMouseLl, _callback, 0, 0);
        if (_hook == 0)
            throw new InvalidOperationException("Unable to install mouse hook: " + Marshal.GetLastWin32Error());
    }

    private nint Callback(int code, nint wParam, nint lParam)
    {
        try
        {
            if (code >= 0 && (wParam == WmLButtonDown || wParam == WmRButtonDown || wParam == WmMButtonDown || wParam == WmXButtonDown))
                Clicked?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            HookDiagnostics.Record("MOUSE_ERR", ex.Message);
        }
        return CallNextHookEx(_hook, code, wParam, lParam);
    }

    public void Dispose()
    {
        if (_hook != 0)
        {
            UnhookWindowsHookEx(_hook);
            _hook = 0;
        }
        GC.SuppressFinalize(this);
    }
}
