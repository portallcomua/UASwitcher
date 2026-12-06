using UASwitcher.Native;
using System.Windows.Forms;
namespace UASwitcher.Core;

public sealed class InputCaptureEngine : IDisposable
{
    private readonly KeyboardHook _hook = new();
    private readonly MouseHook _mouse = new();
    private readonly InputBuffer _buffer = new();
    private readonly CorrectionEngine _engine;
    private readonly BrainStore _brain;
    private readonly CloudAiService _cloudAi = new();
    private readonly object _stateLock = new();
    private UndoEntry? _undo;
    private nint _lastForeground, _lastFocus;
    private DateTime _lastInputUtc = DateTime.UtcNow;
    private DateTime _lastCloudRequestUtc = DateTime.MinValue;
    private long _inputSequence;
    private bool _paused, _isPro;
    public bool Paused { get => _paused; set { _paused = value; if (value) { _buffer.Clear(); _undo = null; } } }
    public bool AutoCorrectionEnabled { get; set; } = true;
    public event Action<string>? AlertRequested;
    public long InputSequence => Interlocked.Read(ref _inputSequence);

    public InputCaptureEngine(CorrectionEngine engine, BrainStore brain)
    {
        _engine = engine; _brain = brain;
        _hook.KeyPressed += OnKeyPressed; _mouse.Clicked += OnMouseClicked;
    }
    public void SetProActive(bool active) => _isPro = active;
    public void Start() { _hook.Start(); _mouse.Start(); }
    private void OnMouseClicked(object? sender, EventArgs e) { _buffer.Clear(); _undo = null; Interlocked.Increment(ref _inputSequence); }

    private void OnKeyPressed(object? sender, KeyStroke key)
    {
        if (Paused || !AutoCorrectionEnabled) return;
        var sequence = Interlocked.Increment(ref _inputSequence);
        var vk = (int)key.VirtualKey;
        if (DateTime.UtcNow - _lastInputUtc > TimeSpan.FromSeconds(30)) { _buffer.Clear(); _undo = null; }
        _lastInputUtc = DateTime.UtcNow;
        var ctrl = Win32Input.IsControlDown();
        if (_undo is not null)
        {
            var undoKey = vk == 0x13 || (ctrl && vk == 0x5A) || vk == 0x08;
            if (vk is 0x10 or 0x11 or 0x12) return;
            var previous = _undo; _undo = null;
            if (undoKey && TextReplacer.TryUndo(previous.Foreground, previous.Focus, previous.Original, previous.Corrected, previous.SuffixLength, previous.SourceLayoutId))
            {
                _brain.RegisterUndo(previous.Original, previous.SourceLayout, previous.TargetLayout);
                _buffer.Clear(); key.Handled = true; return;
            }
        }
        var foreground = Win32Input.ForegroundWindow();
        var focus = Win32Input.FocusedWindow(foreground);
        if (foreground != _lastForeground || focus != _lastFocus) { _buffer.Clear(); _lastForeground = foreground; _lastFocus = focus; }
        if (PrivacyGuard.IsPrivateOrExcluded()) { _buffer.Clear(); return; }
        if (vk == 0x08) { if (ctrl) _buffer.Clear(); else _buffer.Backspace(); return; }
        if (vk is 0x25 or 0x26 or 0x27 or 0x28 or 0x23 or 0x24 or 0x2e or 0x09 or 0x1b) { _buffer.Clear(); return; }
        if ((ctrl && (vk is 0x41 or 0x43 or 0x56 or 0x58 or 0x5A)) || (ctrl && Win32Input.IsShiftDown() && vk == 0x4A)) { _buffer.Clear(); return; }
        if (key.Character is not char ch || char.IsControl(ch)) return;
        if (char.IsWhiteSpace(ch) || (!IsWordChar(ch) && (char.IsPunctuation(ch) || char.IsSymbol(ch)))) { ProcessBuffer(foreground, focus, key.LayoutId, sequence); _buffer.Clear(); return; }
        _buffer.Add(key);
        if (_buffer.Text.Length > 256) _buffer.Clear();
    }

