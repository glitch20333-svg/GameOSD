using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new Overlay());
    }
}

sealed class Overlay : Form
{
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint key);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);

    readonly FpsMonitor fps = new();
    readonly Sensors sensors = new();
    readonly System.Windows.Forms.Timer timer = new() { Interval = 250 };
    readonly Font font = new("Consolas", 14, FontStyle.Bold, GraphicsUnit.Pixel);
    volatile string[] stats = Array.Empty<string>();
    volatile bool closing;
    Task poller;
    int corner, gamePid;
    bool enabled = true;
    Rectangle screen;

    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    // These use D3D too, but are not games. Add your own here.
    static readonly string[] Ignore = { "explorer", "dwm", "chrome", "msedge", "firefox", "brave",
        "opera", "vlc", "Code", "devenv", "Discord", "ApplicationFrameHost", "SearchHost" };

    // A game = foreground window covering its whole monitor, presenting D3D frames
    bool FindGame()
    {
        var h = GetForegroundWindow();
        GetWindowThreadProcessId(h, out gamePid);
        if (!GetWindowRect(h, out var r)) return false;
        screen = Screen.FromHandle(h).Bounds;
        if (r.L > screen.Left || r.T > screen.Top || r.R < screen.Right || r.B < screen.Bottom)
            return false;
        try
        {
            using var proc = System.Diagnostics.Process.GetProcessById(gamePid);
            if (Ignore.Contains(proc.ProcessName, StringComparer.OrdinalIgnoreCase)) return false;
        }
        catch (ArgumentException) { return false; }
        return fps.Read(gamePid).fps > 0;
    }

    public Overlay()
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        DoubleBuffered = true;
        BackColor = Color.Black;
        Opacity = 0;
    }

    // layered, click-through, topmost, hidden from Alt+Tab, never takes focus
    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            p.ExStyle |= 0x80000 | 0x20 | 0x8 | 0x80 | 0x08000000;
            return p;
        }
    }
    protected override bool ShowWithoutActivation => true;

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        float k = DeviceDpi / 96f;
        ClientSize = new Size((int)(170 * k), (int)(84 * k));
        // Ctrl+Shift+O show/hide, M move corner, Q quit
        int id = 1;
        foreach (var key in new[] { Keys.O, Keys.M, Keys.Q })
            RegisterHotKey(Handle, id++, 0x2 | 0x4, (uint)key);
        poller = Task.Run(async () =>
        {
            while (!closing) { stats = sensors.Read(); await Task.Delay(1000); }
        });
        timer.Tick += (_, _) =>
        {
            bool show = enabled && FindGame();
            Opacity = show ? 0.8 : 0;
            if (!show) return;
            Place();
            TopMost = true;
            Invalidate();
        };
        timer.Start();
    }

    void Place()
    {
        var a = screen;
        Location = new Point(corner is 1 or 2 ? a.Right - Width - 10 : a.Left + 10,
                             corner >= 2 ? a.Bottom - Height - 10 : a.Top + 10);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x312)
        {
            int id = (int)m.WParam;
            if (id == 1) enabled = !enabled;
            if (id == 2) corner = (corner + 1) % 4;
            if (id == 3) Close();
        }
        base.WndProc(ref m);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.ScaleTransform(DeviceDpi / 96f, DeviceDpi / 96f);
        var f = fps.Read(gamePid).fps;
        int y = 6;
        void Line(string s, Brush br) { g.DrawString(s, font, br, 8, y); y += 18; }

        Line($"FPS  {f:0}", Brushes.Lime);
        double r = fps.RealFps(gamePid);
        if (r > 0)
        {
            int x = (int)Math.Round(f / r);
            Line(x >= 2 ? $"REAL {r:0}  FG x{x}" : $"REAL {r:0}  FG off", Brushes.Cyan);
        }
        foreach (var s in stats) Line(s, Brushes.White);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        closing = true;
        timer.Stop();
        poller?.Wait(2000);
        fps.Dispose();
        sensors.Dispose();
        base.OnFormClosed(e);
    }
}
