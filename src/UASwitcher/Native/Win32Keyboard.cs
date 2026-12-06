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
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern int ToUnicodeEx(uint virtualKey,uint scanCode,byte[] keyState,[Out,MarshalAs(UnmanagedType.LPWStr)] char[] buffer,int bufferSize,uint flags,nint keyboardLayout);
    internal delegate nint HookProc(int code,nint wParam,nint lParam);
}
