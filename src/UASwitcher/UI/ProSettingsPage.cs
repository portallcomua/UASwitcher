using System.Diagnostics;
using Microsoft.Web.WebView2.WinForms;
using UASwitcher.Core;
namespace UASwitcher.UI;
public sealed class ProSettingsPage : TabPage
{
    private readonly AppPaths _paths;
    private UserSettings _settings;
    private readonly ProjectManagerClient _manager = new();
    private readonly TextBox _email = new() { Width = 360, PlaceholderText = Localization.Get("email_placeholder") };
    private readonly TextBox _apiKey = new() { Width = 360, UseSystemPasswordChar = true, PlaceholderText = Localization.Get("api_key_placeholder") };
    private readonly CheckBox _cloud = new() { Text = Localization.Get("enable_cloud"), AutoSize = true };
    private readonly CheckBox _consent = new() { Text = Localization.Get("cloud_consent"), AutoSize = false, Width = 360, Height = 42 };
    private readonly ComboBox _model = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 230 };
    private readonly Label _status = new() { AutoSize = true, Text = Localization.Get("pro_not_checked") };
    private readonly Label _price = new() { AutoSize = true };
    private readonly LinkLabel _checkout = new() { AutoSize = true, Text = Localization.Get("buy_pro") };
    private readonly WebView2 _ad = new() { Dock = DockStyle.Fill };
    private bool _initialized;
    public ProSettingsPage(AppPaths paths) : base(Localization.Get("pro_ads"))
    {
        _paths = paths; _settings = UserSettings.Load(paths.SettingsFile);
        BackColor = Color.FromArgb(246, 248, 251); Padding = new Padding(16);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(8) };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 270));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        var card = new RoundedPanel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(18) };
        var title = new Label { Text = "UASwitcher PRO", Font = new Font("Segoe UI Semibold", 14), AutoSize = true, Location = new Point(18, 14) };
        var emailLabel = new Label { Text = Localization.Get("purchase_email"), AutoSize = true, Location = new Point(20, 55) };
        _email.Location = new Point(20, 78); _email.Text = _settings.PurchaserEmail;
        var keyLabel = new Label { Text = Localization.Get("gemini_key"), AutoSize = true, Location = new Point(405, 55) };
        _apiKey.Location = new Point(405, 78); _apiKey.Text = _settings.GetGeminiApiKey();
        _cloud.Location = new Point(20, 118); _cloud.Checked = _settings.CloudAiEnabled; _apiKey.Enabled = false; _cloud.Enabled = false;
        _consent.Location = new Point(20, 148); _consent.Checked = _settings.CloudDataConsent; _consent.Enabled = false;
        var modelLabel = new Label { Text = Localization.Get("model"), AutoSize = true, Location = new Point(405, 118) };
        _model.Location = new Point(405, 140);
        _model.Items.AddRange(new object[] { "Gemini 3.8 Flash", "Gemini 3.5 Flash-Lite" });
        _model.SelectedIndex = _settings.GeminiModelId == "gemini-3.5-flash-lite" ? 1 : 0; _model.Enabled = false;
        var costNote = new Label { Text = Localization.Get("cost_note"), AutoSize = true, Location = new Point(405, 168), MaximumSize = new Size(360, 34), ForeColor = Color.DimGray };
        var pricingLink = new LinkLabel { Text = Localization.Get("pricing_link"), AutoSize = true, Location = new Point(405, 205) };
        pricingLink.LinkClicked += (_, _) => Process.Start(new ProcessStartInfo("https://ai.google.dev/gemini-api/docs/pricing") { UseShellExecute = true });
        var save = new RoundedButton { Text = Localization.Get("save"), Location = new Point(20, 190), Width = 110, Height = 32 };
        var check = new RoundedButton { Text = Localization.Get("check_pro"), Location = new Point(140, 190), Width = 140, Height = 32 };
        _status.Location = new Point(300, 198); _price.Location = new Point(20, 235); _checkout.Location = new Point(405, 235);
        save.Click += (_, _) => SaveSettings(); check.Click += async (_, _) => await CheckProAsync();
        _checkout.LinkClicked += (_, _) => OpenCheckout();
        card.Controls.AddRange(new Control[] { title, emailLabel, _email, keyLabel, _apiKey, _cloud, _consent, modelLabel, _model, costNote, pricingLink, save, check, _status, _price, _checkout });
        var adCard = new RoundedPanel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(8) };
        adCard.Controls.Add(_ad);
        var adTitle = new Label { Text = Localization.Get("ad_title"), Dock = DockStyle.Top, Height = 28, ForeColor = Color.DimGray };
        adCard.Controls.Add(adTitle); adTitle.BringToFront();
        layout.Controls.Add(card, 0, 0); layout.Controls.Add(adCard, 0, 1);
        layout.Controls.Add(new Label { Text = Localization.Get("key_note"), AutoSize = true, ForeColor = Color.DimGray }, 0, 2);
        Controls.Add(layout);
    }
    protected override void OnCreateControl()
    {
        base.OnCreateControl();
        if (_initialized) return;
        _initialized = true; _ = InitializeAsync();
    }
    private async Task InitializeAsync()
    {
        await LoadRemoteContentAsync();
        if (!string.IsNullOrWhiteSpace(_email.Text)) await CheckProAsync();
    }
    private void SaveSettings()
    {
        _settings = UserSettings.Load(_paths.SettingsFile);
        _settings.PurchaserEmail = _email.Text.Trim();
        if (_cloud.Enabled && _consent.Enabled)
        {
            _settings.CloudAiEnabled = _cloud.Checked && _consent.Checked;
            _settings.CloudDataConsent = _consent.Checked;
        }
        _settings.GeminiModelId = _model.SelectedIndex == 1 ? "gemini-3.5-flash-lite" : "gemini-3.8-flash";
        _settings.SetGeminiApiKey(_apiKey.Text);
        _settings.Save(_paths.SettingsFile);
        _status.Text = Localization.Get("saved");
    }
    private async Task CheckProAsync()
    {
        SaveSettings();
        try
        {
            var service = await _manager.GetServiceInfoAsync(_email.Text, Localization.Current == UiLanguage.English ? "en" : "uk");
            _price.Text = service.Enabled ? Localization.Get("price_prefix") + service.Price : Localization.Get("service_missing");
            _checkout.Tag = service.CheckoutUrl; _checkout.Visible = !string.IsNullOrWhiteSpace(service.CheckoutUrl);
            var result = await _manager.CheckProAsync(_email.Text, "");
            _apiKey.Enabled = result.IsPro; _cloud.Enabled = result.IsPro; _consent.Enabled = result.IsPro; _model.Enabled = result.IsPro;
            if (!result.IsPro) { _cloud.Checked = false; _settings.CloudAiEnabled = false; _settings.Save(_paths.SettingsFile); }
            _status.Text = result.IsPro ? Localization.Get("pro_active") : Localization.Get("free_license");
        }
        catch (Exception ex) { _status.Text = Localization.Get("pro_check_failed") + ex.Message; }
    }
    private void OpenCheckout()
    {
        if (_checkout.Tag is string url && Uri.TryCreate(url, UriKind.Absolute, out var uri))
            Process.Start(new ProcessStartInfo(uri.ToString()) { UseShellExecute = true });
    }
    private async Task LoadRemoteContentAsync()
    {
        try
        {
            await _ad.EnsureCoreWebView2Async();
            _ad.CoreWebView2.Settings.IsScriptEnabled = false;
            _ad.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
            _ad.CoreWebView2.Settings.AreDevToolsEnabled = false;
            _ad.CoreWebView2.NewWindowRequested += (_, e) => { e.Handled = true; if (Uri.TryCreate(e.Uri, UriKind.Absolute, out var target)) Process.Start(new ProcessStartInfo(target.ToString()) { UseShellExecute = true }); };
            var ad = await _manager.GetSettingsAdAsync();
            var html = ad.Active ? ad.Html : "<p>" + Localization.Get("no_ads") + "</p>";
            _ad.NavigateToString("<!doctype html><html><head><meta charset='utf-8'><style>body{font:14px Segoe UI,Arial;margin:12px;color:#334155}a{color:#2563eb}img{max-width:100%;height:auto;border-radius:10px}</style></head><body>" + html + "</body></html>");
        }
        catch { try { _ad.Dispose(); } catch { } }
    }
}
