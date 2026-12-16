// Nova Taskbar: macht aus der Windows-Taskleiste leuchtende Pillen.
// Es ändert keine Systemdateien. Beim Beenden sieht die Taskleiste wieder normal aus.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Forms;
using Microsoft.Win32;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        bool first;
        using (new Mutex(true, "NovaTaskbar_einmal", out first))
        using (EventWaitHandle open = new EventWaitHandle(false, EventResetMode.AutoReset, "NovaTaskbar_oeffnen"))
        {
            if (!first) { open.Set(); return; } // läuft schon: dort die Einstellungen öffnen
            Win.SetProcessDPIAware();
            Application.EnableVisualStyles();
            bool quiet = args.Length > 0 && args[0] == "/leise";
            using (NovaApp app = new NovaApp(!quiet, open)) Application.Run(app);
        }
    }
}

static class Win
{
    [StructLayout(LayoutKind.Sequential)]
    public struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    public struct Pair { public int X, Y; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct Blend { public byte Op, Flags, Alpha, Format; }

    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string name);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out Rect r);
    [DllImport("user32.dll")] public static extern int SetWindowRgn(IntPtr h, IntPtr region, bool redraw);
    [DllImport("user32.dll")] public static extern int GetWindowRgnBox(IntPtr h, out Rect r);
    [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int max);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int how);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint flags);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern IntPtr GetStyle(IntPtr h, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] public static extern IntPtr SetStyle(IntPtr h, int index, IntPtr value);
    [DllImport("user32.dll")] public static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);
    [DllImport("user32.dll")] public static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref Pair pos, ref Pair size, IntPtr src, ref Pair from, uint key, ref Blend blend, uint flags);
    [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateRoundRectRgn(int l, int t, int r, int b, int w, int h);
    [DllImport("gdi32.dll")] public static extern int CombineRgn(IntPtr to, IntPtr a, IntPtr b, int mode);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr o);
}

// Alles, was man einstellen kann
class Look
{
    public static readonly string[] ThemeNames = { "Nova", "Ozean", "Feuer", "Wald", "Schnee" };
    public static readonly int[][] Themes =
    {
        new int[] { 0xFF4FD8, 0x9D4DFF, 0x3A7DFF }, new int[] { 0x22E6FF, 0x3A7DFF, 0x1B2A8F },
        new int[] { 0xFFC93D, 0xFF6A2B, 0xE0204F }, new int[] { 0xB8F26B, 0x3DDC84, 0x0E8F7A },
        new int[] { 0xFFFFFF, 0xBFD4EA, 0x8FA3C0 }
    };

    public int[] Colors = (int[])Themes[0].Clone();
    public int Round = 100, Border = 2, Glow = 60, Clear = 12;
    public bool Split = true, Moving = true;

    static DateTime seen;

    // Hat ein anderes Programm (zum Beispiel Aura) die Einstellungen geändert?
    public bool Refresh()
    {
        try
        {
            DateTime now = File.GetLastWriteTimeUtc(FilePath);
            if (!File.Exists(FilePath) || now == seen) return false;
            Look l = Load();
            Colors = l.Colors; Round = l.Round; Border = l.Border; Glow = l.Glow; Clear = l.Clear; Split = l.Split; Moving = l.Moving;
            return true;
        }
        catch (Exception) { return false; } // Datei wird gerade geschrieben: gleich nochmal
    }

    static string FilePath { get { return Path.Combine(Application.StartupPath, "Einstellungen.txt"); } }

    public static Look Load()
    {
        Look l = new Look();
        try
        {
            seen = File.GetLastWriteTimeUtc(FilePath);
            foreach (string line in File.ReadAllLines(FilePath))
            {
                string[] p = line.Split('=');
                int v;
                if (p.Length != 2 || !int.TryParse(p[1], out v)) continue;
                if (p[0] == "Farbe1") l.Colors[0] = v & 0xFFFFFF;
                if (p[0] == "Farbe2") l.Colors[1] = v & 0xFFFFFF;
                if (p[0] == "Farbe3") l.Colors[2] = v & 0xFFFFFF;
                if (p[0] == "Rundung") l.Round = Limit(v, 0, 100);
                if (p[0] == "Rand") l.Border = Limit(v, 0, 6);
                if (p[0] == "Leuchten") l.Glow = Limit(v, 0, 100);
                if (p[0] == "Durchsichtig") l.Clear = Limit(v, 0, 60);
                if (p[0] == "Einzeln") l.Split = v != 0;
                if (p[0] == "Bewegung") l.Moving = v != 0;
            }
        }
        catch (Exception) { } // noch keine Datei: Standard
        return l;
    }

