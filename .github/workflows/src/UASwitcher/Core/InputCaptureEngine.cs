using System.Text;
using System.Windows.Forms;
using UASwitcher.Native;

namespace UASwitcher.Core;

public sealed class InputCaptureEngine : IDisposable
{
    private readonly KeyboardHook _hook = new();
    private readonly MouseHook _mouse = new();
    private readonly InputBuffer _buffer = new();
    private readonly SpanTracker _spanTracker = new();
    private readonly CorrectionEngine _engine;
    private readonly BrainStore _brain;
    private readonly CloudAiService _cloudAi = new();
    private readonly object _stateLock = new();
    private readonly StringBuilder _sentenceContext = new();
    private readonly List<LastCommittedEntry> _recentCommitted = new();

    private UndoEntry? _undo;
    private LastCommittedEntry? _lastCommitted;
    private PendingSwitchState? _pendingSwitch;
    private nint _lastForeground, _lastFocus, _lastPrivacySkippedFg;
    private int _lastEnLayoutId = 0x0409;
    private int _lastUkLayoutId = 0x0422;
    private DateTime _lastInputUtc = DateTime.UtcNow;
    private DateTime _lastCloudRequestUtc = DateTime.MinValue;
    private long _inputSequence;
    private bool _paused, _isPro;

    public bool Paused
    {
        get => _paused;
        set
        {
            _paused = value;
            if (value) ResetTracking();
        }
    }

    public bool AutoCorrectionEnabled { get; set; } = true;
    public event Action<string>? AlertRequested;
    public event Action<string>? RuBlocked;
    public long InputSequence => Interlocked.Read(ref _inputSequence);

    public InputCaptureEngine(CorrectionEngine engine, BrainStore brain)
    {
        _engine = engine;
        _brain = brain;
        _hook.KeyPressed += OnKeyPressed;
        _mouse.Clicked += OnMouseClicked;
    }

    public void SetProActive(bool active) => _isPro = active;
    public void Start() { _hook.Start(); _mouse.Start(); }

    private void ResetTracking()
    {
        _buffer.Clear();
        _sentenceContext.Clear();
        _recentCommitted.Clear();
        _undo = null;
        _lastCommitted = null;
        _pendingSwitch = null;
        _spanTracker.Cancel();
    }

    private void RememberLayoutVariant(int layoutId)
    {
        if (layoutId == 0) return;
        if (LayoutMapper.IsEnglishLayout(layoutId)) _lastEnLayoutId = layoutId;
        else if (LayoutMapper.IsUkrainianLayout(layoutId)) _lastUkLayoutId = layoutId;
    }

    private int TargetLayoutIdForFamily(string targetFamily) =>
        targetFamily == "UK" ? _lastUkLayoutId : _lastEnLayoutId;

    private void OnMouseClicked(object? sender, EventArgs e)
    {
        ResetTracking();
        Interlocked.Increment(ref _inputSequence);
    }

