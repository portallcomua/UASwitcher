using System.Diagnostics;
using System.Reflection;
using UASwitcher.Core;
using UASwitcher.Native;

namespace UASwitcher.UI;

public sealed class TrayApplicationContext : ApplicationContext
{
    private readonly NotifyIcon _tray;
    private readonly AppPaths _paths;
    private readonly BrainStore _brain;
    private readonly InputCaptureEngine _capture;
    private readonly HotkeyWindow _hotkey;
    private readonly SynchronizationContext? _uiSync;
    private bool _paused;

    public TrayApplicationContext(AppPaths paths, BrainStore brain)
    {
        _paths = paths;
        _brain = brain;
        _uiSync = SynchronizationContext.Current;
        var settings = UserSettings.Load(paths.SettingsFile);
        var correctionEngine = new CorrectionEngine(brain, new DictionaryMatcher());
        _capture = new InputCaptureEngine(correctionEngine, brain)
        {
            AutoCorrectionEnabled = settings.AutoCorrectionEnabled
        };
        _ = Task.Run(() =>
        {
            try
            {
                var sw = Stopwatch.StartNew();
                var dictionary = DictionaryMatcher.LoadBundled();
                var lmOk = NgramScorer.IsModelLoaded;
                correctionEngine.SetDictionary(dictionary);
                HookDiagnostics.UkDictionaryCount = dictionary.UkWordCount;
                HookDiagnostics.EnDictionaryCount = dictionary.EnWordCount;
                HookDiagnostics.NgramModelLoaded = lmOk;
                HookDiagnostics.Record("DICT_OK", $"UK={dictionary.UkWordCount}, EN={dictionary.EnWordCount}, LM={lmOk} in {sw.ElapsedMilliseconds}ms");
            }
            catch (Exception ex)
            {
                HookDiagnostics.Record("DICT_ERR", ex.Message);
            }
        });
        Localization.Current = settings.Language == "en" ? UiLanguage.English : UiLanguage.Ukrainian;

        var appIcon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application;
        _tray = new NotifyIcon { Icon = appIcon, Text = "UASwitcher 2.1.2", Visible = true };
        _tray.MouseClick += TrayMouseClick;
        _capture.RuBlocked += message => PostUi(() => RuGuardToastForm.ShowToast(message));
        _capture.AlertRequested += message => PostUi(() => _tray.ShowBalloonTip(4500, "UASwitcher", message, ToolTipIcon.Info));
        RebuildMenu();

        _hotkey = new HotkeyWindow();
        _hotkey.HotkeyPressed += () => _ = _capture.CorrectSelectionAsync();
        if (!_hotkey.IsRegistered)
            _tray.ShowBalloonTip(3500, "UASwitcher", "Ctrl+Shift+J is already in use; manual AI hotkey is unavailable.", ToolTipIcon.Warning);

        try { _capture.Start(); }
        catch (Exception ex) { _tray.ShowBalloonTip(4500, "UASwitcher", "Keyboard hook unavailable: " + ex.Message, ToolTipIcon.Error); }
        _ = VerifyProAsync(settings.PurchaserEmail);
    }

    private void PostUi(Action action)
    {
        if (_uiSync is not null) _uiSync.Post(_ => action(), null);
        else action();
    }

    private async Task VerifyProAsync(string email)
    {
        if (string.IsNullOrWhiteSpace(email)) { _capture.SetProActive(false); return; }
        try
        {
            var status = await new ProjectManagerClient().CheckProAsync(email, "");
            _capture.SetProActive(status.IsPro);
            if (status.IsPro) _tray.ShowBalloonTip(2500, "UASwitcher PRO", Localization.Get("pro_active"), ToolTipIcon.Info);
        }
        catch { _capture.SetProActive(false); }
    }

    private void TrayMouseClick(object? sender, MouseEventArgs e) { if (e.Button == MouseButtons.Left) OpenSettings(); }

