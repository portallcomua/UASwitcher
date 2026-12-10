using UASwitcher.Core;
using UASwitcher.Native;

namespace UASwitcher.UI;

public sealed class SettingsForm : Form
{
    private readonly AppPaths _paths;
    private readonly UserSettings _settings;
    private readonly bool _paused;
    private readonly CheckBox _autoCorrection = new() { AutoSize = true };
    private readonly Label _saveStatus = new() { AutoSize = true, ForeColor = Color.SeaGreen };

    public SettingsForm(AppPaths paths, BrainStore brain, bool paused)
    {
        _paths = paths;
        _settings = UserSettings.Load(paths.SettingsFile);
        _paused = paused;
        Text = "UASwitcher 2.1.2 — " + Localization.Get("settings");
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(780, 560);
        Size = new Size(900, 660);
        BackColor = Color.FromArgb(246, 248, 251);
        Font = new Font("Segoe UI", 9.5f);
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        try { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        var header = new RoundedPanel { Dock = DockStyle.Top, Height = 78, BackColor = Color.White, Padding = new Padding(24, 15, 24, 10) };
        header.Controls.Add(new Label { Text = "UASwitcher 2.1.2", AutoSize = true, Font = new Font("Segoe UI Semibold", 18), ForeColor = Color.FromArgb(30, 45, 65), Location = new Point(22, 13) });
        header.Controls.Add(new Label { Text = Localization.Get("subtitle"), AutoSize = true, ForeColor = Color.Gray, Location = new Point(25, 47) });

        var tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(16, 8) };
        tabs.TabPages.Add(CreateGeneralPage());
        tabs.TabPages.Add(new RulesSettingsPage(brain));
        tabs.TabPages.Add(new ProSettingsPage(paths));
        tabs.TabPages.Add(CreateStatsPage(brain));
        tabs.TabPages.Add(CreateDiagnosticsPage());

        var footer = new RoundedPanel { Dock = DockStyle.Bottom, Height = 58, BackColor = Color.White };
        var status = new Label { Text = Localization.Get(paused ? "paused" : "ready"), AutoSize = true, ForeColor = Color.DimGray, Location = new Point(20, 20) };
        footer.Controls.Add(status);
        Controls.Add(tabs);
        Controls.Add(footer);
        Controls.Add(header);
    }

    private TabPage CreateGeneralPage()
    {
        var page = new TabPage(Localization.Get("main")) { BackColor = Color.FromArgb(246, 248, 251), Padding = new Padding(24) };
        var card = new RoundedPanel { Dock = DockStyle.Top, Height = 190, BackColor = Color.White, Padding = new Padding(22) };
        var title = new Label { Text = Localization.Current == UiLanguage.Ukrainian ? "Робота програми" : "Application behavior", AutoSize = true, Font = new Font("Segoe UI Semibold", 14), Location = new Point(22, 18) };
        _autoCorrection.Text = Localization.Current == UiLanguage.Ukrainian ? "Автоматично виправляти помилкову розкладку під час набору" : "Automatically correct mistyped keyboard layout";
        _autoCorrection.Checked = _settings.AutoCorrectionEnabled;
        _autoCorrection.Location = new Point(24, 66);
        var note = new Label { Text = Localization.Current == UiLanguage.Ukrainian ? "Вимкнення зупиняє автоматичну обробку набору, але не вимикає ручне AI-виправлення Ctrl+Shift+J." : "Disabling this stops automatic typing correction but does not disable manual AI correction (Ctrl+Shift+J).", AutoSize = false, Width = 700, Height = 42, Location = new Point(24, 96), ForeColor = Color.DimGray };
        var save = new RoundedButton { Text = Localization.Get("save"), Width = 130, Height = 36, Location = new Point(24, 145) };
        save.Click += (_, _) => SaveGeneral();
        _saveStatus.Location = new Point(170, 155);
        card.Controls.AddRange(new Control[] { title, _autoCorrection, note, save, _saveStatus });
        page.Controls.Add(card);
        return page;
    }