    private void OnKeyPressed(object? sender, KeyStroke key)
    {
        if (Paused || !AutoCorrectionEnabled) return;
        var sequence = Interlocked.Increment(ref _inputSequence);
        var vk = (int)key.VirtualKey;
        RememberLayoutVariant(key.LayoutId);

        if (DateTime.UtcNow - _lastInputUtc > TimeSpan.FromSeconds(30))
            ResetTracking();
        _lastInputUtc = DateTime.UtcNow;

        var ctrl = Win32Input.IsControlDown();

        if (_undo is not null)
        {
            var undoKey = vk == 0x13 || (ctrl && vk == 0x5A) || vk == 0x08;
            if (vk is 0x10 or 0x11 or 0x12 or 0xA0 or 0xA1 or 0xA2 or 0xA3 or 0xA4 or 0xA5) return;
            var previous = _undo;
            _undo = null;
            if (undoKey && TextReplacer.TryUndo(
                    previous.Foreground, previous.Focus,
                    previous.Original, previous.Corrected, previous.SuffixLength,
                    previous.SourceLayoutId, previous.TrailingCount, previous.OriginalTrailing))
            {
                _brain.EnqueueRegisterUndo(previous.Original, previous.SourceLayout, previous.TargetLayout);
                HookDiagnostics.Record("UNDO", $"{previous.Corrected} -> {previous.Original}");
                _buffer.Clear();
                _recentCommitted.Clear();
                _pendingSwitch = null;
                _spanTracker.Cancel();
                key.Handled = true;
                return;
            }
        }

        var foreground = Win32Input.ForegroundWindow();
        var focus = Win32Input.FocusedWindow(foreground);
        if (foreground != _lastForeground || focus != _lastFocus)
        {
            ResetTracking();
            _lastForeground = foreground;
            _lastFocus = focus;
        }

        if (PrivacyGuard.IsPrivateOrExcluded())
        {
            if (_lastPrivacySkippedFg != foreground)
            {
                _lastPrivacySkippedFg = foreground;
                HookDiagnostics.Record("PRIVACY_SKIP", $"proc={PrivacyGuard.GetForegroundProcessName()}");
            }
            ResetTracking();
            return;
        }
        _lastPrivacySkippedFg = 0;

        if (vk == 0x13 && !ctrl && TryManualBreakConvert(foreground, focus, key.LayoutId))
        {
            key.Handled = true;
            return;
        }

        if (vk == 0x08)
        {
            _spanTracker.Observe(foreground, false, true, sequence);
            if (ctrl)
            {
                _buffer.Clear();
                _recentCommitted.Clear();
                _pendingSwitch = null;
            }
            else
            {
                _buffer.Backspace();
                if (_buffer.Text.Length == 0) _pendingSwitch = null;
            }
            if (_sentenceContext.Length > 0) _sentenceContext.Length--;
            return;
        }

        if (vk is 0x25 or 0x26 or 0x27 or 0x28 or 0x23 or 0x24 or 0x2e or 0x09 or 0x1b)
        {
            _buffer.Clear();
            _lastCommitted = null;
            _recentCommitted.Clear();
            _pendingSwitch = null;
            _spanTracker.Observe(foreground, false, true, sequence);
            if (vk == 0x1b) _sentenceContext.Clear();
            return;
        }

        if ((ctrl && (vk is 0x41 or 0x43 or 0x56 or 0x58 or 0x5A)) || (ctrl && Win32Input.IsShiftDown() && vk == 0x4A))
        {
            ResetTracking();
            return;
        }

        if (key.Character is not char rawCh)
            return;

        if (rawCh == '\r' || rawCh == '\n')
        {
            _pendingSwitch = null;
            _spanTracker.Observe(foreground, false, true, sequence);
            ProcessBuffer(foreground, focus, key.LayoutId, sequence, '\r', out var consumed);
            if (consumed) key.Handled = true;
            _buffer.Clear();
            _sentenceContext.Clear();
            _recentCommitted.Clear();
            return;
        }

        if (char.IsControl(rawCh)) return;

        // Post-midword layout-switch grace window: if OS/TSF hasn't switched HKL yet after TryMidWordSwitch,
        // map the physical key on the fly to the target layout so fast typing (e.g. 'ghbdsn') never mixes layouts!
        var ch = rawCh;
        var effectiveLayoutId = key.LayoutId;
        var currentFamily = LayoutMapper.GetLayoutFamily(key.LayoutId);

        if (_pendingSwitch is { } ps)
        {
            if (DateTime.UtcNow > ps.UntilUtc || ps.Foreground != foreground)
            {
                _pendingSwitch = null;
            }
            else if (currentFamily == ps.TargetFamily)
            {
                _pendingSwitch = null;
            }
            else if (currentFamily == ps.SourceFamily)
            {
                var toUk = ps.TargetFamily == "UK";
                var mapped = LayoutMapper.ConvertChar(rawCh, toUk);
                var mappedIsWord = IsWordChar(mapped);
                if (mappedIsWord)
                {
                    if (Win32Input.SendUnicodeChar(mapped))
                    {
                        Win32Input.SwitchLayout(focus, ps.TargetLayoutId);
                        _buffer.AddChar(mapped);
                        _pendingSwitch = ps with { UntilUtc = DateTime.UtcNow.AddMilliseconds(650) };
                        AppendContext(mapped.ToString());
                        key.Handled = true;
                        return;
                    }
                }
                else
                {
                    _pendingSwitch = null;
                    ch = mapped;
                    effectiveLayoutId = ps.TargetLayoutId;
                }
            }
        }

        var effectiveIsEn = LayoutMapper.IsEnglishLayout(effectiveLayoutId);
        var canBeWordChar = IsWordChar(ch) || (effectiveIsEn && LayoutMapper.IsMappedUkLetterFromEn(ch));
        if (!canBeWordChar && (char.IsWhiteSpace(ch) || char.IsPunctuation(ch) || char.IsSymbol(ch)))
        {
            _pendingSwitch = null;
            ProcessBuffer(foreground, focus, effectiveLayoutId, sequence, ch, out var consumedDelimiter);
            if (consumedDelimiter)
            {
                key.Handled = true;
            }
            else
            {
                _spanTracker.Observe(foreground, true, false, sequence);
                AppendContext(ch.ToString());
            }
            _buffer.Clear();
            return;
        }

        _spanTracker.Observe(foreground, true, false, sequence);
        _buffer.AddChar(ch);
        if (TryMidWordSwitch(foreground, focus, effectiveLayoutId))
        {
            key.Handled = true;
            return;
        }
        if (_buffer.Text.Length > 256) _buffer.Clear();
    }

