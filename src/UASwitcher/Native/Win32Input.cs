using System.Runtime.InteropServices;

namespace UASwitcher.Native;

internal static class Win32Input
{
    private const uint InputKeyboard = 1, KeyUp = 2, Unicode = 4, KlfActivate = 1, WmInputLangChangeRequest = 0x0050;
    private const uint GaRoot = 2;
    private const ushort VkBack = 0x08, VkLeft = 0x25, VkRight = 0x27, VkReturn = 0x0D;
    internal static readonly nuint ExtraTagValue = 0x55415357;
    private static readonly nuint ExtraTag = ExtraTagValue;
    private static readonly ushort[] ModifierKeys = { 0xA0, 0xA1, 0xA2, 0xA3, 0xA4, 0xA5, 0x10, 0x11, 0x12 };

    [StructLayout(LayoutKind.Sequential)] private struct KeyboardInput { public ushort Vk, Scan; public uint Flags, Time; public nuint ExtraInfo; }
    [StructLayout(LayoutKind.Sequential)] private struct MouseInput { public int X, Y; public uint MouseData, Flags, Time; public nuint ExtraInfo; }
    [StructLayout(LayoutKind.Explicit)] private struct InputUnion { [FieldOffset(0)] public KeyboardInput Keyboard; [FieldOffset(0)] public MouseInput Mouse; }
    [StructLayout(LayoutKind.Sequential)] private struct Input { public uint Type; public InputUnion Data; }
    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct GuiThreadInfo { public int Size; public uint Flags; public nint Active, Focus, Capture, MenuOwner, MoveSize, Caret; public Rect CaretRect; }

    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern nint GetAncestor(nint hwnd, uint gaFlags);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);
    [DllImport("user32.dll")] private static extern bool GetGUIThreadInfo(uint thread, ref GuiThreadInfo info);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint LoadKeyboardLayout(string klid, uint flags);
    [DllImport("user32.dll")] private static extern nint GetKeyboardLayout(uint thread);
    [DllImport("user32.dll")] private static extern int GetKeyboardLayoutList(int nBuff, [Out] nint[]? lpList);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool PostMessage(nint hwnd, uint msg, nint wParam, nint lParam);
    [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint count, Input[] inputs, int size);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);

    internal static nint ForegroundWindow() => GetForegroundWindow();

    internal static nint FocusedWindow(nint foreground)
    {
        var info = new GuiThreadInfo { Size = Marshal.SizeOf<GuiThreadInfo>() };
        if (GetGUIThreadInfo(0, ref info) && info.Focus != 0)
            return info.Focus;
        if (foreground != 0)
        {
            var thread = GetWindowThreadProcessId(foreground, out _);
            if (GetGUIThreadInfo(thread, ref info) && info.Focus != 0)
                return info.Focus;
        }
        return foreground;
    }

    internal static bool IsControlDown() => GetAsyncKeyState(0x11) < 0;
    internal static bool IsShiftDown() => GetAsyncKeyState(0x10) < 0;

    internal static int CurrentLayoutId(nint hwnd)
    {
        var focus = FocusedWindow(hwnd);
        if (focus != 0)
        {
            var focusThread = GetWindowThreadProcessId(focus, out _);
            if (focusThread != 0)
            {
                var hkl = GetKeyboardLayout(focusThread);
                if (hkl != 0) return unchecked((int)(long)hkl) & 0xffff;
            }
        }

        if (hwnd != 0)
        {
            var thread = GetWindowThreadProcessId(hwnd, out _);
            if (thread != 0)
            {
                var hkl = GetKeyboardLayout(thread);
                if (hkl != 0) return unchecked((int)(long)hkl) & 0xffff;
            }
        }

        return unchecked((int)(long)GetKeyboardLayout(0)) & 0xffff;
    }

    internal static string GetInstalledLayoutsSummary()
    {
        var count = GetKeyboardLayoutList(0, null);
        if (count <= 0) return "(не вдалося отримати список)";
        var list = new nint[count];
        var loaded = GetKeyboardLayoutList(count, list);
        var parts = new List<string>(loaded);
        for (var i = 0; i < loaded; i++)
        {
            var id = unchecked((int)(long)list[i]) & 0xffff;
            var family = Core.LayoutMapper.GetLayoutFamily(id);
            parts.Add($"0x{id:X4}" + (family == "" ? "" : $" ({family})"));
        }
        return string.Join(", ", parts);
    }

    internal static nint FindInstalledHkl(int layoutId)
    {
        var targetPrimary = layoutId & 0x03FF;
        var count = GetKeyboardLayoutList(0, null);
        if (count > 0)
        {
            var list = new nint[count];
            var loaded = GetKeyboardLayoutList(count, list);
            for (var i = 0; i < loaded; i++)
            {
                if ((unchecked((int)(long)list[i]) & 0xffff) == (layoutId & 0xffff))
                    return list[i];
            }
            for (var i = 0; i < loaded; i++)
            {
                if ((unchecked((int)(long)list[i]) & 0x03FF) == targetPrimary)
                    return list[i];
            }
        }
        var klid = targetPrimary switch { 0x22 => "00000422", 0x09 => "00000409", _ => "" };
        return klid == "" ? 0 : LoadKeyboardLayout(klid, KlfActivate);
    }

    internal static bool SwitchLayout(nint focus, int layoutId)
    {
        var hkl = FindInstalledHkl(layoutId);
        if (hkl == 0) return false;
        var fg = ForegroundWindow();
        var target = focus != 0 ? focus : fg;
        if (target == 0) return false;

        var root = GetAncestor(target, GaRoot);
        var anyOk = false;
        if (PostMessage(target, WmInputLangChangeRequest, 0, hkl)) anyOk = true;
        if (root != 0 && root != target && PostMessage(root, WmInputLangChangeRequest, 0, hkl)) anyOk = true;
        if (fg != 0 && fg != target && fg != root && PostMessage(fg, WmInputLangChangeRequest, 0, hkl)) anyOk = true;
        return anyOk;
    }

    internal static bool SendUnicodeChar(char ch)
    {
        var items = new List<Input>(4);
        ReleaseActiveModifiers(items);
        AddUnicode(items, ch, false);
        AddUnicode(items, ch, true);
        var sent = SendInput((uint)items.Count, items.ToArray(), Marshal.SizeOf<Input>());
        if (sent != items.Count)
            Core.HookDiagnostics.Record("SENDINPUT_CHAR_FAIL", $"sent={sent}/{items.Count} err={Marshal.GetLastWin32Error()}");
        return sent == items.Count;
    }

    internal static bool ReplaceText(int deleteCount, int suffixCount, string replacement, char? trailingChar = null)
    {
        var items = new List<Input>();
        ReleaseActiveModifiers(items);
        for (var i = 0; i < suffixCount; i++) AddKey(items, VkLeft);
        for (var i = 0; i < deleteCount; i++) AddKey(items, VkBack);
        foreach (var ch in replacement)
        {
            AddUnicode(items, ch, false);
            AddUnicode(items, ch, true);
        }
        if (trailingChar is char tc)
        {
            if (tc == '\r' || tc == '\n') AddKey(items, VkReturn);
            else { AddUnicode(items, tc, false); AddUnicode(items, tc, true); }
        }
        for (var i = 0; i < suffixCount; i++) AddKey(items, VkRight);
        if (items.Count == 0) return true;
        var sent = SendInput((uint)items.Count, items.ToArray(), Marshal.SizeOf<Input>());
        if (sent != items.Count)
        {
            Core.HookDiagnostics.Record("SENDINPUT_FAIL", $"sent={sent}/{items.Count} err={Marshal.GetLastWin32Error()}");
            return false;
        }
        return true;
    }

    private static void ReleaseActiveModifiers(List<Input> items)
    {
        foreach (var vk in ModifierKeys)
        {
            if (GetAsyncKeyState(vk) < 0)
            {
                items.Add(new Input
                {
                    Type = InputKeyboard,
                    Data = new InputUnion { Keyboard = new KeyboardInput { Vk = vk, Flags = KeyUp, ExtraInfo = ExtraTag } }
                });
            }
        }
    }

    private static void AddKey(List<Input> items, ushort vk)
    {
        items.Add(new Input { Type = InputKeyboard, Data = new InputUnion { Keyboard = new KeyboardInput { Vk = vk, ExtraInfo = ExtraTag } } });
        items.Add(new Input { Type = InputKeyboard, Data = new InputUnion { Keyboard = new KeyboardInput { Vk = vk, Flags = KeyUp, ExtraInfo = ExtraTag } } });
    }

    private static void AddUnicode(List<Input> items, char ch, bool up)
    {
        items.Add(new Input { Type = InputKeyboard, Data = new InputUnion { Keyboard = new KeyboardInput { Scan = ch, Flags = Unicode | (up ? KeyUp : 0), ExtraInfo = ExtraTag } } });
    }
}
