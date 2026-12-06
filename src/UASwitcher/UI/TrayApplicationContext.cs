using UASwitcher.Core;
namespace UASwitcher.UI;
public sealed class TrayApplicationContext : ApplicationContext
{
    private readonly NotifyIcon _tray;
    private readonly AppPaths _paths;
    private readonly BrainStore _brain;
    private bool _paused;
    public TrayApplicationContext(AppPaths paths, BrainStore brain)
    {
        _paths=paths; _brain=brain;
        var settings=UserSettings.Load(paths.SettingsFile);
        Localization.Current=settings.Language=="en"?UiLanguage.English:UiLanguage.Ukrainian;
        _tray=new NotifyIcon { Icon=SystemIcons.Application, Text="UASwitcher 2.0", Visible=true };
        _tray.MouseClick += TrayMouseClick;
        RebuildMenu();
    }
    private void TrayMouseClick(object? sender, MouseEventArgs e)
    {
        if(e.Button==MouseButtons.Left) OpenSettings();
    }
    private void RebuildMenu()
    {
        var menu=new ContextMenuStrip { ShowImageMargin=false, Renderer=new ToolStripProfessionalRenderer() };
        menu.Items.Add(Localization.Get("settings"),null,(_,_)=>OpenSettings());
        menu.Items.Add(new ToolStripSeparator());
        var language=new ToolStripMenuItem(Localization.Get("language"));
        language.DropDownItems.Add("Українська",null,(_,_)=>SetLanguage(UiLanguage.Ukrainian));
        language.DropDownItems.Add("English",null,(_,_)=>SetLanguage(UiLanguage.English));
        menu.Items.Add(language);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_paused?Localization.Get("resume"):Localization.Get("pause"),null,(_,_)=>{_paused=!_paused;_tray.Text=_paused?"UASwitcher 2.0 — paused":"UASwitcher 2.0";RebuildMenu();});
        menu.Items.Add(Localization.Get("exit"),null,(_,_)=>ExitThread());
        _tray.ContextMenuStrip=menu;
    }
    private void SetLanguage(UiLanguage language){Localization.Current=language;var settings=UserSettings.Load(_paths.SettingsFile);settings.Language=language==UiLanguage.English?"en":"uk";settings.Save(_paths.SettingsFile);RebuildMenu();}
    private void OpenSettings(){using var form=new SettingsForm(_paths,_brain,_paused);form.ShowDialog();}
    protected override void ExitThreadCore(){_tray.Visible=false;_tray.Dispose();_brain.Dispose();base.ExitThreadCore();}
}