    private bool TryMidWordSwitch(nint foreground, nint focus, int layoutId)
    {
        var raw = _buffer.Text;
        if (raw.Length < 3 || raw.Length > 32) return false;

        var result = _engine.EvaluateMidWord(raw, layoutId);
        if (result.Action == "BLOCK_RU")
        {
            HandleRuBlock(focus);
            return false;
        }
        if (result.Action != "REPLACE") return false;

        var onScreenCurrent = raw[..^1];
        var (origOnScreenPhrase, fixedPhrase) = ExpandWithPhraseBackfill(
            foreground, focus, layoutId, onScreenCurrent, result.Text, result.TargetLayout);

        if (string.IsNullOrEmpty(origOnScreenPhrase)) return false;

        var targetId = TargetLayoutIdForFamily(result.TargetLayout);
        if (!TextReplacer.TryReplace(foreground, focus, origOnScreenPhrase, fixedPhrase, 0, layoutId, targetId))
        {
            HookDiagnostics.Record("MIDWORD_FAIL", $"proc={PrivacyGuard.GetForegroundProcessName()} layout=0x{layoutId:X4} buf={raw}");
            return false;
        }

        var (fullOriginalPhrase, _) = ExpandWithPhraseBackfill(
            foreground, focus, layoutId, raw, result.Text, result.TargetLayout);
        var sourceLayout = LayoutMapper.GetLayoutFamily(layoutId);
        if (sourceLayout == "") sourceLayout = result.TargetLayout == "UK" ? "EN" : "UK";

        _brain.EnqueueUpsert(new BrainRule(fullOriginalPhrase, sourceLayout, result.TargetLayout, fixedPhrase, "REPLACE", 1, result.Source, false));
        _buffer.SetText(result.Text);
        AppendContext(fixedPhrase);
        _recentCommitted.Clear();
        _pendingSwitch = new PendingSwitchState(foreground, sourceLayout, result.TargetLayout, targetId, DateTime.UtcNow.AddMilliseconds(650));

        HookDiagnostics.Record("MIDWORD_OK", $"{fullOriginalPhrase} -> {fixedPhrase} ({sourceLayout}->{result.TargetLayout})");

        lock (_stateLock)
        {
            _undo = new UndoEntry(foreground, focus, fullOriginalPhrase, fixedPhrase, 0,
                0, null, layoutId, sourceLayout, result.TargetLayout);
            _lastCommitted = null;
        }
        return true;
    }

