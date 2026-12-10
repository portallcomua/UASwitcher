using System.Runtime.InteropServices;
using UASwitcher.Native;

namespace UASwitcher.Core;

public sealed class KeyboardHook : IDisposable
{
    private readonly Win32Keyboard.HookProc _callback;
    private nint _hook;
    private bool _recordedFirstKey;

    public event EventHandler<KeyStroke>? KeyPressed;

    public KeyboardHook()
    {
        _callback = HookCallback;
    }

    public void Start()
    {
        if (_hook != 0) return;
        var module = Win32Keyboard.GetModuleHandle(null);
        _hook = Win32Keyboard.SetWindowsHookEx(Win32Keyboard.WhKeyboardLl, _callback, module, 0);
        if (_hook == 0)
        {
            var err = Marshal.GetLastWin32Error();
            _hook = Win32Keyboard.SetWindowsHookEx(Win32Keyboard.WhKeyboardLl, _callback, 0, 0);
            if (_hook == 0)
            {
                err = Marshal.GetLastWin32Error();
                HookDiagnostics.HookInstalled = false;
                HookDiagnostics.HookError = $"Win32 Error {err}";
                HookDiagnostics.Record("HOOK_FAIL", HookDiagnostics.HookError);
                throw new InvalidOperationException("Unable to install the low-level keyboard hook: " + err);
            }
        }

        HookDiagnostics.HookInstalled = true;
        HookDiagnostics.HookError = "";
        HookDiagnostics.Record("HOOK_OK", "WH_KEYBOARD_LL installed");
    }

    private nint HookCallback(int code, nint wParam, nint lParam)
    {
        if (code >= 0 && (wParam == Win32Keyboard.WmKeyDown || wParam == Win32Keyboard.WmSysKeyDown))
        {
            try
            {
                var data = Marshal.PtrToStructure<Win32Keyboard.KbdLlHookStruct>(lParam);
                var injected = (data.Flags & Win32Keyboard.LlkhfInjected) != 0
                               || data.VkCode == Win32Keyboard.VkPacket
                               || data.ExtraInfo == Win32Input.ExtraTagValue;
                if (!injected)
                {
                    var hkl = ResolveFocusedKeyboardLayout();
                    var state = new byte[256];
                    Win32Keyboard.FillKeyboardState(state);
                    var chars = new char[8];
                    var count = Win32Keyboard.ToUnicodeEx(
                        data.VkCode, data.ScanCode, state, chars, chars.Length,
                        Win32Keyboard.ToUnicodeNoStateChange, hkl);
                    char? ch = count > 0 ? chars[0] : null;
                    var id = unchecked((int)(long)hkl) & 0xffff;
                    if (!_recordedFirstKey)
                    {
                        _recordedFirstKey = true;
                        HookDiagnostics.Record("FIRST_KEY", $"vk=0x{data.VkCode:X2} hkl=0x{id:X4} charOk={ch.HasValue}");
                    }
                    var stroke = new KeyStroke(data.VkCode, data.ScanCode, data.Flags, id, ch, false);
                    KeyPressed?.Invoke(this, stroke);
                    if (stroke.Handled) return (nint)1;
                }
            }
            catch (Exception ex)
            {
                HookDiagnostics.Record("HOOK_ERR", $"{ex.GetType().Name}: {ex.Message}");
            }
        }
        return Win32Keyboard.CallNextHookEx(_hook, code, wParam, lParam);
    }

    private static nint ResolveFocusedKeyboardLayout()
    {
        var gui = new Win32Keyboard.GuiThreadInfo { Size = Marshal.SizeOf<Win32Keyboard.GuiThreadInfo>() };
        if (Win32Keyboard.GetGUIThreadInfo(0, ref gui) && gui.Focus != 0)
        {
            var focusThread = Win32Keyboard.GetWindowThreadProcessId(gui.Focus, out _);
            if (focusThread != 0)
            {
                var focusHkl = Win32Keyboard.GetKeyboardLayout(focusThread);
                if (focusHkl != 0) return focusHkl;
            }
        }

        var fg = Win32Keyboard.GetForegroundWindow();
        if (fg != 0)
        {
            var fgThread = Win32Keyboard.GetWindowThreadProcessId(fg, out _);
            if (fgThread != 0)
            {
                var fgHkl = Win32Keyboard.GetKeyboardLayout(fgThread);
                if (fgHkl != 0) return fgHkl;
            }
        }

        return Win32Keyboard.GetKeyboardLayout(0);
    }

    public void Dispose()
    {
        if (_hook != 0)
        {
            Win32Keyboard.UnhookWindowsHookEx(_hook);
            _hook = 0;
        }
        HookDiagnostics.HookInstalled = false;
        GC.SuppressFinalize(this);
    }
}