    private void ProcessBuffer(nint foreground, nint focus, int layoutId, long sequence)
    {
        var raw = _buffer.Text;
        if (string.IsNullOrWhiteSpace(raw) || TechnicalTokenFilter.ShouldBypass(raw)) return;
        var end = raw.Length; while (end > 0 && !IsWordChar(raw[end - 1])) end--;
        var start = end; while (start > 0 && IsWordChar(raw[start - 1])) start--;
        if (end <= start) return;
        var word = raw.Substring(start, end - start);
        var suffixLength = raw.Length - end;
        var result = _engine.Evaluate(word, layoutId);
        if (result.Action == "REPLACE")
        {
            ApplyReplacement(foreground, focus, word, result.Text, suffixLength, layoutId, result.TargetLayout, result.Source, result.Source == "USER_QUICK_REPLACE" ? layoutId : null);
        }
        else if (result.Action == "BLOCK_RU")
        {
            var blocked = TextReplacer.TryReplace(foreground, focus, word, "", suffixLength, layoutId, 0x0422);
            if (blocked) AlertRequested?.Invoke("Увага: UASwitcher не працює з мовою агресора. Розкладку перемкнено на українську.");
        }
        else if (result.Source == "NO_CONFIDENT_MATCH" && _isPro)
        {
            var settings = UserSettings.Load(AppPaths.Create().SettingsFile);
            if (settings.CloudAiEnabled && settings.CloudDataConsent && !string.IsNullOrWhiteSpace(settings.GeminiApiKeyProtected))
            {
                lock (_stateLock)
                {
                    if (DateTime.UtcNow - _lastCloudRequestUtc < TimeSpan.FromSeconds(2)) return;
                    _lastCloudRequestUtc = DateTime.UtcNow;
                }
                var previous = raw[..start];
                if (previous.Length > 100) previous = previous[^100..];
                _ = TryCloudCorrectionAsync(settings, foreground, focus, word, suffixLength, layoutId, previous, sequence);
            }
        }
    }