    private bool TryManualBreakConvert(nint foreground, nint focus, int layoutId)
    {
        var family = LayoutMapper.GetLayoutFamily(layoutId);
        if (family is not ("EN" or "UK")) return false;
        var isEn = family == "EN";
        var target = isEn ? "UK" : "EN";
        var targetId = TargetLayoutIdForFamily(target);

        if (_buffer.Text.Length > 0)
        {
            var raw = _buffer.Text;
            var converted = LayoutMapper.Convert(raw, isEn);
            if (TextReplacer.TryReplace(foreground, focus, raw, converted, 0, layoutId, targetId))
            {
                _brain.EnqueueUpsert(new BrainRule(raw, family, target, converted, "REPLACE", 1, "USER_MANUAL_BREAK", false));
                _buffer.Clear();
                _recentCommitted.Clear();
                _pendingSwitch = null;
                lock (_stateLock)
                    _undo = new UndoEntry(foreground, focus, raw, converted, 0, 0, null, layoutId, family, target);
                return true;
            }
        }
        else if (_lastCommitted is { } last && last.Foreground == foreground && last.Focus == focus &&
                 DateTime.UtcNow - last.TimestampUtc < TimeSpan.FromSeconds(15))
        {
            var lastIsEn = LayoutMapper.IsEnglishLayout(last.LayoutId);
            var converted = LayoutMapper.Convert(last.Word, lastIsEn);
            var convTrailing = last.Trailing is char t && !char.IsWhiteSpace(t)
                ? LayoutMapper.ConvertPunctuation(t, lastIsEn)
                : last.Trailing;
            var delLen = last.Word.Length + (last.Trailing.HasValue ? 1 : 0);
            var srcLayout = lastIsEn ? "EN" : "UK";
            var dstLayout = lastIsEn ? "UK" : "EN";
            var targetForLast = TargetLayoutIdForFamily(dstLayout);
            Win32Input.SwitchLayout(focus, targetForLast);
            if (Win32Input.ReplaceText(delLen, 0, converted, convTrailing))
            {
                _brain.EnqueueUpsert(new BrainRule(last.Word, srcLayout, dstLayout, converted, "REPLACE", 1, "USER_MANUAL_BREAK", false));
                _lastCommitted = null;
                _recentCommitted.Clear();
                lock (_stateLock)
                    _undo = new UndoEntry(foreground, focus, last.Word, converted, 0, last.Trailing.HasValue ? 1 : 0, last.Trailing, last.LayoutId, srcLayout, dstLayout);
                return true;
            }
        }
        return false;
    }

