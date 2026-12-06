using UASwitcher.Core;
namespace UASwitcher.UI;
public sealed class SettingsForm : Form
{
    public SettingsForm(AppPaths paths, BrainStore brain, bool paused)
    {
        Text="UASwitcher 2.0 — "+Localization.Get("settings");
        StartPosition=FormStartPosition.CenterScreen; MinimumSize=new Size(760,540); Size=new Size(860,620);
        BackColor=Color.FromArgb(246,248,251); Font=new Font("Segoe UI",9.5f);
        FormBorderStyle=FormBorderStyle.FixedDialog; MaximizeBox=false;
        var header=new Panel{Dock=DockStyle.Top,Height=76,BackColor=Color.White,Padding=new Padding(24,15,24,10)};
        header.Controls.Add(new Label{Text="UASwitcher 2.0",AutoSize=true,Font=new Font("Segoe UI Semibold",18),ForeColor=Color.FromArgb(30,45,65),Location=new Point(22,17)});
        header.Controls.Add(new Label{Text="Local-first keyboard assistant",AutoSize=true,ForeColor=Color.Gray,Location=new Point(25,48)});
        Controls.Add(header);
        var tabs=new TabControl{Dock=DockStyle.Fill,Padding=new Point(16,8)};
        tabs.TabPages.Add(CreatePage("Основне","Автозапуск","Сумісність і затримки","Гарячі клавіші","Автоматична заміна"));
        tabs.TabPages.Add(CreatePage("AI / Режими","Локальний рушій і словники","Personal Brain (SQLite)","Хмарний AI доступний у PRO за власним API-ключем","Ключ зберігається локально та не передається UAServer"));
        tabs.TabPages.Add(CreatePage("Правила","Винятки програм","Особисті правила та заблоковані заміни","RU Guard","Імпорт / експорт бібліотеки"));
        tabs.TabPages.Add(CreatePage("PRO та реклама","PRO — розширене AI-виправлення","Підключення через UA Project Manager","Рекламні пропозиції від UA Project Manager"));
        tabs.TabPages.Add(CreatePage("Статистика","Локальна статистика","Перевірка прикладів і тестування фраз","Журнал зберігається на цьому комп’ютері"));
        Controls.Add(tabs); tabs.BringToFront();
        var footer=new Panel{Dock=DockStyle.Bottom,Height=48,BackColor=Color.White};
        footer.Controls.Add(new Label{Text=paused?"Статус: пауза":"Статус: готовий",AutoSize=true,ForeColor=Color.DimGray,Location=new Point(20,16)});
        Controls.Add(footer);
    }
    private static TabPage CreatePage(string title,params string[] lines)
    {
        var page=new TabPage(title){BackColor=Color.FromArgb(246,248,251),Padding=new Padding(18)};
        var panel=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Padding=new Padding(8)};
        foreach(var line in lines){var card=new Panel{Width=760,Height=58,BackColor=Color.White,Margin=new Padding(0,0,0,10),Padding=new Padding(16)};card.Controls.Add(new Label{Text=line,AutoSize=true,Location=new Point(16,19),ForeColor=Color.FromArgb(45,55,70)});panel.Controls.Add(card);}
        page.Controls.Add(panel);return page;
    }
}