    public void Save()
    {
        try
        {
            File.WriteAllLines(FilePath, new string[] {
                "Farbe1=" + Colors[0], "Farbe2=" + Colors[1], "Farbe3=" + Colors[2], "Rundung=" + Round, "Rand=" + Border,
                "Leuchten=" + Glow, "Durchsichtig=" + Clear, "Einzeln=" + (Split ? 1 : 0), "Bewegung=" + (Moving ? 1 : 0) });
            seen = File.GetLastWriteTimeUtc(FilePath);
        }
        catch (Exception) { } // Ordner schreibgeschützt: gilt dann nur bis zum Beenden
    }

    static int Limit(int v, int a, int b) { return Math.Max(a, Math.Min(b, v)); }

    public LinearGradientBrush Brush(float width, float shift, int alpha)
    {
        LinearGradientBrush b = new LinearGradientBrush(new RectangleF(0, 0, width, 100), Color.Black, Color.Black, 0f);
        ColorBlend c = new ColorBlend(3);
        for (int i = 0; i < 3; i++) c.Colors[i] = Color.FromArgb(alpha, Color.FromArgb(255, Color.FromArgb(Colors[i])));
        c.Positions = new float[] { 0, 0.5f, 1 };
        b.InterpolationColors = c;
        b.WrapMode = WrapMode.TileFlipX;
        b.TranslateTransform(shift, 0);
        return b;
    }
}

class NovaApp : ApplicationContext
{
    const string RunKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";

    readonly Look look = Look.Load();
    readonly NotifyIcon tray = new NotifyIcon();
    readonly Glow glow = new Glow();
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    readonly Bar bar = new Bar();
    readonly Thread finder;
    volatile bool stop;
    SettingsForm window;
    int ticks;

    public NovaApp(bool showWindow, EventWaitHandle open)
    {
        tray.ContextMenuStrip = new ContextMenuStrip();
        tray.ContextMenuStrip.Items.Add("Anpassen", null, delegate { ShowSettings(); });
        tray.ContextMenuStrip.Items.Add("Beenden", null, delegate { ExitThread(); });
        tray.DoubleClick += delegate { ShowSettings(); };
        tray.Icon = AppIcon(look);
        tray.Text = "Nova Taskbar (Doppelklick zum Anpassen)";
        tray.Visible = true;

        // Die Symbole suchen dauert ein paar Millisekunden, deshalb im Hintergrund
        finder = new Thread(delegate() { while (!stop) { bar.Find(); Thread.Sleep(600); } });
        finder.IsBackground = true;
        finder.SetApartmentState(ApartmentState.MTA);
        finder.Start();

        timer.Interval = 66;
        timer.Tick += delegate
        {
            if (open.WaitOne(0)) ShowSettings();
            if (++ticks % 15 == 0 && look.Refresh() && window != null && !window.IsDisposed)
            {
                // Fenster mit den neuen Werten neu aufbauen
                bool shown = window.Visible;
                window.Dispose();
                if (shown) ShowSettings();
            }
            bar.Update(look);
            glow.Render(bar, look);
        };
        timer.Start();
        if (showWindow) ShowSettings();
    }

    void ShowSettings()
    {
        if (window == null || window.IsDisposed) window = new SettingsForm(look, delegate { ExitThread(); });
        window.Show();
        Win.ShowWindow(window.Handle, 9); // auch aus dem verkleinerten Zustand holen
        window.Activate();
    }

    protected override void ExitThreadCore()
    {
        stop = true;
        timer.Stop();
        finder.Join(3000);
        glow.Hide();
        bar.Reset();
        look.Save();
        tray.Visible = false;
        base.ExitThreadCore();
    }

    public static bool Autostart
    {
        get { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("NovaTaskbar") != null; }
        set
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                if (value) k.SetValue("NovaTaskbar", "\"" + Application.ExecutablePath + "\" /leise");
                else k.DeleteValue("NovaTaskbar", false);
        }
    }

    public static Icon AppIcon(Look look)
    {
        using (Bitmap b = new Bitmap(32, 32))
        {
            using (Graphics g = Graphics.FromImage(b))
            using (GraphicsPath p = Shapes.Pill(new RectangleF(1, 8, 30, 16), 8))
            using (Brush fill = look.Brush(31, 0, 255))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.FillPath(fill, p);
                g.FillEllipse(Brushes.White, 6, 13, 6, 6);
            }
            return Icon.FromHandle(b.GetHicon());
        }
    }
}

