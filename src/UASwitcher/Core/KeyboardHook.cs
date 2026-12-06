using System.Runtime.InteropServices;
using UASwitcher.Native;
namespace UASwitcher.Core;
public sealed class KeyboardHook : IDisposable
{
    private readonly Win32Keyboard.HookProc _callback;
    private nint _hook;
    public event EventHandler<KeyStroke>? KeyPressed;
    public KeyboardHook(){_callback=HookCallback;}
    public void Start()
    {
        if(_hook!=0)return;
        _hook=Win32Keyboard.SetWindowsHookEx(Win32Keyboard.WhKeyboardLl,_callback,Win32Keyboard.GetModuleHandle(null),0);
        if(_hook==0)throw new InvalidOperationException("Unable to install the low-level keyboard hook: "+Marshal.GetLastWin32Error());
    }
    private nint HookCallback(int code,nint wParam,nint lParam)
    {
        if(code>=0&&(wParam==Win32Keyboard.WmKeyDown||wParam==Win32Keyboard.WmSysKeyDown))
        {
            var data=Marshal.PtrToStructure<Win32Keyboard.KbdLlHookStruct>(lParam);
            var injected=(data.Flags&Win32Keyboard.LlkhfInjected)!=0;
            if(!injected)
            {
                var hwnd=Win32Keyboard.GetForegroundWindow();
                var thread=Win32Keyboard.GetWindowThreadProcessId(hwnd,out _);
                var hkl=Win32Keyboard.GetKeyboardLayout(thread);
                var state=new byte[256]; Win32Keyboard.FillKeyboardState(state);
                var chars=new char[8];
                var count=Win32Keyboard.ToUnicodeEx(data.VkCode,data.ScanCode,state,chars,chars.Length,0,hkl);
                char? ch=count>0?chars[0]:null;
                var id=unchecked((int)(long)hkl)&0xffff;
                var stroke=new KeyStroke(data.VkCode,data.ScanCode,data.Flags,id,ch,false);
                try{KeyPressed?.Invoke(this,stroke);}catch{}
                if(stroke.Handled)return (nint)1;
            }
        }
        return Win32Keyboard.CallNextHookEx(_hook,code,wParam,lParam);
    }
    public void Dispose(){if(_hook!=0){Win32Keyboard.UnhookWindowsHookEx(_hook);_hook=0;}GC.SuppressFinalize(this);}
}
