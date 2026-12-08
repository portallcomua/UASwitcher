using System.Diagnostics;
using System.Runtime.InteropServices;

namespace UASwitcher.Core;

public static class PrivacyGuard
{
    private const int GwlStyle = -16;
    private const long EsPassword = 0x20;
    private static readonly string[] PrivateTitleKeywords =
    {
        "Privat24", "Приват24", "Monobank", "monobank", "Ощадбанк", "Oschadbank",
        "Sense Bank", "Raiffeisen", "PUMB", "Укрсиббанк", "Укргазбанк", "OTP Bank",
        "Incognito", "InPrivate", "Private Browsing", "Анонімний перегляд"
    };

    private static readonly HashSet<string> BlockedProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "UASwitcher", "KeePass", "KeePassXC", "1Password", "1password", "Bitwarden", "LastPass"
    };

    private static readonly object CacheLock = new();
    private static nint _cachedForeground;
    private static nint _cachedFocus;
    private static long _cachedTimestampMs;
    private static bool _cachedResult;
    private static dynamic? _uiAutomation;
    private static bool _uiAutomationInitAttempted;

    [StructLayout(LayoutKind.Sequential)]
    private struct GuiThreadInfo
    {
        public int cbSize;
        public uint flags;
        public nint hwndActive, hwndFocus, hwndCapture, hwndMenuOwner, hwndMoveSize, hwndCaret;
        public Rect rcCaret;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")] private static extern bool GetGUIThreadInfo(uint idThread, ref GuiThreadInfo info);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint hwnd, out uint processId);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(nint hwnd, System.Text.StringBuilder text, int max);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern nint GetWindowLongPtr(nint hwnd, int index);

    private static bool IsUiAutomationPasswordField()
    {
        try
        {
            if (!_uiAutomationInitAttempted)
            {
                _uiAutomationInitAttempted = true;
                var type = Type.GetTypeFromProgID("UIAutomationClient.CUIAutomation");
                if (type is not null) _uiAutomation = Activator.CreateInstance(type);
            }
            if (_uiAutomation is null) return false;
            dynamic element = _uiAutomation.GetFocusedElement();
            object value = element.GetCurrentPropertyValue(30019);
            return value is bool isPassword && isPassword;
        }
        catch { return false; }
    }

    public static bool IsPrivateOrExcluded()
    {
        var foreground = GetForegroundWindow();
        if (foreground == 0) return true;

        var thread = GetWindowThreadProcessId(foreground, out var pid);
        var info = new GuiThreadInfo { cbSize = Marshal.SizeOf<GuiThreadInfo>() };
        var focus = GetGUIThreadInfo(thread, ref info) && info.hwndFocus != 0 ? info.hwndFocus : foreground;
        var now = Environment.TickCount64;

        lock (CacheLock)
        {
            if (foreground == _cachedForeground && focus == _cachedFocus && now - _cachedTimestampMs < 250)
                return _cachedResult;
        }

        var result = EvaluateUncached(foreground, focus, pid);
        lock (CacheLock)
        {
            _cachedForeground = foreground;
            _cachedFocus = focus;
            _cachedTimestampMs = now;
            _cachedResult = result;
        }
        return result;
    }

    private static bool EvaluateUncached(nint foreground, nint focus, uint pid)
    {
        try
        {
            using var process = Process.GetProcessById((int)pid);
            if (BlockedProcesses.Contains(process.ProcessName)) return true;
        }
        catch { return true; }

        var title = new System.Text.StringBuilder(512);
        GetWindowText(foreground, title, title.Capacity);
        var t = title.ToString();
        if (PrivateTitleKeywords.Any(x => t.Contains(x, StringComparison.OrdinalIgnoreCase))) return true;

        if (focus != 0)
        {
            var style = GetWindowLongPtr(focus, GwlStyle).ToInt64();
            if ((style & EsPassword) != 0) return true;
        }

        return IsUiAutomationPasswordField();
    }
}