    private void ProcessBuffer(nint foreground, nint focus, int layoutId, long sequence, char delimiterChar, out bool consumedDelimiter)
    {
        consumedDelimiter = false;
        var raw = _buffer.Text;
        if (string.IsNullOrWhiteSpace(raw) || TechnicalTokenFilter.ShouldBypass(raw))
        {
            AppendContext(raw);
            _recentCommitted.Clear();
            return;
        }

        var result = _engine.Evaluate(raw, layoutId);
        if (result.Action == "REPLACE")
        {
            var (origPhrase, fixedPhrase) = ExpandWithPhraseBackfill(foreground, focus, layoutId, raw, result.Text, result.TargetLayout);
            var convertedDelim = ConvertDelimiter(delimiterChar, layoutId, result.TargetLayout);
            ApplyReplacement(foreground, focus, origPhrase, fixedPhrase, 0, layoutId, result.TargetLayout,
                result.Source, result.Source == "USER_QUICK_REPLACE" ? layoutId : (int?)null, convertedDelim, delimiterChar);
            AppendContext(fixedPhrase + convertedDelim);
            _recentCommitted.Clear();
            consumedDelimiter = true;
            return;
        }

        if (result.Action == "BLOCK_RU")
        {
            HandleRuBlock(focus);
            return;
        }

        var coreEnd = raw.Length;
        while (coreEnd > 0 && LayoutMapper.IsSentencePunctuation(raw[coreEnd - 1])) coreEnd--;
        if (coreEnd > 0 && coreEnd < raw.Length && LayoutMapper.IsEnglishLayout(layoutId))
        {
            var core = raw[..coreEnd];
            var punct = raw[coreEnd..];
            var coreResult = _engine.Evaluate(core, layoutId);
            if (coreResult.Action == "REPLACE")
            {
                var fullReplacement = coreResult.Text + LayoutMapper.Convert(punct, true);
                var (origPhrase, fixedPhrase) = ExpandWithPhraseBackfill(foreground, focus, layoutId, raw, fullReplacement, coreResult.TargetLayout);
                var convertedDelim = ConvertDelimiter(delimiterChar, layoutId, coreResult.TargetLayout);
                ApplyReplacement(foreground, focus, origPhrase, fixedPhrase, 0, layoutId, coreResult.TargetLayout,
                    coreResult.Source, null, convertedDelim, delimiterChar);
                AppendContext(fixedPhrase + convertedDelim);
                _recentCommitted.Clear();
                consumedDelimiter = true;
                return;
            }
            if (coreResult.Action == "BLOCK_RU")
            {
                HandleRuBlock(focus);
                return;
            }
            if (coreResult.Source != "NO_CONFIDENT_MATCH")
            {
                AppendContext(raw);
                TrackCommitted(foreground, focus, core, layoutId, delimiterChar);
                return;
            }
        }

        if (result.Source == "UNSUPPORTED_LAYOUT")
            HookDiagnostics.Record("SKIP_LAYOUT", $"layout=0x{layoutId:X4} proc={PrivacyGuard.GetForegroundProcessName()} word={raw}");

        TrackCommitted(foreground, focus, raw, layoutId, delimiterChar);
        var prevContext = _sentenceContext.ToString();
        AppendContext(raw);

        if (result.Source == "NO_CONFIDENT_MATCH" && _isPro && delimiterChar != '\r')
        {
            var settings = UserSettings.Load(AppPaths.Create().SettingsFile);
            if (settings.CloudAiEnabled && settings.CloudDataConsent && !string.IsNullOrWhiteSpace(settings.GeminiApiKeyProtected))
            {
                lock (_stateLock)
                {
                    if (DateTime.UtcNow - _lastCloudRequestUtc < TimeSpan.FromMilliseconds(900)) return;
                    _lastCloudRequestUtc = DateTime.UtcNow;
                }
                _spanTracker.Begin(foreground, sequence);
                _ = TryCloudCorrectionAsync(settings, foreground, focus, raw, layoutId, prevContext);
            }
        }
    }

    private (string Original, string Corrected) ExpandWithPhraseBackfill(
        nint foreground, nint focus, int layoutId, string currentOriginal, string currentCorrected, string targetLayout)
    {
        if (_recentCommitted.Count == 0) return (currentOriginal, currentCorrected);

        var prefixOriginal = new List<string>();
        var prefixCorrected = new List<string>();
        var now = DateTime.UtcNow;

        for (int i = _recentCommitted.Count - 1; i >= 0; i--)
        {
            var prev = _recentCommitted[i];
            if (prev.Foreground != foreground || prev.Focus != focus || prev.LayoutId != layoutId ||
                prev.Trailing != ' ' || now - prev.TimestampUtc > TimeSpan.FromSeconds(10))
                break;

            if (!_engine.CanMapToKnownTarget(prev.Word, layoutId, targetLayout, out var prevConverted))
                break;

            prefixOriginal.Add(prev.Word);
            prefixCorrected.Add(prevConverted);
        }

        if (prefixOriginal.Count == 0) return (currentOriginal, currentCorrected);

        prefixOriginal.Reverse();
        prefixCorrected.Reverse();
        return (
            string.Join(" ", prefixOriginal) + " " + currentOriginal,
            string.Join(" ", prefixCorrected) + " " + currentCorrected
        );
    }

