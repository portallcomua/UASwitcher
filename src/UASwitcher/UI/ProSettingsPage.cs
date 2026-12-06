using System.Diagnostics;
using Microsoft.Web.WebView2.WinForms;
using UASwitcher.Core;
namespace UASwitcher.UI;
public sealed class ProSettingsPage : TabPage
{
    private readonly AppPaths _paths;
    private readonly UserSettings _settings;
    private readonly ProjectManagerClient _manager=new();
    private readonly TextBox _email=new(){Width=360,PlaceholderText="email, яким оформлено PRO"};
    private readonly TextBox _apiKey=new(){Width=360,UseSystemPasswordChar=true,PlaceholderText="Gemini API key"};
    private readonly CheckBox _cloud=new(){Text="Увімкнути хмарне AI-виправлення (PRO)",AutoSize=true};
    private readonly Label _status=new(){AutoSize=true,Text="Статус PRO не перевірено"};
    private readonly Label _price=new(){AutoSize=true};
    private readonly LinkLabel _checkout=new(){AutoSize=true,Text="Придбати UASwitcher PRO"};
    private readonly WebView2 _ad=new(){Dock=DockStyle.Fill};
    public ProSettingsPage(AppPaths paths):base("PRO та реклама")
    {
        _paths=paths;_settings=UserSettings.Load(paths.SettingsFile);
        BackColor=Color.FromArgb(246,248,251);Padding=new Padding(16);
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(8)};
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute,220));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute,28));
        var card=new Panel{Dock=DockStyle.Fill,BackColor=Color.White,Padding=new Padding(18)};
        var title=new Label{Text="UASwitcher PRO",Font=new Font("Segoe UI Semibold",14),AutoSize=true,Location=new Point(18,14)};
        var emailLabel=new Label{Text="Email покупки",AutoSize=true,Location=new Point(20,55)};
        _email.Location=new Point(20,78);_email.Text=_settings.PurchaserEmail;
        var keyLabel=new Label{Text="Gemini API key (лише PRO)",AutoSize=true,Location=new Point(405,55)};
        _apiKey.Location=new Point(405,78);_apiKey.Text=_settings.GetGeminiApiKey();
        _cloud.Location=new Point(20,118);_cloud.Checked=_settings.CloudAiEnabled;_apiKey.Enabled=false;_cloud.Enabled=false;
        var save=new Button{Text="Зберегти",Location=new Point(20,153),Width=110,Height=32};
        var check=new Button{Text="Перевірити PRO",Location=new Point(140,153),Width=140,Height=32};
        _status.Location=new Point(300,161);
        _price.Location=new Point(20,194);
        _checkout.Location=new Point(405,194);
        save.Click+=(_,_)=>SaveSettings();
        check.Click+=async(_,_)=>await CheckProAsync();
        _checkout.LinkClicked+=(_,_)=>OpenCheckout();
        card.Controls.AddRange(new Control[]{title,emailLabel,_email,keyLabel,_apiKey,_cloud,save,check,_status,_price,_checkout});
        var adCard=new Panel{Dock=DockStyle.Fill,BackColor=Color.White,Padding=new Padding(8)};
        adCard.Controls.Add(_ad);
        var adTitle=new Label{Text="Реклама від UA Project Manager",Dock=DockStyle.Top,Height=28,ForeColor=Color.DimGray};
        adCard.Controls.Add(adTitle);adTitle.BringToFront();
        layout.Controls.Add(card,0,0);layout.Controls.Add(adCard,0,1);
        layout.Controls.Add(new Label{Text="Без власного проксі. API-ключ надсилається напряму Google і зберігається локально в захищеному вигляді.",AutoSize=true,ForeColor=Color.DimGray},0,2);
        Controls.Add(layout);
        Load+=async(_,_)=>{await LoadRemoteContentAsync();if(!string.IsNullOrWhiteSpace(_email.Text))await CheckProAsync();};
    }
    private void SaveSettings()
    {
        _settings.PurchaserEmail=_email.Text.Trim();
        _settings.CloudAiEnabled=_cloud.Checked;
        _settings.SetGeminiApiKey(_apiKey.Text);
        _settings.Save(_paths.SettingsFile);
        _status.Text="Налаштування збережено";
    }
    private async Task CheckProAsync()
    {
        SaveSettings();
        try
        {
            var service=await _manager.GetServiceInfoAsync(_email.Text,"uk");
            _price.Text=service.Enabled?"Ціна: "+service.Price:"PRO наразі не налаштовано в UA Project Manager";
            _checkout.Tag=service.CheckoutUrl;
            _checkout.Visible=!string.IsNullOrWhiteSpace(service.CheckoutUrl);
            var result=await _manager.CheckProAsync(_email.Text,"");
            _apiKey.Enabled=result.IsPro;_cloud.Enabled=result.IsPro;
            if(!result.IsPro){_cloud.Checked=false;_settings.CloudAiEnabled=false;_settings.Save(_paths.SettingsFile);}
            _status.Text=result.IsPro?"PRO активовано":"Free — активної ліцензії не знайдено";
        }
        catch(Exception ex){_status.Text="Не вдалося перевірити: "+ex.Message;}
    }
    private void OpenCheckout()
    {
        if(_checkout.Tag is string url && Uri.TryCreate(url,UriKind.Absolute,out var uri))
            Process.Start(new ProcessStartInfo(uri.ToString()){UseShellExecute=true});
    }
    private async Task LoadRemoteContentAsync()
    {
        try
        {
            await _ad.EnsureCoreWebView2Async();
            _ad.CoreWebView2.Settings.IsScriptEnabled=false;
            _ad.CoreWebView2.Settings.AreDefaultContextMenusEnabled=false;
            _ad.CoreWebView2.Settings.AreDevToolsEnabled=false;
            var ad=await _manager.GetSettingsAdAsync();
            var html=ad.Active?ad.Html:"<p>Наразі рекламних пропозицій немає.</p>";
            _ad.NavigateToString("<!doctype html><html><head><meta charset='utf-8'><style>body{font:14px Segoe UI,Arial;margin:12px;color:#334155}a{color:#2563eb}img{max-width:100%;height:auto;border-radius:10px}</style></head><body>"+html+"</body></html>");
        }
        catch
        {
            try{_ad.Dispose();}catch{}
        }
    }
}