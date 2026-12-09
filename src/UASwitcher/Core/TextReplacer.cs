using UASwitcher.Native;

namespace UASwitcher.Core;

public static class TextReplacer
{
    public static bool TryReplace(
        nint expectedForeground, nint expectedFocus,
        string original, string replacement, int suffixLength,
        int currentLayout, int targetLayout, char? trailingChar = null)
    {
        if (string.IsNullOrEmpty(original) || original.Length > 256 || suffixLength < 0 || suffixLength > 24)
            return false;
        if (Win32Input.ForegroundWindow() != expectedForeground)
            return false;
        if (PrivacyGuard.IsPrivateOrExcluded()) return false;

        // Best-effort OS layout switch; never abort text replacement if PostMessage is blocked or delayed.
        var switchOk = Win32Input.SwitchLayout(expectedFocus, targetLayout);
        if (!switchOk)
            HookDiagnostics.Record("SWITCH_WARN", $"SwitchLayout target=0x{targetLayout:X4} returned false (proceeding with SendInput)");

        if (Win32Input.ReplaceText(original.Length, suffixLength, replacement, trailingChar))
            return true;

        Win32Input.SwitchLayout(expectedFocus, currentLayout);
        return false;
    }

    public static bool TryUndo(
        nint expectedForeground, nint expectedFocus,
        string original, string corrected, int suffixLength,
        int restoreLayout, int trailingCount = 1, char? originalTrailing = null)
    {
        if (string.IsNullOrEmpty(corrected) || corrected.Length > 256 || suffixLength < 0 || suffixLength > 24)
            return false;
        if (Win32Input.ForegroundWindow() != expectedForeground)
            return false;
        if (PrivacyGuard.IsPrivateOrExcluded()) return false;

        Win32Input.SwitchLayout(expectedFocus, restoreLayout);
        var deleteLen = corrected.Length + Math.Max(0, trailingCount);
        var restoreText = originalTrailing is char ot && ot != '\r' && ot != '\n'
            ? original + ot
            : original;
        return Win32Input.ReplaceText(deleteLen, suffixLength, restoreText, originalTrailing is '\r' or '\n' ? '\r' : null);
    }
}