    private void SaveGeneral()
    {
        _settings.AutoCorrectionEnabled = _autoCorrection.Checked;
        _settings.Save(_paths.SettingsFile);
        _saveStatus.Text = Localization.Get("saved");
    }

    private static TabPage CreateStatsPage(BrainStore brain)
    {
        var page = new TabPage(Localization.Get("stats")) { BackColor = Color.FromArgb(246, 248, 251), Padding = new Padding(24) };
        var rules = brain.LoadHotRules(100000);
        var quick = brain.LoadQuickReplacements().Select(x => x.RawToken).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        var card = new RoundedPanel { Dock = DockStyle.Top, Height = 180, BackColor = Color.White, Padding = new Padding(22) };
        card.Controls.Add(new Label { Text = Localization.Current == UiLanguage.Ukrainian ? "Локальна база знань" : "Local knowledge base", AutoSize = true, Font = new Font("Segoe UI Semibold", 14), Location = new Point(22, 18) });
        card.Controls.Add(new Label { Text = (Localization.Current == UiLanguage.Ukrainian ? "Збережених правил: " : "Saved rules: ") + rules.Count, AutoSize = true, Location = new Point(24, 66) });
        card.Controls.Add(new Label { Text = (Localization.Current == UiLanguage.Ukrainian ? "Власних швидких замін: " : "Custom quick replacements: ") + quick, AutoSize = true, Location = new Point(24, 98) });
        card.Controls.Add(new Label { Text = Localization.Current == UiLanguage.Ukrainian ? "База та правила зберігаються на цьому комп’ютері. Для перенесення використовуйте пункт «Зберегти налаштування у файл» у меню біля годинника." : "The database and rules are stored on this PC. To move them, use “Export settings to file” from the tray menu.", AutoSize = false, Width = 700, Height = 48, Location = new Point(24, 128), ForeColor = Color.DimGray });
        page.Controls.Add(card);
        return page;
    }

    private TabPage CreateDiagnosticsPage()
    {
        var page = new TabPage(Localization.Get("diag")) { BackColor = Color.FromArgb(246, 248, 251), Padding = new Padding(24) };
        var card = new RoundedPanel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(20) };
        var title = new Label { Text = Localization.Current == UiLanguage.Ukrainian ? "Стан перехоплення клавіатури (WH_KEYBOARD_LL)" : "Keyboard hook diagnostics (WH_KEYBOARD_LL)", AutoSize = true, Font = new Font("Segoe UI Semibold", 13), Dock = DockStyle.Top, Height = 34 };
        var box = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Font = new Font("Consolas", 9.5f),
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(248, 250, 252),
            Text = HookDiagnostics.BuildReport(_autoCorrection.Checked, _paused, Win32Input.GetInstalledLayoutsSummary())
        };
        var bar = new Panel { Dock = DockStyle.Bottom, Height = 46, Padding = new Padding(0, 8, 0, 0) };
        var refreshBtn = new RoundedButton { Text = Localization.Current == UiLanguage.Ukrainian ? "Оновити" : "Refresh", Width = 120, Height = 34, Location = new Point(0, 8) };
        refreshBtn.Click += (_, _) => box.Text = HookDiagnostics.BuildReport(_autoCorrection.Checked, _paused, Win32Input.GetInstalledLayoutsSummary());
        var copyBtn = new RoundedButton { Text = Localization.Current == UiLanguage.Ukrainian ? "Копіювати звіт" : "Copy report", Width = 150, Height = 34, Location = new Point(132, 8) };
        copyBtn.Click += (_, _) => { try { Clipboard.SetText(box.Text); } catch { } };
        bar.Controls.Add(refreshBtn);
        bar.Controls.Add(copyBtn);

        card.Controls.Add(box);
        card.Controls.Add(bar);
        card.Controls.Add(title);
        page.Controls.Add(card);
        return page;
    }
}