    private void RebuildMenu()
    {
        var menu = new ContextMenuStrip { ShowImageMargin = false, Renderer = new ToolStripProfessionalRenderer() };
        menu.Items.Add(Localization.Get("settings"), null, (_, _) => OpenSettings());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Localization.Current == UiLanguage.Ukrainian ? "Зберегти налаштування у файл…" : "Export settings to file…", null, (_, _) => ExportSettings());
        menu.Items.Add(Localization.Current == UiLanguage.Ukrainian ? "Відновити налаштування з файлу…" : "Restore settings from file…", null, (_, _) => ImportSettings());
        menu.Items.Add(new ToolStripSeparator());
        var language = new ToolStripMenuItem(Localization.Get("language"));
        language.DropDownItems.Add("Українська", null, (_, _) => SetLanguage(UiLanguage.Ukrainian));
        language.DropDownItems.Add("English", null, (_, _) => SetLanguage(UiLanguage.English));
        menu.Items.Add(language);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Localization.Get("updates"), null, async (_, _) => await CheckUpdatesAsync());
        menu.Items.Add(_paused ? Localization.Get("resume") : Localization.Get("pause"), null, (_, _) =>
        {
            _paused = !_paused;
            _capture.Paused = _paused;
            _tray.Text = _paused ? "UASwitcher 2.1.2 — paused" : "UASwitcher 2.1.2";
            RebuildMenu();
        });
        menu.Items.Add(Localization.Get("exit"), null, (_, _) => ExitThread());
        _tray.ContextMenuStrip = menu;
    }

    private void SetLanguage(UiLanguage language)
    {
        Localization.Current = language;
        var settings = UserSettings.Load(_paths.SettingsFile);
        settings.Language = language == UiLanguage.English ? "en" : "uk";
        settings.Save(_paths.SettingsFile);
        RebuildMenu();
    }

    private void OpenSettings()
    {
        using var form = new SettingsForm(_paths, _brain, _paused);
        form.ShowDialog();
        var settings = UserSettings.Load(_paths.SettingsFile);
        _capture.AutoCorrectionEnabled = settings.AutoCorrectionEnabled;
        Localization.Current = settings.Language == "en" ? UiLanguage.English : UiLanguage.Ukrainian;
        RebuildMenu();
        _ = VerifyProAsync(settings.PurchaserEmail);
    }

    private void ExportSettings()
    {
        using var dialog = new SaveFileDialog { Filter = "UASwitcher backup (*.uaswitcher.json)|*.uaswitcher.json|JSON (*.json)|*.json", FileName = "UASwitcher-backup.json" };
        if (dialog.ShowDialog() != DialogResult.OK) return;
        try
        {
            AppSettingsTransfer.Export(_paths.SettingsFile, _brain, dialog.FileName);
            _tray.ShowBalloonTip(3000, "UASwitcher", Localization.Current == UiLanguage.Ukrainian ? "Налаштування та особисті правила збережено у файл." : "Settings and personal rules exported.", ToolTipIcon.Info);
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "UASwitcher", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private void ImportSettings()
    {
        using var dialog = new OpenFileDialog { Filter = "UASwitcher backup (*.uaswitcher.json;*.json)|*.uaswitcher.json;*.json" };
        if (dialog.ShowDialog() != DialogResult.OK) return;
        try
        {
            var count = AppSettingsTransfer.Import(_paths.SettingsFile, _brain, dialog.FileName);
            var settings = UserSettings.Load(_paths.SettingsFile);
            _capture.AutoCorrectionEnabled = settings.AutoCorrectionEnabled;
            Localization.Current = settings.Language == "en" ? UiLanguage.English : UiLanguage.Ukrainian;
            RebuildMenu();
            _ = VerifyProAsync(settings.PurchaserEmail);
            _tray.ShowBalloonTip(4000, "UASwitcher", (Localization.Current == UiLanguage.Ukrainian ? "Відновлено правил: " : "Rules restored: ") + count, ToolTipIcon.Info);
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "UASwitcher", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task CheckUpdatesAsync()
    {
        try
        {
            var release = await new GitHubUpdateClient().GetLatestAsync();
            if (release is null) { MessageBox.Show(Localization.Get("release_missing")); return; }
            var tag = release.Tag.TrimStart('v', 'V');
            var current = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(2, 1, 2);
            if (Version.TryParse(tag, out var latest) && latest > current)
            {
                var answer = MessageBox.Show(Localization.Get("update_found") + ": " + release.Tag + Environment.NewLine + Environment.NewLine + release.Notes,
                    "UASwitcher", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                if (answer == DialogResult.Yes && Uri.TryCreate(release.Url, UriKind.Absolute, out var uri))
                    Process.Start(new ProcessStartInfo(uri.ToString()) { UseShellExecute = true });
            }
            else MessageBox.Show(Localization.Get("up_to_date"), "UASwitcher", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) { MessageBox.Show(Localization.Get("update_failed") + ex.Message, "UASwitcher", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    protected override void ExitThreadCore()
    {
        _hotkey.Dispose();
        _capture.Dispose();
        _tray.Visible = false;
        _tray.Dispose();
        base.ExitThreadCore();
    }
}
