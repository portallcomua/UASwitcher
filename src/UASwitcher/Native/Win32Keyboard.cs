using System.Runtime.InteropServices;
namespace UASwitcher.Native;
internal static class Win32Keyboard
{
    internal const int WhKeyboardLl=13, WmKeyDown=0x0100, WmSysKeyDown=0x0104;
    internal const uint LlkhfInjected=0x10, MapVkVkToVscEx=0x04;
    [StructLayout(LayoutKind.Sequential)] internal struct KbdLlHookStruct { public uint VkCode; public uint ScanCode; public uint Flags; public uint Time; public nuint ExtraInfo; }
    [DllImport("user32.dll",SetLastError=true)] internal static extern nint SetWindowsHookEx(int idHook, HookProc callback, nint module, uint threadId);
    [DllImport("user32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] internal static extern bool UnhookWindowsHookEx(nint hook);
    [DllImport("user32.dll")] internal static extern nint CallNextHookEx(nint hook,int code,nint wParam,nint lParam);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] internal static extern nint GetModuleHandle(string? name);
    [DllImport("user32.dll")] internal static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(nint hwnd,out uint processId);
    [DllImport("user32.dll")] internal static extern nint GetKeyboardLayout(uint threadId);
    [DllImport("user32.dll")] [return:MarshalAs(UnmanagedType.Bool)] internal static extern bool GetKeyboardState(byte[] state);
    [DllImport("user32.dll")] internal static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] internal static extern short GetKeyState(int key);
    internal static void FillKeyboardState(byte[] state)
    {
        GetKeyboardState(state);
        foreach(var key in new[]{0x10,0x11,0x12,0xA0,0xA1,0xA2,0xA3,0xA4,0xA5})
            state[key]=(byte)(GetAsyncKeyState(key)<0?0x80:0);
        state[0x14]=(byte)(GetKeyState(0x14)&1);
        state[0x90]=(byte)(GetKeyState(0x90)&1);
        state[0x91]=(byte)(GetKeyState(0x91)&1);
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern int ToUnicodeEx(uint virtualKey,uint scanCode,byte[] keyState,[Out,MarshalAs(UnmanagedType.LPWStr)] char[] buffer,int bufferSize,uint flags,nint keyboardLayout);
    internal delegate nint HookProc(int code,nint wParam,nint lParam);
}
