using System.Drawing.Drawing2D;
namespace UASwitcher.UI;
public sealed class RoundedPanel : Panel
{
    public int CornerRadius { get; set; }=12;
    public RoundedPanel(){DoubleBuffered=true;SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);}
    protected override void OnResize(EventArgs e){base.OnResize(e);UpdateRegion();}
    private void UpdateRegion()
    {
        if(Width<=0||Height<=0)return;
        using var path=CreatePath(new Rectangle(0,0,Width,Height),CornerRadius);
        Region=new Region(path);
    }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
        using var path=CreatePath(new Rectangle(0,0,Width-1,Height-1),CornerRadius);
        using var brush=new SolidBrush(BackColor);
        e.Graphics.FillPath(brush,path);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
        using var path=CreatePath(new Rectangle(0,0,Width-1,Height-1),CornerRadius);
        using var pen=new Pen(Color.FromArgb(232,236,242),1);
        e.Graphics.DrawPath(pen,path);
    }
    private static GraphicsPath CreatePath(Rectangle r,int radius)
    {
        var d=Math.Max(2,radius*2);var path=new GraphicsPath();
        path.AddArc(r.X,r.Y,d,d,180,90);path.AddArc(r.Right-d,r.Y,d,d,270,90);
        path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.X,r.Bottom-d,d,d,90,90);
        path.CloseFigure();return path;
    }
}
public sealed class RoundedButton : Button
{
    public int CornerRadius { get; set; }=9;
    public RoundedButton()
    {
        FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;
        BackColor=Color.FromArgb(36,99,168);ForeColor=Color.White;
        Cursor=Cursors.Hand;UseVisualStyleBackColor=false;
    }
    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);if(Width>0&&Height>0)
        {
            var d=CornerRadius*2;using var path=new GraphicsPath();
            path.AddArc(0,0,d,d,180,90);path.AddArc(Width-d,0,d,d,270,90);
            path.AddArc(Width-d,Height-d,d,d,0,90);path.AddArc(0,Height-d,d,d,90,90);path.CloseFigure();
            Region=new Region(path);
        }
    }
}