static class Shapes
{
    public static GraphicsPath Pill(RectangleF r, float radius)
    {
        GraphicsPath p = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d < 1) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}

// Die echte Taskleiste: wo sie liegt, wo ihre Symbole sind und wie sie ausgeschnitten wird
class Bar
{
    const int ExStyle = -20, Layered = 0x80000, TopMost = 8;

    public IntPtr Handle;
    public Win.Rect Place;
    public List<int[]> Pills = new List<int[]>();
    public int Edge, Radius;
    public bool Visible;

    readonly object gate = new object();
    List<int[]> parts = new List<int[]>();
    string last = "";
    IntPtr changed; // an diesem Fenster haben wir die Durchsichtigkeit eingeschaltet
    int lastClear = -1;

    public void Find()
    {
        try
        {
            IntPtr h = Win.FindWindow("Shell_TrayWnd", null);
            Win.Rect r;
            if (h == IntPtr.Zero || !Win.GetWindowRect(h, out r)) return;
            List<int[]> found = new List<int[]>();
            foreach (AutomationElement e in AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants,
                         new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button)))
            {
                System.Windows.Rect b = e.Current.BoundingRectangle;
                if (!b.IsEmpty && b.Width > 1) found.Add(new int[] { (int)b.Left - r.Left, (int)b.Right - r.Left });
            }
            lock (gate) parts = found;
        }
        catch (Exception) { } // Explorer startet gerade neu: gleich nochmal
    }

    public void Update(Look look)
    {
        Handle = Win.FindWindow("Shell_TrayWnd", null);
        Visible = Handle != IntPtr.Zero && Win.GetWindowRect(Handle, out Place) && Win.IsWindowVisible(Handle);
        if (!Visible) return;
        int w = Place.Right - Place.Left, h = Place.Bottom - Place.Top;
        if (w < h * 4 || h < 20) { Visible = false; return; } // nur waagerechte Taskleisten

        double scale = Win.GetDpiForWindow(Handle) / 96.0;
        Edge = (int)((3 + look.Border) * scale);
        Radius = (h - 2 * Edge) * look.Round / 200;
        int side = (int)(8 * scale);
        List<int[]> copy = new List<int[]>();
        if (look.Split) lock (gate) foreach (int[] p in parts) copy.Add((int[])p.Clone());
        Pills = Group(copy, w, side, scale);
        if (Pills.Count == 0) Pills.Add(new int[] { side, w - side });

        Cut(h);
        SetClear(look.Clear);

        // Im Vollbild liegt die Taskleiste hinten, dann verschwindet auch das Leuchten.
        bool inFront = ((long)Win.GetStyle(Handle, ExStyle) & TopMost) != 0;
        Visible = inFront && Place.Top < Screen.PrimaryScreen.Bounds.Bottom - 8 && !FullScreen();
    }

    void Cut(int h)
    {
        Win.Rect box;
        string now = Handle + "|" + h + "|" + Edge + "|" + Radius;
        foreach (int[] p in Pills) now += "|" + p[0] + "-" + p[1];
        if (now == last && Win.GetWindowRgnBox(Handle, out box) > 1) return;

        IntPtr all = IntPtr.Zero;
        foreach (int[] p in Pills)
        {
            IntPtr one = Win.CreateRoundRectRgn(p[0], Edge, p[1] + 1, h - Edge + 1, Radius * 2, Radius * 2);
            if (all == IntPtr.Zero) { all = one; continue; }
            Win.CombineRgn(all, all, one, 2); // 2 = zusammenfügen
            Win.DeleteObject(one);
        }
        if (Win.SetWindowRgn(Handle, all, true) == 0) Win.DeleteObject(all); // sonst gehört die Form jetzt Windows
        else last = now;
    }

    void SetClear(int percent)
    {
        if (percent == lastClear && changed == Handle) return;
        long style = (long)Win.GetStyle(Handle, ExStyle);
        if ((style & Layered) == 0) Win.SetStyle(Handle, ExStyle, (IntPtr)(style | Layered));
        Win.SetLayeredWindowAttributes(Handle, 0, (byte)(255 - percent * 255 / 100), 2);
        changed = Handle;
        lastClear = percent;
    }

    static bool FullScreen()
    {
        IntPtr f = Win.GetForegroundWindow();
        Win.Rect r;
        if (f == IntPtr.Zero || !Win.GetWindowRect(f, out r)) return false;
        StringBuilder name = new StringBuilder(64);
        Win.GetClassName(f, name, 64);
        string n = name.ToString();
        if (n == "Progman" || n == "WorkerW" || n == "Shell_TrayWnd") return false;
        Rectangle s = Screen.PrimaryScreen.Bounds;
        return r.Left <= s.Left && r.Top <= s.Top && r.Right >= s.Right && r.Bottom >= s.Bottom
            && !n.StartsWith("XamlExplorerHost") && n != "Windows.UI.Core.CoreWindow";
    }

    public void Reset()
    {
        IntPtr h = Win.FindWindow("Shell_TrayWnd", null);
        if (h == IntPtr.Zero) return;
        Win.SetWindowRgn(h, IntPtr.Zero, true);
        Win.SetLayeredWindowAttributes(h, 0, 255, 2);
        if (changed == h) Win.SetStyle(h, ExStyle, (IntPtr)((long)Win.GetStyle(h, ExStyle) & ~(long)Layered));
        last = "";
        lastClear = -1;
    }

    // Was nah beieinander liegt, kommt in dieselbe Pille.
    public static List<int[]> Group(List<int[]> parts, int width, int side, double scale)
    {
        List<int[]> pills = new List<int[]>();
        parts.Sort((a, b) => a[0].CompareTo(b[0]));
        int pad = (int)(10 * scale), gap = (int)(48 * scale);
        foreach (int[] p in parts)
        {
            int[] prev = pills.Count > 0 ? pills[pills.Count - 1] : null;
            if (prev != null && p[0] - prev[1] < gap) prev[1] = Math.Max(prev[1], p[1]);
            else pills.Add(new int[] { p[0], p[1] });
        }
        foreach (int[] p in pills)
        {
            p[0] = Math.Max(side, p[0] - pad);
            p[1] = Math.Min(width - side, p[1] + pad);
        }
        return pills;
    }
}