    private async Task TryCloudCorrectionAsync(UserSettings settings, nint foreground, nint focus,
        string word, int suffixLength, int layoutId, string previousWords, long sequence)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        try
        {
            var layout = layoutId == 0x0409 ? "EN" : layoutId == 0x0422 ? "UK" : "";
            if (layout == "") return;
            var result = await _cloudAi.CorrectAsync(settings, _isPro, layout, previousWords, word, manualSelection: false, ct: cts.Token);
            if (result is null) return;
            if (result.Action == "KEEP")
            {
                var target = layout == "EN" ? "UK" : "EN";
                _brain.Upsert(new BrainRule(word, layout, target, word, "KEEP", 1, "GEMINI_AI", false));
                return;
            }
            if (result.Action != "REPLACE") return;
            // Keep validated learning even when a newer keystroke/focus change makes replacement unsafe.
            if (Paused || sequence != Interlocked.Read(ref _inputSequence) ||
                Win32Input.ForegroundWindow() != foreground || Win32Input.FocusedWindow(foreground) != focus ||
                PrivacyGuard.IsPrivateOrExcluded())
            {
                _brain.Upsert(new BrainRule(word, layout, result.TargetLayout, result.CorrectedText, "REPLACE", 1, "GEMINI_AI", false));
                return;
            }
            var targetId = result.TargetLayout == "UK" ? 0x0422 : 0x0409;
            ApplyReplacement(foreground, focus, word, result.CorrectedText, suffixLength,
                layoutId, result.TargetLayout, "GEMINI_AI", targetId);
        }
        catch (OperationCanceledException) { }
        catch (Exception) { /* Cloud failures must never interrupt local typing. */ }
    }

    public async Task<bool> CorrectSelectionAsync()
    {
        if (!_isPro) { AlertRequested?.Invoke("Ручне AI-виправлення доступне в PRO."); return false; }
        var settings = UserSettings.Load(AppPaths.Create().SettingsFile);
        if (!settings.CloudAiEnabled || !settings.CloudDataConsent || string.IsNullOrWhiteSpace(settings.GeminiApiKeyProtected))
        { AlertRequested?.Invoke("Спочатку увімкніть Gemini AI та згоду на надсилання тексту в налаштуваннях PRO."); return false; }
        var foreground = Win32Input.ForegroundWindow();
        var focus = Win32Input.FocusedWindow(foreground);
        if (PrivacyGuard.IsPrivateOrExcluded()) return false;
        var layoutId = Win32Input.CurrentLayoutId(foreground);
        var layout = layoutId == 0x0409 ? "EN" : layoutId == 0x0422 ? "UK" : "";
        if (layout == "") return false;
        IDataObject? oldClipboard = null;
        try
        {
            oldClipboard = Clipboard.GetDataObject();
            await Task.Delay(120); // let the global hotkey modifiers release
            SendKeys.SendWait("^c");
            await Task.Delay(120);
            var selected = Clipboard.ContainsText(TextDataFormat.UnicodeText) ? Clipboard.GetText(TextDataFormat.UnicodeText) : "";
            if (oldClipboard is not null) Clipboard.SetDataObject(oldClipboard, true);
            else Clipboard.Clear();
            if (string.IsNullOrWhiteSpace(selected) || selected.Length > 512) return false;
            var sequence = InputSequence;
            var previous = selected.Length > 100 ? selected[..100] : selected;
            var result = await _cloudAi.CorrectAsync(settings, _isPro, layout, previous, selected, true);
            if (result is null || result.Action != "REPLACE") return false;
            if (sequence != InputSequence || Win32Input.ForegroundWindow() != foreground ||
                Win32Input.FocusedWindow(foreground) != focus || PrivacyGuard.IsPrivateOrExcluded()) return false;
            var targetLayoutId = result.TargetLayout == "UK" ? 0x0422 : 0x0409;
            if (!Win32Input.SwitchLayout(focus, targetLayoutId)) return false;
            Clipboard.SetText(result.CorrectedText, TextDataFormat.UnicodeText);
            SendKeys.SendWait("^v");
            await Task.Delay(150);
            _brain.Upsert(new BrainRule(selected, layout, result.TargetLayout, result.CorrectedText, "REPLACE", 1, "GEMINI_MANUAL", false));
            AlertRequested?.Invoke("Виділений текст виправлено за допомогою Gemini.");
            return true;
        }
        catch (Exception ex)
        {
            AlertRequested?.Invoke("Не вдалося виконати ручне AI-виправлення: " + ex.Message);
            return false;
        }
        finally
        {
            try { if (oldClipboard is not null) Clipboard.SetDataObject(oldClipboard, true); else Clipboard.Clear(); } catch { }
        }
    }

    private void ApplyReplacement(nint foreground, nint focus, string original, string corrected,
        int suffixLength, int sourceLayoutId, string targetLayout, string source, int? explicitTargetId = null)
    {
        var targetId = explicitTargetId ?? (targetLayout == "UK" ? 0x0422 : 0x0409);
        if (!TextReplacer.TryReplace(foreground, focus, original, corrected, suffixLength, sourceLayoutId, targetId)) return;
        var sourceLayout = sourceLayoutId == 0x0409 ? "EN" : "UK";
        _brain.Upsert(new BrainRule(original, sourceLayout, targetLayout, corrected, "REPLACE", 1, source, false));
        lock (_stateLock)
            _undo = new UndoEntry(foreground, focus, original, corrected, suffixLength, sourceLayoutId, sourceLayout, targetLayout);
    }

    private static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c == '\'' || c == '’' || c == '-';
    public void Dispose() { _hook.KeyPressed -= OnKeyPressed; _mouse.Clicked -= OnMouseClicked; _mouse.Dispose(); _hook.Dispose(); }
    private sealed record UndoEntry(nint Foreground, nint Focus, string Original, string Corrected,
        int SuffixLength, int SourceLayoutId, string SourceLayout, string TargetLayout);
}