    private void TrackCommitted(nint foreground, nint focus, string word, int layoutId, char delimiterChar)
    {
        var entry = new LastCommittedEntry(foreground, focus, word, layoutId, delimiterChar, DateTime.UtcNow);
        _lastCommitted = entry;
        if (delimiterChar == ' ')
        {
            _recentCommitted.Add(entry);
            if (_recentCommitted.Count > 3) _recentCommitted.RemoveAt(0);
        }
        else
        {
            _recentCommitted.Clear();
        }
    }

    private void HandleRuBlock(nint focus)
    {
        Win32Input.SwitchLayout(focus, _lastUkLayoutId);
        HookDiagnostics.Record("RU_BLOCK", "Switched to UK");
        var msg = "Увага: UASwitcher не працює з мовою агресора. Розкладку перемкнено на українську.";
        RuBlocked?.Invoke(msg);
        AlertRequested?.Invoke(msg);
        _sentenceContext.Clear();
        _recentCommitted.Clear();
        _pendingSwitch = null;
    }

    private async Task TryCloudCorrectionAsync(
        UserSettings settings, nint foreground, nint focus,
        string word, int layoutId, string previousWords)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        try
        {
            var layout = LayoutMapper.GetLayoutFamily(layoutId);
            if (layout is not ("EN" or "UK")) return;

            var result = await _cloudAi.CorrectAsync(settings, _isPro, layout, previousWords, word, manualSelection: false, ct: cts.Token);
            if (result is null) return;

            foreach (var pair in result.LearnedPairs)
            {
                var src = pair.TargetLayout == "UK" ? "EN" : "UK";
                _brain.EnqueueUpsert(new BrainRule(pair.Raw, src, pair.TargetLayout, pair.FixedText, pair.Action, 1, "GEMINI_AI", false));
            }

            if (result.Action == "BLOCK_RU")
            {
                _brain.EnqueueUpsert(new BrainRule(word, layout, "UK", "", "BLOCK_RU", 1, "GEMINI_AI", false));
                if (!Paused && Win32Input.ForegroundWindow() == foreground)
                    HandleRuBlock(focus);
                return;
            }

            if (result.Action == "KEEP")
            {
                var target = layout == "EN" ? "UK" : "EN";
                _brain.EnqueueUpsert(new BrainRule(word, layout, target, word, "KEEP", 1, "GEMINI_AI", false));
                return;
            }

            if (result.Action != "REPLACE") return;

            _brain.EnqueueUpsert(new BrainRule(word, layout, result.TargetLayout, result.CorrectedText, "REPLACE", 1, "GEMINI_AI", false));

            if (Paused || PrivacyGuard.IsPrivateOrExcluded() ||
                Win32Input.ForegroundWindow() != foreground)
                return;

            if (!_spanTracker.TryCommit(foreground, 6, out var tailLength))
                return;

            var targetId = TargetLayoutIdForFamily(result.TargetLayout);
            ApplyReplacement(foreground, focus, word, result.CorrectedText, 1 + tailLength,
                layoutId, result.TargetLayout, "GEMINI_AI", targetId, null, null);
        }
        catch (OperationCanceledException) { }
        catch (Exception) { }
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
        var layout = LayoutMapper.GetLayoutFamily(layoutId);
        if (layout is not ("EN" or "UK")) return false;