// Ein durchklickbares Fenster direkt hinter der Taskleiste. Es malt Rand und Leuchten.
class Glow : Form
{
    const int Above = 16;
    readonly Stopwatch clock = Stopwatch.StartNew();
    string last = "";

    public Glow()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Text = "Nova Taskbar Leuchten";
    }

    protected override bool ShowWithoutActivation { get { return true; } }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams p = base.CreateParams;
            p.ExStyle |= 0x80000 | 0x20 | 0x80 | 0x8 | 0x8000000; // mehrschichtig, durchklickbar, kein Symbol, vorn, nie aktiv
            return p;
        }
    }

    public void Render(Bar bar, Look look)
    {
        if (!bar.Visible) { if (Visible) Hide(); last = ""; return; }
        if (!Visible) Show();
        // Immer genau hinter der Taskleiste bleiben
        Win.SetWindowPos(Handle, bar.Handle, 0, 0, 0, 0, 0x1 | 0x2 | 0x10);

        int w = bar.Place.Right - bar.Place.Left, h = bar.Place.Bottom - bar.Place.Top;
        string now = bar.Place.Left + "," + bar.Place.Top + "," + w + "," + h + "," + bar.Edge + "," + bar.Radius + "," + look.Glow + "," + look.Border
                   + "," + look.Colors[0] + "," + look.Colors[1] + "," + look.Colors[2];
        foreach (int[] p in bar.Pills) now += "," + p[0] + "," + p[1];
        if (!look.Moving && now == last) return;
        last = now;

        float shift = look.Moving ? (float)(clock.Elapsed.TotalSeconds * 45 % 1400) : 0;
        using (Bitmap b = new Bitmap(w, h + Above, PixelFormat.Format32bppPArgb))
        {
            using (Graphics g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                foreach (int[] p in bar.Pills)
                {
                    RectangleF r = new RectangleF(p[0], bar.Edge + Above, p[1] - p[0], h - 2 * bar.Edge);
                    if (look.Glow > 0)
                        using (GraphicsPath path = Shapes.Pill(r, bar.Radius))
                        using (Brush soft = look.Brush(700, shift, 4 + look.Glow * 26 / 100))
                            for (int i = 1; i <= 7; i++)
                                using (Pen pen = new Pen(soft, look.Border * 2 + i * 3.4f))
                                {
                                    pen.LineJoin = LineJoin.Round;
                                    g.DrawPath(pen, path);
                                }
                    r.Inflate(look.Border, look.Border);
                    using (GraphicsPath path = Shapes.Pill(r, bar.Radius + look.Border))
                    using (Brush full = look.Brush(700, shift, 255)) g.FillPath(full, path);
                }
            }
            Present(b, bar.Place.Left, bar.Place.Top - Above);
        }
    }

    void Present(Bitmap b, int x, int y)
    {
        IntPtr screen = Win.GetDC(IntPtr.Zero), dc = Win.CreateCompatibleDC(screen), bits = b.GetHbitmap(Color.FromArgb(0)), old = Win.SelectObject(dc, bits);
        Win.Pair pos = new Win.Pair { X = x, Y = y }, size = new Win.Pair { X = b.Width, Y = b.Height }, from = new Win.Pair();
        Win.Blend blend = new Win.Blend { Alpha = 255, Format = 1 };
        Win.UpdateLayeredWindow(Handle, screen, ref pos, ref size, dc, ref from, 0, ref blend, 2);
        Win.SelectObject(dc, old);
        Win.DeleteObject(bits);
        Win.DeleteDC(dc);
        Win.ReleaseDC(IntPtr.Zero, screen);
    }
}

