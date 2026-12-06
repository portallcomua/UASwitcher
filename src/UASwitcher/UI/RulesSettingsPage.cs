using UASwitcher.Core;
namespace UASwitcher.UI;
public sealed class RulesSettingsPage : TabPage
{
    private readonly BrainStore _brain;
    private readonly Label _status=new(){AutoSize=true,ForeColor=Color.DimGray};
    public RulesSettingsPage(BrainStore brain):base(Localization.Get("rules"))
    {
        _brain=brain;BackColor=Color.FromArgb(246,248,251);Padding=new Padding(24);
        var title=new Label{Text=Localization.Get("brain_io"),AutoSize=true,Font=new Font("Segoe UI Semibold",14),Location=new Point(24,24)};
        var description=new Label{Text=Localization.Current==UiLanguage.Ukrainian?"Експорт та імпорт особистих правил з brain.db у JSON.":"Export and import personal rules from brain.db as JSON.",AutoSize=true,Location=new Point(24,58)};
        var export=new RoundedButton{Text=Localization.Current==UiLanguage.Ukrainian?"Експортувати бібліотеку":"Export library",Width=170,Height=38,Location=new Point(24,105)};
        var import=new Button{Text=Localization.Current==UiLanguage.Ukrainian?"Імпортувати бібліотеку":"Import library",Width=170,Height=38,Location=new Point(210,105)};
        _status.Location=new Point(24,160);
        export.Click+=(_,_)=>Export();
        import.Click+=(_,_)=>Import();
        Controls.AddRange(new Control[]{title,description,export,import,_status});
    }
    private void Export()
    {
        using var dialog=new SaveFileDialog{Filter="UASwitcher Brain (*.json)|*.json",FileName="brain_export.json"};
        if(dialog.ShowDialog()!=DialogResult.OK)return;
        try{BrainLibraryTransfer.Export(_brain,dialog.FileName);_status.Text=Localization.Current==UiLanguage.Ukrainian?"Бібліотеку експортовано":"Library exported";}
        catch(Exception ex){_status.Text=ex.Message;}
    }
    private void Import()
    {
        using var dialog=new OpenFileDialog{Filter="UASwitcher Brain (*.json)|*.json"};
        if(dialog.ShowDialog()!=DialogResult.OK)return;
        try{var count=BrainLibraryTransfer.Import(_brain,dialog.FileName);_status.Text=(Localization.Current==UiLanguage.Ukrainian?"Імпортовано правил: ":"Rules imported: ")+count;}
        catch(Exception ex){_status.Text=ex.Message;}
    }
}