        IDataObject? oldClipboard = null;
        try
        {
            oldClipboard = Clipboard.GetDataObject();
            await Task.Delay(120);
            SendKeys.SendWait("^c");
            await Task.Delay(120);

            var selected = Clipboard.ContainsText(TextDataFormat.UnicodeText) ? Clipboard.GetText(TextDataFormat.UnicodeText) : "";
            if (oldClipboard is not null) Clipboard.SetDataObject(oldClipboard, true);
            else Clipboard.Clear();

            if (string.IsNullOrWhiteSpace(selected) || selected.Length > 512) return false;

            var sequence = InputSequence;
            var result = await _cloudAi.CorrectAsync(settings, _isPro, layout, "", selected, true);
            if (result is null) return false;

            foreach (var pair in result.LearnedPairs)
            {
                var src = pair.TargetLayout == "UK" ? "EN" : "UK";
                _brain.EnqueueUpsert(new BrainRule(pair.Raw, src, pair.TargetLayout, pair.FixedText, pair.Action, 1, "GEMINI_MANUAL", false));
            }

            if (result.Action == "BLOCK_RU")
            {
                HandleRuBlock(focus);
                return false;
            }

            if (result.Action != "REPLACE") return false;
            if (sequence != InputSequence || Win32Input.ForegroundWindow() != foreground ||
                PrivacyGuard.IsPrivateOrExcluded()) return false;

            var targetLayoutId = TargetLayoutIdForFamily(result.TargetLayout);
            Win32Input.SwitchLayout(focus, targetLayoutId);

            Clipboard.SetText(result.CorrectedText, TextDataFormat.UnicodeText);
            SendKeys.SendWait("^v");
            await Task.Delay(150);

            _brain.EnqueueUpsert(new BrainRule(selected, layout, result.TargetLayout, result.CorrectedText, "REPLACE", 1, "GEMINI_MANUAL", false));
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

    private void ApplyReplacement(
        nint foreground, nint focus, string original, string corrected,
        int suffixLength, int sourceLayoutId, string targetLayout, string source,
        int? explicitTargetId, char? trailingChar, char? originalTrailing)
    {
        var targetId = explicitTargetId ?? TargetLayoutIdForFamily(targetLayout);
        if (!TextReplacer.TryReplace(foreground, focus, original, corrected, suffixLength, sourceLayoutId, targetId, trailingChar))
        {
            HookDiagnostics.Record("REPLACE_FAIL", $"proc={PrivacyGuard.GetForegroundProcessName()} word={original}");
            return;
        }

        var sourceLayout = LayoutMapper.GetLayoutFamily(sourceLayoutId);
        if (sourceLayout == "") sourceLayout = targetLayout == "UK" ? "EN" : "UK";
        _brain.EnqueueUpsert(new BrainRule(original, sourceLayout, targetLayout, corrected, "REPLACE", 1, source, false));
        HookDiagnostics.Record("REPLACE_OK", $"{original} -> {corrected} ({source})");
        lock (_stateLock)
        {
            _undo = new UndoEntry(foreground, focus, original, corrected, suffixLength,
                trailingChar.HasValue ? 1 : 0, originalTrailing, sourceLayoutId, sourceLayout, targetLayout);
            _lastCommitted = null;
        }
    }

    private static char? ConvertDelimiter(char delimiterChar, int sourceLayoutId, string targetLayout)
    {
        if (delimiterChar == '\r' || char.IsWhiteSpace(delimiterChar)) return delimiterChar;
        if (LayoutMapper.IsEnglishLayout(sourceLayoutId) && targetLayout == "UK")
            return LayoutMapper.ConvertPunctuation(delimiterChar, true);
        if (LayoutMapper.IsUkrainianLayout(sourceLayoutId) && targetLayout == "EN")
            return LayoutMapper.ConvertPunctuation(delimiterChar, false);
        return delimiterChar;
    }

    private void AppendContext(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        _sentenceContext.Append(text);
        if (_sentenceContext.Length > 140)
            _sentenceContext.Remove(0, _sentenceContext.Length - 140);
    }

    private static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c == '\'' || c == '’' || c == '-';

    public void Dispose()
    {
        _hook.KeyPressed -= OnKeyPressed;
        _mouse.Clicked -= OnMouseClicked;
        _mouse.Dispose();
        _hook.Dispose();
    }

    private sealed record UndoEntry(
        nint Foreground, nint Focus, string Original, string Corrected,
        int SuffixLength, int TrailingCount, char? OriginalTrailing,
        int SourceLayoutId, string SourceLayout, string TargetLayout);

    private sealed record LastCommittedEntry(
        nint Foreground, nint Focus, string Word, int LayoutId, char? Trailing, DateTime TimestampUtc);

    private sealed record PendingSwitchState(
        nint Foreground, string SourceFamily, string TargetFamily, int TargetLayoutId, DateTime UntilUtc);
}