class SettingsForm : Form
{
    static readonly Color Back = Color.FromArgb(11, 11, 18), Card = Color.FromArgb(26, 26, 38), Mute = Color.FromArgb(164, 162, 180);
    readonly Look look;
    readonly List<Button> swatches = new List<Button>();
    readonly Button split, whole;

    public SettingsForm(Look look, Action quit)
    {
        this.look = look;
        Text = "Nova Taskbar";
        Icon = NovaApp.AppIcon(look);
        Font = new Font("Segoe UI", 10);
        BackColor = Back;
        ForeColor = Color.FromArgb(243, 242, 248);
        ClientSize = new Size(460, 590);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;

        Caption("Farben", 92);
        for (int i = 0; i < Look.Themes.Length; i++)
        {
            int[] theme = Look.Themes[i];
            Button b = MakeButton(Look.ThemeNames[i], 24 + i * 83, 116, 78, delegate { look.Colors = (int[])theme.Clone(); Changed(); });
            b.Paint += delegate(object o, PaintEventArgs e) { Strip(e.Graphics, theme, new Rectangle(8, 31, 62, 5)); };
            b.TextAlign = ContentAlignment.TopCenter;
        }
        for (int i = 0; i < 3; i++)
        {
            int index = i;
            Button b = MakeButton("Farbe " + (i + 1), 24 + i * 139, 166, 134, delegate { Pick(index); });
            swatches.Add(b);
        }
        Caption("Form", 222);
        split = MakeButton("Einzelne Pillen", 24, 246, 203, delegate { look.Split = true; Changed(); });
        whole = MakeButton("Eine lange Pille", 233, 246, 203, delegate { look.Split = false; Changed(); });
        MakeSlider("Rundung", 302, 100, look.Round, delegate(int v) { look.Round = v; });
        MakeSlider("Rand", 342, 6, look.Border, delegate(int v) { look.Border = v; });
        MakeSlider("Leuchten", 382, 100, look.Glow, delegate(int v) { look.Glow = v; });
        MakeSlider("Durchsichtig", 422, 60, look.Clear, delegate(int v) { look.Clear = v; });
        MakeCheck("Farben bewegen sich", 24, 466, look.Moving, delegate(bool v) { look.Moving = v; Changed(); });
        MakeCheck("Mit Windows starten", 233, 466, NovaApp.Autostart, delegate(bool v) { NovaApp.Autostart = v; });
        MakeButton("Schließen und weiterlaufen", 24, 520, 203, delegate { Close(); });
        MakeButton("Beenden, alles normal", 233, 520, 203, delegate { quit(); });
        Changed();
    }

    void Changed()
    {
        for (int i = 0; i < 3; i++)
        {
            Color c = Color.FromArgb(255, Color.FromArgb(look.Colors[i]));
            swatches[i].BackColor = c;
            swatches[i].ForeColor = c.GetBrightness() > 0.55f ? Color.Black : Color.White;
        }
        split.BackColor = look.Split ? Color.FromArgb(74, 58, 120) : Card;
        whole.BackColor = look.Split ? Card : Color.FromArgb(74, 58, 120);
        look.Save();
        Invalidate(true);
    }

