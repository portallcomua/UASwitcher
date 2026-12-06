using UASwitcher.Native;
namespace UASwitcher.Core;
public static class TextReplacer
{
    public static bool TryReplace(nint expectedForeground,nint expectedFocus,string original,string replacement,int suffixLength,int currentLayout,int targetLayout)
    {
        if(string.IsNullOrEmpty(original)||original.Length>256||suffixLength<0||suffixLength>24)return false;
        if(Win32Input.ForegroundWindow()!=expectedForeground||Win32Input.FocusedWindow(expectedForeground)!=expectedFocus)return false;
        if(PrivacyGuard.IsPrivateOrExcluded())return false;
        if(!Win32Input.SwitchLayout(expectedFocus,targetLayout))return false;
        if(Win32Input.ReplaceText(original.Length,suffixLength,replacement))return true;
        Win32Input.SwitchLayout(expectedFocus,currentLayout);
        return false;
    }

    public static bool TryUndo(nint expectedForeground,nint expectedFocus,string original,string corrected,int suffixLength,int restoreLayout)
    {
        if(string.IsNullOrEmpty(corrected)||corrected.Length>256||suffixLength<0||suffixLength>24)return false;
        if(Win32Input.ForegroundWindow()!=expectedForeground||Win32Input.FocusedWindow(expectedForeground)!=expectedFocus)return false;
        if(PrivacyGuard.IsPrivateOrExcluded())return false;
        if(!Win32Input.SwitchLayout(expectedFocus,restoreLayout))return false;
        return Win32Input.ReplaceText(corrected.Length,suffixLength+1,original);
    }
}
