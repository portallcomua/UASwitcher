using System.Runtime.InteropServices;
using System.Text;

namespace UASwitcher.Core;

public static class PrivacyGuard
{
    private const int GwlStyle = -16;
    private const long EsPassword = 0x20;
    private const uint ProcessQueryLimitedInformation = 0x1000;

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

    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetGUIThreadInfo(uint idThread, ref GuiThreadInfo info);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint hwnd, out uint processId);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(nint hwnd, StringBuilder text, int max);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(nint hwnd, StringBuilder className, int max);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern nint GetWindowLongPtr(nint hwnd, int index);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern nint OpenProcess(uint dwDesiredAccess, [MarshalAs(UnmanagedType.Bool)] bool bInheritHandle, uint dwProcessId);
    [DllImport("kernel32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool CloseHandle(nint hObject);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryFullProcessImageName(nint hProcess, uint dwFlags, StringBuilder lpExeName, ref int lpdwSize);

    public static string GetProcessName(uint pid)
    {
        if (pid == 0) return "";
        var handle = OpenProcess(ProcessQueryLimitedInformation, false, pid);
        if (handle == 0) return "";
        try
        {
            var sb = new StringBuilder(260);
            var size = sb.Capacity;
            if (!QueryFullProcessImageName(handle, 0, sb, ref size) || size <= 0)
                return "";
            return Path.GetFileNameWithoutExtension(sb.ToString(0, size));
        }
        catch
        {
            return "";
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    public static string GetForegroundProcessName()
    {
        var fg = GetForegroundWindow();
        if (fg == 0) return "";
        var info = new GuiThreadInfo { cbSize = Marshal.SizeOf<GuiThreadInfo>() };
        var focus = GetGUIThreadInfo(0, ref info) && info.hwndFocus != 0 ? info.hwndFocus : fg;
        GetWindowThreadProcessId(focus, out var pid);
        var name = GetProcessName(pid);
        if (string.IsNullOrEmpty(name) && focus != fg)
        {
            GetWindowThreadProcessId(fg, out var fgPid);
            name = GetProcessName(fgPid);
        }
        return name;
    }

    public static bool IsPrivateOrExcluded()
    {
        var foreground = GetForegroundWindow();
        if (foreground == 0) return true;

        var info = new GuiThreadInfo { cbSize = Marshal.SizeOf<GuiThreadInfo>() };
        nint focus;
        if (GetGUIThreadInfo(0, ref info) && info.hwndFocus != 0)
        {
            focus = info.hwndFocus;
        }
        else
        {
            var thread = GetWindowThreadProcessId(foreground, out _);
            focus = GetGUIThreadInfo(thread, ref info) && info.hwndFocus != 0 ? info.hwndFocus : foreground;
        }

        GetWindowThreadProcessId(foreground, out var fgPid);
        GetWindowThreadProcessId(focus, out var focusPid);
        var now = Environment.TickCount64;

        lock (CacheLock)
        {
            if (foreground == _cachedForeground && focus == _cachedFocus && now - _cachedTimestampMs < 250)
                return _cachedResult;
        }

        var result = EvaluateUncached(foreground, focus, fgPid, focusPid);
        lock (CacheLock)
        {
            _cachedForeground = foreground;
            _cachedFocus = focus;
            _cachedTimestampMs = now;
            _cachedResult = result;
        }
        return result;
    }

    private static bool EvaluateUncached(nint foreground, nint focus, uint fgPid, uint focusPid)
    {
        var fgProc = GetProcessName(fgPid);
        if (!string.IsNullOrEmpty(fgProc) && BlockedProcesses.Contains(fgProc))
            return true;

        if (focusPid != 0 && focusPid != fgPid)
        {
            var focusProc = GetProcessName(focusPid);
            if (!string.IsNullOrEmpty(focusProc) && BlockedProcesses.Contains(focusProc))
                return true;
        }

        var title = new StringBuilder(512);
        if (GetWindowText(foreground, title, title.Capacity) > 0)
        {
            var t = title.ToString();
            if (PrivateTitleKeywords.Any(x => t.Contains(x, StringComparison.OrdinalIgnoreCase)))
                return true;
        }

        if (focus != 0)
        {
            var cls = new StringBuilder(128);
            if (GetClassName(focus, cls, cls.Capacity) > 0)
            {
                var className = cls.ToString();
                if (className.Contains("Edit", StringComparison.OrdinalIgnoreCase) ||
                    className.Contains("TextBox", StringComparison.OrdinalIgnoreCase))
                {
                    var style = GetWindowLongPtr(focus, GwlStyle).ToInt64();
                    if ((style & EsPassword) != 0)
                        return true;
                }
            }
        }

        return false;
    }
}