    void Pick(int i)
    {
        using (ColorDialog d = new ColorDialog())
        {
            d.FullOpen = true;
            d.Color = Color.FromArgb(255, Color.FromArgb(look.Colors[i]));
            if (d.ShowDialog(this) != DialogResult.OK) return;
            look.Colors[i] = d.Color.ToArgb() & 0xFFFFFF;
            Changed();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using (Brush b = look.Brush(ClientSize.Width, 0, 255)) e.Graphics.FillRectangle(b, 0, 0, ClientSize.Width, 72);
        using (Font f = new Font("Segoe UI", 20, FontStyle.Bold))
        using (Brush dark = new SolidBrush(Color.FromArgb(look.Colors[1]).GetBrightness() > 0.7f ? Color.Black : Color.White))
            e.Graphics.DrawString("Nova Taskbar", f, dark, 18, 15);
    }

    static void Strip(Graphics g, int[] colors, Rectangle r)
    {
        Look l = new Look { Colors = colors };
        using (Brush b = l.Brush(r.Right, 0, 255)) g.FillRectangle(b, r);
    }

    void Caption(string text, int y)
    {
        Label l = new Label { Text = text, ForeColor = Mute, AutoSize = true, Location = new Point(21, y) };
        Controls.Add(l);
    }

    Button MakeButton(string text, int x, int y, int w, Action click)
    {
        Button b = new Button { Text = text, FlatStyle = FlatStyle.Flat, BackColor = Card, Bounds = new Rectangle(x, y, w, 42) };
        b.FlatAppearance.BorderSize = 0;
        b.Click += delegate { click(); };
        Controls.Add(b);
        return b;
    }

    void MakeSlider(string text, int y, int max, int value, Action<int> set)
    {
        Caption(text, y + 4);
        Slider s = new Slider(look, max, value) { Bounds = new Rectangle(130, y, 306, 30), AccessibleName = text };
        s.Moved += delegate(int v) { set(v); };
        s.MouseUp += delegate { look.Save(); };
        s.KeyUp += delegate { look.Save(); };
        Controls.Add(s);
    }

    void MakeCheck(string text, int x, int y, bool on, Action<bool> set)
    {
        CheckBox c = new CheckBox { Text = text, Checked = on, AutoSize = true, Location = new Point(x, y) };
        c.CheckedChanged += delegate { set(c.Checked); };
        Controls.Add(c);
    }
}

class Slider : Control
{
    readonly Look look;
    readonly int max;
    int value;
    public event Action<int> Moved;

    public Slider(Look look, int max, int value)
    {
        this.look = look;
        this.max = max;
        this.value = value;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
               | ControlStyles.Selectable | ControlStyles.SupportsTransparentBackColor, true);
        TabStop = true;
    }

    void Set(int v)
    {
        v = Math.Max(0, Math.Min(max, v));
        if (v == value) return;
        value = v;
        Invalidate();
        if (Moved != null) Moved(v);
    }

    void FromMouse(int x) { Set((int)Math.Round((x - 10) * max / (double)(Width - 60))); }

    protected override void OnMouseDown(MouseEventArgs e) { Focus(); if (e.Button == MouseButtons.Left) FromMouse(e.X); base.OnMouseDown(e); }
    protected override void OnMouseMove(MouseEventArgs e) { if (e.Button == MouseButtons.Left) FromMouse(e.X); base.OnMouseMove(e); }
    protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        int step = Math.Max(1, max / 20);
        if (e.KeyCode == Keys.Left) Set(value - step);
        if (e.KeyCode == Keys.Right) Set(value + step);
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float length = Width - 60, x = 10 + length * value / max, y = Height / 2f;
        using (Brush empty = new SolidBrush(Color.FromArgb(48, 48, 66)))
        using (GraphicsPath p = Shapes.Pill(new RectangleF(10, y - 3, length, 6), 3)) g.FillPath(empty, p);
        if (x > 12)
            using (Brush full = look.Brush(length + 10, 0, 255))
            using (GraphicsPath p = Shapes.Pill(new RectangleF(10, y - 3, x - 10, 6), 3)) g.FillPath(full, p);
        g.FillEllipse(Brushes.White, x - 8, y - 8, 16, 16);
        if (Focused) using (Pen ring = new Pen(Color.FromArgb(look.Colors[0] | unchecked((int)0xFF000000)), 2)) g.DrawEllipse(ring, x - 9, y - 9, 18, 18);
        using (Brush b = new SolidBrush(ForeColor)) g.DrawString(value.ToString(), Font, b, Width - 38, y - 10);
    }
}
