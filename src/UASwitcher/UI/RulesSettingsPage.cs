using UASwitcher.Core;
namespace UASwitcher.UI;
public sealed class RulesSettingsPage : TabPage
{
    private readonly BrainStore _brain;
    private readonly DataGridView _grid=new(){Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,MultiSelect=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,RowHeadersVisible=false,BackgroundColor=Color.White,BorderStyle=BorderStyle.None};
    private readonly TextBox _source=new(){Width=190,PlaceholderText="Наприклад: ццц"};
    private readonly TextBox _replacement=new(){Width=260,PlaceholderText="Наприклад: сквира"};
    private readonly Label _status=new(){AutoSize=true,ForeColor=Color.DimGray};
    public RulesSettingsPage(BrainStore brain):base(Localization.Get("rules"))
    {
        _brain=brain;BackColor=Color.FromArgb(246,248,251);Padding=new Padding(18);
        var title=new Label{Text=Localization.Current==UiLanguage.Ukrainian?"Швидкі заміни":"Quick replacements",AutoSize=true,Font=new Font("Segoe UI Semibold",15),Location=new Point(18,14)};
        var description=new Label{Text=Localization.Current==UiLanguage.Ukrainian?"Створюйте власні скорочення. Після пробілу або розділового знака UASwitcher замінить слово. Правила зберігаються локально та входять у резервну копію.":"Create your own shortcuts. A word is replaced when you type a space or punctuation. Rules are stored locally and included in backups.",AutoSize=false,Width=680,Height=42,Location=new Point(20,48),ForeColor=Color.DimGray};
        _source.Location=new Point(20,100);_replacement.Location=new Point(225,100);
        var save=new RoundedButton{Text=Localization.Get("save"),Width=90,Height=32,Location=new Point(420,98)};
        var add=new Button{Text=Localization.Current==UiLanguage.Ukrainian?"Нова":"New",Width=85,Height=32,Location=new Point(520,98)};
        var delete=new Button{Text=Localization.Current==UiLanguage.Ukrainian?"Видалити":"Delete",Width=85,Height=32,Location=new Point(615,98)};
        save.Click+=(_,_)=>SaveRule();add.Click+=(_,_)=>{_grid.ClearSelection();_grid.CurrentCell=null;_source.Clear();_replacement.Clear();};delete.Click+=(_,_)=>DeleteRule();
        _grid.Columns.Add("source",Localization.Current==UiLanguage.Ukrainian?"Що вводити":"When typed");
        _grid.Columns.Add("replacement",Localization.Current==UiLanguage.Ukrainian?"На що замінити":"Replace with");
        _grid.Location=new Point(20,145);_grid.Size=new Size(690,300);_grid.Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right;
        _grid.SelectionChanged+=(_,_)=>LoadSelected();
        _status.Location=new Point(20,455);_status.Anchor=AnchorStyles.Bottom|AnchorStyles.Left;
        Controls.AddRange(new Control[]{title,description,_source,_replacement,save,add,delete,_grid,_status});
        RefreshRules();
    }
    private void RefreshRules()
    {
        _grid.Rows.Clear();
        foreach(var rule in _brain.LoadQuickReplacements().GroupBy(x=>x.RawToken,StringComparer.OrdinalIgnoreCase).Select(g=>g.First()))
            _grid.Rows.Add(rule.RawToken,rule.CorrectedText);
    }
    private void LoadSelected()
    {
        if(_grid.CurrentRow is null)return;
        _source.Text=Convert.ToString(_grid.CurrentRow.Cells[0].Value)??"";
        _replacement.Text=Convert.ToString(_grid.CurrentRow.Cells[1].Value)??"";
    }
    private void SaveRule()
    {
        try
        {
            var source=_source.Text.Trim();var replacement=_replacement.Text.Trim();
            if(string.IsNullOrWhiteSpace(source)||string.IsNullOrWhiteSpace(replacement)){_status.Text=Localization.Current==UiLanguage.Ukrainian?"Заповніть обидва поля.":"Fill in both fields.";return;}
            var oldSource=_grid.CurrentRow is null?"":Convert.ToString(_grid.CurrentRow.Cells[0].Value)??"";
            if(oldSource.Length>0&&!oldSource.Equals(source,StringComparison.OrdinalIgnoreCase))_brain.DeleteQuickReplacement(oldSource);
            _brain.DeleteQuickReplacement(source);
            AppSettingsTransfer.SaveQuickReplacement(_brain,source,replacement);
            RefreshRules();_status.Text=Localization.Get("saved");
        }
        catch(Exception ex){_status.Text=ex.Message;}
    }
    private void DeleteRule()
    {
        var source=_source.Text.Trim();
        if(source.Length==0&&_grid.CurrentRow is not null)source=Convert.ToString(_grid.CurrentRow.Cells[0].Value)??"";
        if(source.Length==0)return;
        _brain.DeleteQuickReplacement(source);_source.Clear();_replacement.Clear();RefreshRules();
        _status.Text=Localization.Current==UiLanguage.Ukrainian?"Правило видалено":"Rule deleted";
    }
}