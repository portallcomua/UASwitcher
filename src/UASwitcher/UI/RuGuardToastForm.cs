namespace UASwitcher.UI;

internal sealed class RuGuardToastForm : Form
{
    private readonly System.Windows.Forms.Timer _closeTimer;
    private static RuGuardToastForm? _active;

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x08000000 | 0x00000080 | 0x00000008;
            return cp;
        }
    }

    private RuGuardToastForm(string message)
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = Color.FromArgb(24, 32, 48);
        Size = new Size(410, 96);

        var accent = new Panel { Dock = DockStyle.Left, Width = 6, BackColor = Color.FromArgb(255, 205, 0) };
        var topAccent = new Panel { Dock = DockStyle.Top, Height = 3, BackColor = Color.FromArgb(0, 91, 187) };

        var title = new Label
        {
            Text = "UASwitcher — Захист розкладки (UK)",
            ForeColor = Color.FromArgb(255, 213, 79),
            Font = new Font("Segoe UI Semibold", 10f),
            AutoSize = true,
            Location = new Point(18, 12)
        };

        var body = new Label
        {
            Text = message,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9.2f),
            AutoSize = false,
            Location = new Point(18, 36),
            Size = new Size(376, 48)
        };

        Controls.AddRange(new Control[] { body, title, accent, topAccent });

        var area = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 720);
        Location = new Point(area.Right - Width - 18, area.Bottom - Height - 18);

        Click += (_, _) => Close();
        title.Click += (_, _) => Close();
        body.Click += (_, _) => Close();

        _closeTimer = new System.Windows.Forms.Timer { Interval = 3800 };
        _closeTimer.Tick += (_, _) => Close();
        _closeTimer.Start();
    }

    public static void ShowToast(string message)
    {
        try
        {
            if (_active is { IsDisposed: false }) _active.Close();
            _active = new RuGuardToastForm(message);
            _active.Show();
        }
        catch { }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _closeTimer.Dispose();
        base.Dispose(disposing);
    }
}
