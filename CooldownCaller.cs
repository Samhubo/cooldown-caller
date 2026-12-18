using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Speech.Synthesis;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

static class Native
{
    public delegate IntPtr Hook(int code, IntPtr w, IntPtr l);
    [StructLayout(LayoutKind.Sequential)] public struct MouseData { public int x, y, data, flags, time; public IntPtr extra; }
    [StructLayout(LayoutKind.Sequential)] public struct Input { public int type; public int dx, dy, data, flags, time; public IntPtr extra; }
    [DllImport("user32.dll")] public static extern IntPtr SetWindowsHookEx(int id, Hook proc, IntPtr mod, int thread);
    [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll")] public static extern IntPtr GetModuleHandle(string name);
    [DllImport("user32.dll")] public static extern int SendInput(int n, Input[] i, int size);
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, int mod, int key);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();

    [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct Blend { public byte op, flags, alpha, format; }
    [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("user32.dll")] public static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref Point at, ref Size size, IntPtr src, ref Point from, int key, ref Blend blend, int flags);
    [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);

    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool AttachThreadInput(int from, int to, bool attach);
    [DllImport("kernel32.dll")] public static extern int GetCurrentThreadId();
    [DllImport("kernel32.dll")] public static extern IntPtr GetCurrentThread();
    [DllImport("kernel32.dll")] public static extern bool SetThreadPriority(IntPtr thread, int priority);
    [DllImport("winmm.dll")] public static extern int timeBeginPeriod(int ms);
    [DllImport("winmm.dll")] public static extern int timeEndPeriod(int ms);

    public static void Button(int flags)
    {
        Input[] i = { new Input { type = 0, flags = flags } };
        SendInput(1, i, Marshal.SizeOf(typeof(Input)));
    }
}

class Settings
{
    public Rectangle Area = Rectangle.Empty;
    public int Warn = 2, Cps = 12, Opacity = 90, BackOpacity = 70, Scale = 100, Wind = 0;
    // Key display style. Colours are stored as RRGGBB; KeySize 0 means "take it from the old size setting".
    public int KeyColor = 0x121216, PressedColor = 0xFF4664, TextColor = 0xFF4664, PressedText = 0xFFFFFF, BorderColor = 0x121216;
    public int KeySize = 0, KeyRound = 10, KeySpacing = 4, TimerRound = 16;
    public bool StyleTimers = true;
    public bool Voice = true, Toggle = false, RobloxOnly = true, RightToo = false, Timers = true, Keys = true;
    public Point TimerPos = new Point(60, 200), KeyPos = new Point(60, 100);
    string File_;

    public void Save()
    {
        var lines = new List<string>();
        foreach (var f in typeof(Settings).GetFields())
        {
            object v = f.GetValue(this);
            if (v is Rectangle) { var r = (Rectangle)v; v = r.X + "," + r.Y + "," + r.Width + "," + r.Height; }
            if (v is Point) { var p = (Point)v; v = p.X + "," + p.Y; }
            lines.Add(f.Name + "=" + v);
        }
        var text = string.Join("\r\n", lines.ToArray());
        if (text == saved) return;
        try
        {
            // Written next to the real file first, so a crash halfway cannot leave it broken.
            File.WriteAllText(File_ + ".tmp", text);
            if (File.Exists(File_)) File.Replace(File_ + ".tmp", File_, null); else File.Move(File_ + ".tmp", File_);
            saved = text;
        }
        catch (IOException) { } catch (UnauthorizedAccessException) { } // tried again a second later
    }
    string saved; // private, so it is not written as a setting

    public static Settings Load(string file)
    {
        var s = new Settings { File_ = file };
        if (!File.Exists(file)) return s;
        foreach (var line in File.ReadAllLines(file))
        {
            var kv = line.Split('=');
            var f = kv.Length == 2 ? typeof(Settings).GetField(kv[0]) : null;
            if (f == null) continue;
            try
            {
                var n = kv[1].Split(',');
                if (f.FieldType == typeof(Rectangle)) f.SetValue(s, new Rectangle(int.Parse(n[0]), int.Parse(n[1]), int.Parse(n[2]), int.Parse(n[3])));
                else if (f.FieldType == typeof(Point)) f.SetValue(s, new Point(int.Parse(n[0]), int.Parse(n[1])));
                else f.SetValue(s, Convert.ChangeType(kv[1], f.FieldType));
            }
            catch (FormatException) { }
        }
        return s;
    }
}

static class Reader
{
    static OcrEngine engine;

    static byte[] px = new byte[0];
    static readonly object gate = new object();

    static List<OcrWord> Words(Bitmap src, out double k)
    {
        if (engine == null) engine = OcrEngine.TryCreateFromLanguage(new Windows.Globalization.Language("en-US"));
        if (engine == null) engine = OcrEngine.TryCreateFromUserProfileLanguages();
        if (engine == null) throw new InvalidOperationException("Windows has no OCR language installed. Add English under Settings > Time & Language > Language.");
        k = Math.Min(3.0, (double)OcrEngine.MaxImageDimension / Math.Max(src.Width, src.Height));
        int w = (int)(src.Width * k), h = (int)(src.Height * k);
        using (var big = new Bitmap(w, h, PixelFormat.Format32bppArgb))
        {
            using (var g = Graphics.FromImage(big))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.DrawImage(src, 0, 0, w, h);
            }
            // Bright or coloured text on a dark box becomes black on white, which OCR reads far better.
            var data = big.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, big.PixelFormat);
            if (px.Length != data.Stride * h) px = new byte[data.Stride * h];
            Marshal.Copy(data.Scan0, px, 0, px.Length);
            big.UnlockBits(data);
            for (int i = 0; i < px.Length; i += 4)
            {
                byte v = (byte)(255 - Math.Max(px[i], Math.Max(px[i + 1], px[i + 2])));
                px[i] = px[i + 1] = px[i + 2] = v; px[i + 3] = 255;
            }
        }
        var buffer = Windows.Security.Cryptography.CryptographicBuffer.CreateFromByteArray(px);
        var words = new List<OcrWord>();
        using (var soft = SoftwareBitmap.CreateCopyFromBuffer(buffer, BitmapPixelFormat.Bgra8, w, h))
            foreach (var line in Wait(engine.RecognizeAsync(soft)).Lines) words.AddRange(line.Words);
        return words;
    }

    // Returns the text rows found in the image, words on the same height joined left to right.
    public static List<string> Read(Bitmap src)
    {
        double k; List<OcrWord> words;
        lock (gate) words = Words(src, out k);
        words.Sort((a, b) => a.BoundingRect.Y.CompareTo(b.BoundingRect.Y));
        var rows = new List<List<OcrWord>>();
        foreach (var w in words)
        {
            var last = rows.Count > 0 ? rows[rows.Count - 1] : null;
            if (last != null && SameRow(w, last[0])) last.Add(w);
            else rows.Add(new List<OcrWord> { w });
        }
        var text = new List<string>();
        foreach (var row in rows)
        {
            row.Sort((a, b) => a.BoundingRect.X.CompareTo(b.BoundingRect.X));
            text.Add(string.Join(" ", row.ConvertAll(w => w.Text).ToArray()));
        }
        return text;
    }

    // Looks for "name ... 4.5s" rows anywhere on a screenshot and returns a box around them.
    public static Rectangle Find(Bitmap screen)
    {
        double k; List<OcrWord> words;
        lock (gate) words = Words(screen, out k);
        var found = new List<Rectangle>();
        foreach (var t in words)
        {
            if (!Regex.IsMatch(t.Text, @"^\d{1,3}([.,]\d[sS5]?|[sS])$")) continue;
            var box = Box(t, k); bool named = false;
            foreach (var w in words)
            {
                var b = Box(w, k);
                if (!SameRow(w, t) || b.Right > box.Right || Box(t, k).Left - b.Right > 260 || !Regex.IsMatch(w.Text, "[A-Za-z]{3}")) continue;
                box = Rectangle.Union(box, b); named = true;
            }
            if (named) found.Add(box);
        }
        // The list is the biggest group of rows whose times line up on the right.
        var best = new List<Rectangle>();
        foreach (var a in found)
        {
            var group = found.FindAll(b => Math.Abs(b.Right - a.Right) < 40 && Math.Abs(b.Y - a.Y) < 400);
            if (group.Count > best.Count) best = group;
        }
        if (best.Count == 0) return Rectangle.Empty;
        var all = best[0];
        foreach (var b in best) all = Rectangle.Union(all, b);
        all = Rectangle.FromLTRB(all.Left - 60, all.Top - 110, all.Right + 16, all.Bottom + 110); // room for longer names and lists
        all.Intersect(new Rectangle(Point.Empty, screen.Size));
        return all;
    }
    static Rectangle Box(OcrWord w, double k) { var r = w.BoundingRect; return new Rectangle((int)(r.X / k), (int)(r.Y / k), (int)(r.Width / k), (int)(r.Height / k)); }
    static bool SameRow(OcrWord a, OcrWord b) { return Math.Abs(Mid(a) - Mid(b)) < Math.Max(a.BoundingRect.Height, b.BoundingRect.Height) * 0.7; }
    static T Wait<T>(Windows.Foundation.IAsyncOperation<T> op)
    {
        while (op.Status == Windows.Foundation.AsyncStatus.Started) Thread.Sleep(2);
        return op.GetResults();
    }
    static double Mid(OcrWord w) { return w.BoundingRect.Y + w.BoundingRect.Height / 2; }

    // Removes accents and turns digits inside a word back into the letters they usually are.
    public static string Clean(string name)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var c in name.Normalize(System.Text.NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        var t = sb.ToString();
        t = Regex.Replace(t, @"(?<=[A-Za-z])[01568](?=[A-Za-z])|(?<=[A-Za-z])[01568]\b", m => "olsgb"["01568".IndexOf(m.Value[0])].ToString());
        return Regex.Replace(t, @"[^A-Za-z0-9' \-]", "").Trim();
    }

    static readonly Regex Row = new Regex(@"^(?<name>.*?[A-Za-z]{2}.*?)\s+(?<sec>\d{1,3}(\s?[.,]\s?\d)?)\s*[sS5]?$");
    public static bool Parse(string text, out string name, out double seconds)
    {
        name = null; seconds = 0;
        var m = Row.Match(text.Trim());
        if (!m.Success) return false;
        name = Clean(m.Groups["name"].Value);
        return double.TryParse(m.Groups["sec"].Value.Replace(" ", "").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out seconds)
            && seconds > 0 && seconds <= 300;
    }
}

// Each profile is a folder with its own settings.txt and moves.txt.
static class Profiles
{
    public static string Root = Path.Combine(Application.StartupPath, "profiles");
    public static string Active = "Main";

    static string Folder(string name) { return Path.Combine(Root, name); }
    static string ActiveFile { get { return Path.Combine(Root, "active.txt"); } }
    public static string MovesFile { get { return Path.Combine(Folder(Active), "moves.txt"); } }

    public static List<string> All()
    {
        var names = new List<string>();
        if (Directory.Exists(Root)) foreach (var d in Directory.GetDirectories(Root)) names.Add(Path.GetFileName(d));
        if (names.Count == 0) names.Add(Active);
        names.Sort(StringComparer.OrdinalIgnoreCase);
        return names;
    }

    // First start: whatever was set up before profiles existed becomes the profile "Main".
    public static Settings Open()
    {
        try
        {
            if (!Directory.Exists(Root) || Directory.GetDirectories(Root).Length == 0)
            {
                Directory.CreateDirectory(Folder("Main"));
                CopyFiles(Path.GetDirectoryName(Root), Folder("Main"));
            }
            if (File.Exists(ActiveFile)) Active = File.ReadAllText(ActiveFile).Trim();
            if (Problem(Active) != null || !Directory.Exists(Folder(Active))) Active = All()[0];
        }
        catch (IOException) { } catch (UnauthorizedAccessException) { } // read-only folder: works, but cannot save
        return Load();
    }
    public static Settings Load()
    {
        var s = Settings.Load(Path.Combine(Folder(Active), "settings.txt"));
        if (s.KeySize == 0) s.KeySize = Math.Max(30, Math.Min(140, 58 * s.Scale / 100));
        return s;
    }
    static void CopyFiles(string from, string to)
    {
        foreach (var f in new[] { "settings.txt", "moves.txt" })
            if (File.Exists(Path.Combine(from, f))) File.Copy(Path.Combine(from, f), Path.Combine(to, f), true);
    }

    // Why a name cannot be used as a folder, or null if it can.
    public static string Problem(string name)
    {
        if (name.Trim().Length == 0) return "Type a name first.";
        if (name.Length > 24) return "That name is too long (24 letters at most).";
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name != name.Trim().TrimEnd('.') || Regex.IsMatch(name, @"^(con|prn|aux|nul|com\d|lpt\d)(\..*)?$", RegexOptions.IgnoreCase)) return "Windows does not allow that name. Try plain letters and numbers.";
        return null;
    }
    static void Free(string name)
    {
        var why = Problem(name) ?? (Directory.Exists(Folder(name)) ? "There is already a profile called " + name + "." : null);
        if (why != null) throw new InvalidOperationException(why);
    }
    public static void Use(string name) { Active = name; File.WriteAllText(ActiveFile, name); }
    public static void Create(string name) { Free(name); Directory.CreateDirectory(Folder(name)); CopyFiles(Folder(Active), Folder(name)); }
    public static void Rename(string from, string to)
    {
        Free(to); Directory.Move(Folder(from), Folder(to));
        if (from == Active) Use(to);
    }
    public static void Delete(string name)
    {
        if (name == Active) throw new InvalidOperationException("Switch to another profile before deleting this one.");
        foreach (var f in new[] { "settings.txt", "moves.txt", "settings.txt.tmp" }) File.Delete(Path.Combine(Folder(name), f));
        Directory.Delete(Folder(name)); // only removes an empty folder, so nothing else can be lost
    }
}

// Gets new versions from the GitHub releases page. Nothing about the user is sent.
static class Updater
{
    public const string Repo = "https://github.com/Samhubo/cooldown-caller";
    public static string Restart; // set once a new version is in place, started after this one has closed

    public static Version Current { get { return Short(System.Reflection.Assembly.GetExecutingAssembly().GetName().Version); } }
    static Version Short(Version v) { return new Version(v.Major, v.Minor, Math.Max(0, v.Build)); }

    // GitHub redirects /releases/latest to /releases/tag/vX.Y.Z, so the address alone gives the version.
    public static Version Latest()
    {
        System.Net.ServicePointManager.SecurityProtocol |= (System.Net.SecurityProtocolType)3072; // TLS 1.2
        var ask = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(Repo + "/releases/latest?t=" + DateTime.UtcNow.Ticks); // unique, as GitHub caches the answer for a few minutes
        ask.AllowAutoRedirect = false; ask.Method = "HEAD"; ask.UserAgent = "CooldownCaller"; ask.Timeout = 15000;
        using (var answer = ask.GetResponse())
        {
            var m = Regex.Match(answer.Headers["Location"] ?? "", @"/releases/tag/v(\d+\.\d+\.\d+)$");
            if (!m.Success) throw new InvalidOperationException("no release was found on GitHub");
            return new Version(m.Groups[1].Value);
        }
    }

    // Downloads that version, checks it, then swaps it in. Windows allows renaming a running exe, just not overwriting it.
    public static void Install(Version version)
    {
        string exe = Application.ExecutablePath, fresh = exe + ".new", old = exe + ".old";
        try
        {
            using (var web = new System.Net.WebClient())
            {
                web.Headers["User-Agent"] = "CooldownCaller";
                web.DownloadFile(Repo + "/releases/download/v" + version + "/CooldownCaller.exe", fresh);
            }
            var got = System.Reflection.AssemblyName.GetAssemblyName(fresh); // throws if the download is broken
            if (got.Name != "CooldownCaller" || Short(got.Version) != version) throw new InvalidOperationException("the downloaded file is not the expected version");
            if (File.Exists(old)) File.Delete(old);
            File.Move(exe, old);
            try { File.Move(fresh, exe); }
            catch { File.Move(old, exe); throw; }
            Restart = exe;
        }
        finally { if (File.Exists(fresh)) File.Delete(fresh); }
    }

    // Removes the previous version, waiting for it to finish closing.
    public static void CleanUp()
    {
        string old = Application.ExecutablePath + ".old";
        for (int i = 0; i < 20 && File.Exists(old); i++)
            try { File.Delete(old); } catch (IOException) { Thread.Sleep(500); } catch (UnauthorizedAccessException) { Thread.Sleep(500); }
    }
}

class Move { public string Name; public DateTime End; public double Total; public int Seen, Order, Doubts, Retries; public DateTime Doubt; public bool Warned; public Dictionary<string, int> Spellings = new Dictionary<string, int>(); }

class Overlay : Form
{
    public string Stamp; public int Corner = 9; public Color Back = Color.FromArgb(18, 18, 22);
    public bool Locked = true;
    Point grab;
    public double Fade = 1;
    public Overlay()
    {
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true;
        StartPosition = FormStartPosition.Manual;
        MouseDown += (s, e) => grab = e.Location;
        MouseMove += (s, e) => { if (!Locked && e.Button == MouseButtons.Left) Location = new Point(Left + e.X - grab.X, Top + e.Y - grab.Y); };
    }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            p.ExStyle |= 0x08000000 | 0x80 | 0x80000; // no activate, tool window, layered
            if (Locked) p.ExStyle |= 0x20;            // click through
            return p;
        }
    }
    public void SetLocked(bool locked) { Locked = locked; UpdateStyles(); }

    // Draws the window with per-pixel transparency, so the background can fade while the text stays solid.
    public void Render(int backPercent, Action<Graphics> draw)
    {
        using (var bmp = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb))
        {
            using (var g = Graphics.FromImage(bmp))
            {
                int alpha = backPercent * 255 / 100;
                if (!Locked) alpha = Math.Max(alpha, 120); // keep it grabbable while dragging
                g.Clear(Color.Transparent);
                Ui.Round(g, new Rectangle(0, 0, Width - 1, Height - 1), Math.Min(Corner, Height / 2 - 1), Color.FromArgb(alpha, Back));
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                draw(g);
            }
            IntPtr screen = Native.GetDC(IntPtr.Zero), mem = Native.CreateCompatibleDC(screen);
            IntPtr image = bmp.GetHbitmap(Color.FromArgb(0)), old = Native.SelectObject(mem, image);
            Point at = Location, zero = Point.Empty;
            Size size = bmp.Size;
            var blend = new Native.Blend { op = 0, flags = 0, alpha = (byte)(Fade * 255), format = 1 };
            Native.UpdateLayeredWindow(Handle, screen, ref at, ref size, mem, ref zero, 0, ref blend, 2);
            Native.SelectObject(mem, old); Native.DeleteObject(image); Native.DeleteDC(mem); Native.ReleaseDC(IntPtr.Zero, screen);
        }
    }
}

static class Ui
{
    public static Color Rgb(int v) { return Color.FromArgb(255, (v >> 16) & 255, (v >> 8) & 255, v & 255); }
    public static void Outline(Graphics g, Rectangle r, int radius, Color color, float width)
    {
        int d = Math.Max(1, radius) * 2;
        using (var path = new System.Drawing.Drawing2D.GraphicsPath())
        using (var pen = new Pen(color, width))
        {
            path.AddArc(r.X, r.Y, d, d, 180, 90); path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure(); g.DrawPath(pen, path);
        }
    }
    // The window's whole palette. Amber is only used for the main action and for values that are switched on.
    public static readonly Color Ground = Rgb(0x2B363D), Deep = Rgb(0x202930), Raised = Rgb(0x40505A), Ink = Rgb(0xEDF1F2), Quiet = Rgb(0xABB8BE), Amber = Rgb(0xF0B03C);
    public static Font Head(float size) { return new Font("Bahnschrift", size); }
    public static void Fill(Graphics g, Color color, int x, int y, int w, int h) { using (var b = new SolidBrush(color)) g.FillRectangle(b, x, y, w, h); }
    public static void Focus(Graphics g, Control c) { using (var p = new Pen(Ink, 2)) g.DrawRectangle(p, 1, 1, c.Width - 2, c.Height - 2); }
    public static void Round(Graphics g, Rectangle r, int radius, Color color)
    {
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        int d = Math.Max(1, radius) * 2;
        using (var path = new System.Drawing.Drawing2D.GraphicsPath())
        using (var brush = new SolidBrush(color))
        {
            path.AddArc(r.X, r.Y, d, d, 180, 90); path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            g.FillPath(brush, path);
        }
    }
}
class Canvas : Panel { public Canvas() { DoubleBuffered = true; } }
class FlatButton : Button
{
    bool hover;
    protected override void OnMouseEnter(EventArgs e) { hover = true; base.OnMouseEnter(e); Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; base.OnMouseLeave(e); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(hover && Enabled ? ControlPaint.Light(BackColor, 0.2f) : BackColor);
        TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, Enabled ? ForeColor : Ui.Quiet, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        if (Focused && ShowFocusCues) Ui.Focus(e.Graphics, this);
    }
}
// The open tab has the colour of the page under it.
class Tab : Button
{
    public bool Selected; bool hover;
    public Tab() { Font = Ui.Head(11.5f); Height = 46; }
    public void Fit() { Width = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPrefix).Width + 26; }
    protected override void OnMouseEnter(EventArgs e) { hover = true; base.OnMouseEnter(e); Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; base.OnMouseLeave(e); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Selected ? Ui.Ground : Ui.Deep);
        TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, Selected || hover ? Ui.Ink : Ui.Quiet, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        if (Focused && ShowFocusCues) Ui.Focus(e.Graphics, this);
    }
}
// A colour to pick, with its code.
class Swatch : Button
{
    public Func<int> Value;
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Ui.Deep);
        Ui.Fill(e.Graphics, Ui.Rgb(Value()), 0, 0, Height, Height);
        TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(Height + 8, 0, Width, Height), Ui.Ink, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        TextRenderer.DrawText(e.Graphics, Value().ToString("X6"), Font, new Rectangle(0, 0, Width - 8, Height), Ui.Quiet, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        if (Focused && ShowFocusCues) Ui.Focus(e.Graphics, this);
    }
}
class Tick : CheckBox
{
    public Tick() { AutoSize = false; }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        Ui.Fill(e.Graphics, Checked ? Ui.Amber : Ui.Deep, 2, 5, 20, 20);
        if (Checked) Ui.Fill(e.Graphics, Ui.Deep, 8, 11, 8, 8);
        TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(32, 0, Width - 32, Height), Ui.Ink, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        if (Focused && ShowFocusCues) Ui.Focus(e.Graphics, this);
    }
}
class Slider : Control
{
    const int Thumb = 10;
    public int Min, Max, Value; public Action<int> Changed;
    public Slider() { DoubleBuffered = true; SetStyle(ControlStyles.Selectable, true); TabStop = true; }
    void Set(int v) { v = Math.Max(Min, Math.Min(Max, v)); if (v == Value) return; Value = v; Changed(v); Invalidate(); }
    void Drag(MouseEventArgs e) { if (e.Button == MouseButtons.Left) Set(Min + (int)Math.Round((e.X - Thumb / 2) * (double)(Max - Min) / (Width - Thumb))); }
    protected override void OnMouseDown(MouseEventArgs e) { Focus(); Drag(e); }
    protected override void OnMouseMove(MouseEventArgs e) { Drag(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); }
    protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Left) Set(Value - 1); if (e.KeyCode == Keys.Right) Set(Value + 1); }
    protected override void OnPaint(PaintEventArgs e)
    {
        int x = (Width - Thumb) * (Value - Min) / (Max - Min), y = Height / 2;
        Ui.Fill(e.Graphics, Ui.Deep, 0, y - 3, Width, 6);
        Ui.Fill(e.Graphics, Ui.Amber, 0, y - 3, x, 6);
        Ui.Fill(e.Graphics, Focused ? Ui.Amber : Ui.Ink, x, y - 9, Thumb, 18);
    }
}

class MainForm : Form
{
    static readonly Color Red = Color.FromArgb(255, 70, 100);
    Settings cfg = Profiles.Open();
    readonly List<Action> refresh = new List<Action>(); // brings every control in line with cfg
    readonly Dictionary<string, Move> moves = new Dictionary<string, Move>();
    readonly SpeechSynthesizer voice = new SpeechSynthesizer();
    readonly List<DateTime> clicks = new List<DateTime>();
    readonly Overlay timers, keys;
    Label status, seen; Canvas board, keyPreview, timerPreview;
    Button watchButton;
    CheckBox clickerBox;
    int order;
    volatile bool watching, clickerOn, down, rightDown, toggled, toggledRight, inGame, closing, finding;
    DateTime downAt, rightAt;
    int ownId = Process.GetCurrentProcess().Id, frontPid = -1; string frontName = "";
    Native.Hook hook; IntPtr hookId;
    public void Unhook() { closing = true; Native.UnhookWindowsHookEx(hookId); }

    public MainForm()
    {
        Text = "Cooldown Caller"; BackColor = Ui.Ground; ForeColor = Ui.Ink; Font = new Font("Segoe UI", 10);
        ClientSize = new Size(900, 580); FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false;

        timers = new Overlay { Fade = cfg.Opacity / 100.0, Location = cfg.TimerPos };
        keys = new Overlay { Fade = cfg.Opacity / 100.0, Location = cfg.KeyPos };

        LoadNames();
        using (var b = new Bitmap(32, 32))
        {
            using (var g = Graphics.FromImage(b)) { g.Clear(Ui.Amber); using (var f = Ui.Head(17)) TextRenderer.DrawText(g, "C", f, new Rectangle(0, 0, 33, 34), Ui.Deep, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter); }
            Icon = Icon.FromHandle(b.GetHicon());
        }
        top = new Panel { Bounds = new Rectangle(0, 0, 900, 46), BackColor = Ui.Deep }; Controls.Add(top);
        var bottom = new Panel { Bounds = new Rectangle(0, 522, 900, 58), BackColor = Ui.Deep }; Controls.Add(bottom);
        status = new Label { Bounds = new Rectangle(32, 8, 590, 42), TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false }; bottom.Controls.Add(status);
        watchButton = Btn("Start watching (F7)", ToggleWatch, 210, true); Put(bottom, watchButton, 658, 11);

        // The cooldowns themselves fill the first page.
        var p = Page("Cooldowns");
        board = new Canvas { Bounds = new Rectangle(0, 0, 500, 386), BackColor = Ui.Deep }; p.Controls.Add(board);
        board.Paint += (s, e) => PaintBoard(e.Graphics);
        seen = Note(p, "", 0, 394, 500, 38);
        Head(p, "Cooldown area", 532, 0);
        areaText = Note(p, "", 532, 26, 304, 20);
        preview = new PictureBox { Bounds = new Rectangle(532, 54, 304, 130), BackColor = Ui.Deep, SizeMode = PictureBoxSizeMode.Zoom }; p.Controls.Add(preview);
        preview.Paint += (s, e) => { if (preview.Image == null) TextRenderer.DrawText(e.Graphics, "Test reading shows the area here", Font, preview.ClientRectangle, Ui.Quiet, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter); };
        testText = Note(p, "", 532, 190, 304, 58);
        Put(p, Btn("Find automatically", FindAuto, 304, false), 532, 258);
        Put(p, Btn("Draw it myself", DrawArea, 148, false), 532, 302); Put(p, Btn("Test reading", TestReading, 148, false), 688, 302);
        Note(p, "Have a few moves on cooldown first, so the list is on screen. After you click, you get a few seconds to switch to Roblox.", 532, 350, 304, 70);

        p = Page("Moves");
        Head(p, "Your moves", 0, 0);
        Note(p, "One per line, spelled like in the game. If the app misreads a name, it picks the closest one from this list.", 0, 26, 400, 40);
        var paper = new Panel { Bounds = new Rectangle(0, 76, 400, 304), BackColor = Ui.Deep }; p.Controls.Add(paper);
        movesBox = new TextBox { Multiline = true, BorderStyle = BorderStyle.None, BackColor = Ui.Deep, ForeColor = Ui.Ink, Font = new Font("Segoe UI", 12), Bounds = new Rectangle(14, 12, 372, 280), Text = string.Join("\r\n", knownNames), AccessibleName = "Your moves" }; paper.Controls.Add(movesBox);
        Put(p, Btn("Save moves", () => Try(() =>
        {
            SaveMoves(); LoadNames();
            lock (moves) moves.Clear();
            status.Text = "Moves saved for " + Profiles.Active + ".";
        }), 148, false), 0, 394);
        Head(p, "Voice", 456, 0);
        Check(p, "Say when a move is ready", 456, 30, () => cfg.Voice, v => cfg.Voice = v);
        Slide(p, "Say it early too", 456, 76, 380, 0, 10, v => v == 0 ? "off" : v + " s before", () => cfg.Warn, v => cfg.Warn = v);

        p = Page("Timers");
        Check(p, "Show timers over the game", 0, 0, () => cfg.Timers, v => cfg.Timers = v);
        Slide(p, "Size", 0, 50, 380, 60, 250, v => v + "%", () => cfg.Scale, v => cfg.Scale = v);
        Slide(p, "Corner rounding", 0, 112, 380, 0, 24, v => v + " px", () => cfg.TimerRound, v => cfg.TimerRound = v);
        Slide(p, "Background", 0, 174, 380, 0, 100, v => v + "%", () => cfg.BackOpacity, v => cfg.BackOpacity = v);
        Slide(p, "Opacity, for the key display too", 0, 236, 380, 20, 100, v => v + "%", () => cfg.Opacity, v => { cfg.Opacity = v; timers.Fade = keys.Fade = v / 100.0; });
        Put(p, Btn("Move overlays (F8)", ToggleLock, 180, false), 0, 312);
        timerPreview = new Canvas { Bounds = new Rectangle(428, 0, 408, 348), BackColor = Scene }; p.Controls.Add(timerPreview);
        timerPreview.Paint += (s, e) =>
        {
            float k = cfg.Scale / 100f, fit = Math.Min(1, 376f / (240 * k));
            e.Graphics.TranslateTransform((408 - 240 * k * fit) / 2, (348 - 78 * k * fit) / 2); e.Graphics.ScaleTransform(fit, fit);
            Ui.Round(e.Graphics, new Rectangle(0, 0, (int)(240 * k) - 1, (int)(78 * k) - 1), (int)(Math.Min(cfg.TimerRound, 38) * k), Color.FromArgb(cfg.BackOpacity * 255 / 100, cfg.StyleTimers ? Ui.Rgb(cfg.KeyColor) : Color.FromArgb(18, 18, 22)));
            e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            PaintTimers(e.Graphics, Sample());
        };
        Note(p, "Example. Colors are set under Key display.", 428, 356, 408, 20);

        p = Page("Key display");
        keyPreview = new Canvas { Bounds = new Rectangle(0, 0, 380, 220), BackColor = Scene }; p.Controls.Add(keyPreview);
        keyPreview.Paint += (s, e) =>
        {
            var size = KeysSize(); float fit = Math.Min(1, Math.Min(350f / size.Width, 196f / size.Height));
            e.Graphics.TranslateTransform((380 - size.Width * fit) / 2, (220 - size.Height * fit) / 2);
            e.Graphics.ScaleTransform(fit, fit);
            e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            PaintKeys(e.Graphics);
        };
        Note(p, "Click anywhere to see the pressed colors.", 0, 228, 380, 20);
        Check(p, "Show clicks over the game", 0, 260, () => cfg.Keys, v => cfg.Keys = v);
        Check(p, "Use these colors for the timers", 0, 298, () => cfg.StyleTimers, v => { cfg.StyleTimers = v; Redraw(); });
        Put(p, Btn("Move overlays (F8)", ToggleLock, 180, false), 0, 350);
        string[] looks = { "Crimson", "Mono", "Ice", "Lime", "Violet", "Gold" };
        int[][] tones = { // key, pressed, text, pressed text, border
            new[] { 0x0C0C10, 0xFF2D55, 0xFF2D55, 0xFFFFFF, 0x5A1426 }, new[] { 0x101012, 0xF2F2F2, 0xF2F2F2, 0x101012, 0x4A4A50 },
            new[] { 0x08141C, 0x38B6FF, 0x38B6FF, 0x04121C, 0x164A68 }, new[] { 0x0C140A, 0x7CE04A, 0x7CE04A, 0x0A1406, 0x2E5A1C },
            new[] { 0x100C18, 0xA594F9, 0xC4A1FF, 0x120C20, 0x4A3A80 }, new[] { 0x141006, 0xFFC83D, 0xFFC83D, 0x1A1304, 0x66500F } };
        var keyPage = p;
        for (int i = 0; i < looks.Length; i++)
        {
            var t = tones[i];
            var b = Btn(looks[i], () => { cfg.KeyColor = t[0]; cfg.PressedColor = t[1]; cfg.TextColor = t[2]; cfg.PressedText = t[3]; cfg.BorderColor = t[4]; keyPage.Invalidate(true); }, 132, false);
            b.BackColor = Ui.Rgb(t[0]); b.ForeColor = Ui.Rgb(t[2]); // each button wears its own look
            Put(p, b, 428 + i % 3 * 138, i / 3 * 42);
        }
        Pick(p, "Key", 0, () => cfg.KeyColor, v => cfg.KeyColor = v); Pick(p, "Pressed key", 1, () => cfg.PressedColor, v => cfg.PressedColor = v);
        Pick(p, "Text", 2, () => cfg.TextColor, v => cfg.TextColor = v); Pick(p, "Pressed text", 3, () => cfg.PressedText, v => cfg.PressedText = v);
        Pick(p, "Border", 4, () => cfg.BorderColor, v => cfg.BorderColor = v);
        Slide(p, "Key size", 428, 232, 408, 30, 140, v => v + " px", () => cfg.KeySize, v => cfg.KeySize = v);
        Slide(p, "Corner rounding", 428, 294, 408, 0, 40, v => v + " px", () => cfg.KeyRound, v => cfg.KeyRound = v);
        Slide(p, "Gap between keys", 428, 356, 408, 0, 30, v => v + " px", () => cfg.KeySpacing, v => cfg.KeySpacing = v);

        p = Page("Auto clicker");
        clickerBox = Check(p, "Auto clicker on (F6)", 0, 0, () => clickerOn, v => { clickerOn = v; toggled = toggledRight = false; });
        Slide(p, "Clicks per second", 0, 50, 380, 1, 30, v => v.ToString(), () => cfg.Cps, v => cfg.Cps = v);
        Put(p, Txt("Reach full speed", 10, true), -3, 118);
        Choice(p, 0, 144, 380, new[] { "At once", "In half a second", "Slowly" }, () => cfg.Wind, v => cfg.Wind = v);
        Put(p, Txt("Click while", 10, true), -3, 196);
        Choice(p, 0, 222, 380, new[] { "I hold the button", "Switched on by a click" }, () => cfg.Toggle ? 1 : 0, v => { cfg.Toggle = v == 1; toggled = toggledRight = false; });
        Check(p, "Work on the right button too", 0, 278, () => cfg.RightToo, v => { cfg.RightToo = v; toggledRight = false; });
        Check(p, "Only click inside Roblox", 0, 316, () => cfg.RobloxOnly, v => cfg.RobloxOnly = v);
        liveCps = Head(p, "", 456, 0);
        Note(p, "Quick taps stay normal clicks. It only starts once you hold the button a moment.", 456, 34, 380, 44);
        Note(p, "Some games ban auto clickers. Check the rules of yours before you switch this on.", 456, 84, 380, 44);

        Page("Profiles");
        p = pages[ProfilePage];
        Put(p, Btn("New profile", () => { var n = AskName("New profile", ""); if (n != null) Try(() => NewProfile(n)); }, 148, false), 0, 0);
        Note(p, "Each profile has its own moves, area, looks and settings. A new one starts as a copy of the one in use. Shift+F7 switches to the next.", 172, -1, 560, 42);
        profileList = new Panel { Bounds = new Rectangle(0, 60, 836, 372), AutoScroll = true }; p.Controls.Add(profileList);

        p = Page("Help");
        Head(p, "Keys", 0, 0);
        string[] hints = { "Right Shift", "Open or hide this window", "F6", "Auto clicker on or off", "F7", "Start or stop watching", "F8", "Move the overlays, then lock them again", "Shift+F7", "Next profile" };
        for (int i = 0; i < hints.Length; i += 2) { Put(p, Txt(hints[i], 10, true), -3, 34 + i * 15); Put(p, Txt(hints[i + 1], 10, false), 96, 34 + i * 15); }
        Head(p, "Version " + Updater.Current, 456, 0);
        updateText = Note(p, "Updating keeps your profiles and settings.", 456, 30, 380, 44);
        updateButton = Btn("Check for updates", UpdateClick, 190, false); Put(p, updateButton, 456, 82);
        Head(p, "Privacy", 456, 152);
        Note(p, "The app looks at your screen, never at the game's memory. It collects nothing about you and only goes online to check GitHub for a new version.", 456, 184, 380, 70);

        LayoutTabs();
        ListProfiles();
        ShowPage(0);

        status.Text = cfg.Area.IsEmpty ? "Set your cooldown area first." : "Ready. Press F7 to start watching.";

        hook = OnMouse;
        // The mouse hook gets its own high-priority thread, so a busy window can never delay the mouse.
        var mouse = new Thread(() =>
        {
            Native.SetThreadPriority(Native.GetCurrentThread(), 15);
            hookId = Native.SetWindowsHookEx(14, hook, Native.GetModuleHandle(null), 0);
            Application.Run();
        });
        mouse.IsBackground = true; mouse.Start();
        new Thread(ClickLoop) { IsBackground = true }.Start();
        new Thread(WatchLoop) { IsBackground = true }.Start();
        var tick = new System.Windows.Forms.Timer { Interval = 50 };
        tick.Tick += (s, e) => Tick();
        tick.Start();
        Shown += (s, e) => { new Thread(Updater.CleanUp) { IsBackground = true }.Start(); CheckUpdate(false); };
        var save = new System.Windows.Forms.Timer { Interval = 1000 };
        save.Tick += (s, e) => SaveSettings(); // only touches the disk when something changed
        save.Start();
        Shown += (s, e) => new Thread(() => { while (!closing) if (Program.ShowMe.WaitOne(1000) && !closing) try { BeginInvoke((Action)ShowWindow_); } catch (InvalidOperationException) { } }) { IsBackground = true }.Start();
        FormClosing += (s, e) => { Unhook(); SaveSettings(); };
    }

    readonly List<Panel> pages = new List<Panel>();
    const int ProfilePage = 5, HelpPage = 6;
    static readonly Color Scene = Ui.Rgb(0x6F8F9E); // stands in for the game behind the overlay examples
    readonly List<Tab> tabs = new List<Tab>();
    Panel top; PictureBox preview; Label testText, areaText, liveCps;
    string boardStamp;
    volatile bool testing;

    static Label Txt(string text, float size, bool bright) { return new Label { Text = text, AutoSize = true, ForeColor = bright ? Ui.Ink : Ui.Quiet, Font = new Font("Segoe UI", size), UseMnemonic = false }; }
    static void Put(Control parent, Control c, int x, int y) { c.Location = new Point(x, y); parent.Controls.Add(c); }
    static Label Head(Control parent, string text, int x, int y) { var l = Txt(text, 10, true); l.Font = Ui.Head(15); Put(parent, l, x - 4, y); return l; }
    static Label Note(Control parent, string text, int x, int y, int w, int h)
    {
        var l = new Label { Text = text, ForeColor = Ui.Quiet, Font = new Font("Segoe UI", 9.5f), Bounds = new Rectangle(x - 3, y, w + 6, h), UseMnemonic = false, AutoEllipsis = true };
        parent.Controls.Add(l);
        return l;
    }
    Panel Page(string title)
    {
        int n = pages.Count;
        var page = new Panel { Bounds = new Rectangle(32, 72, 836, 440) };
        Controls.Add(page); pages.Add(page);
        var tab = new Tab { Text = title };
        tab.Click += (s, e) => ShowPage(n);
        top.Controls.Add(tab); tabs.Add(tab);
        return page;
    }
    void LayoutTabs()
    {
        int x = 19;
        foreach (var t in tabs) { t.Fit(); t.Location = new Point(x, 0); x += t.Width; t.Invalidate(); }
    }
    public void ShowPage(int n)
    {
        for (int i = 0; i < pages.Count; i++) { pages[i].Visible = i == n; tabs[i].Selected = i == n; tabs[i].Invalidate(); }
    }
    static FlatButton Btn(string text, Action act, int width, bool main)
    {
        var b = new FlatButton { Text = text, Size = new Size(width, 36), BackColor = main ? Ui.Amber : Ui.Raised, ForeColor = main ? Ui.Deep : Ui.Ink };
        b.Click += (s, e) => act();
        return b;
    }
    void Redraw() { if (keyPreview != null) keyPreview.Invalidate(); if (timerPreview != null) timerPreview.Invalidate(); }
    // Every cooldown is a bar that empties as the move comes back.
    void PaintBoard(Graphics g)
    {
        var list = Running();
        using (var f = Ui.Head(17))
        {
            for (int i = 0; i < list.Count && i < 6; i++)
            {
                var m = list[i]; double left = Math.Max(0, (m.End - DateTime.UtcNow).TotalSeconds);
                int y = 12 + i * 61;
                Ui.Fill(g, Ui.Ground, 12, y, 476, 55);
                Ui.Fill(g, Ui.Raised, 12, y, (int)(476 * Math.Min(1, left / m.Total)), 55);
                var color = left <= cfg.Warn ? Ui.Amber : Ui.Ink;
                TextRenderer.DrawText(g, m.Name, f, new Rectangle(24, y, 350, 55), color, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, left.ToString("0.0"), f, new Rectangle(376, y, 100, 55), color, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            }
            if (list.Count == 0) TextRenderer.DrawText(g, cfg.Area.IsEmpty ? "Set your cooldown area to begin" : watching ? "No moves on cooldown" : "Press F7, then use a move", f, board.ClientRectangle, Ui.Quiet, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
    // Confirmed cooldowns, in the order they first showed up.
    List<Move> Running()
    {
        List<Move> list;
        lock (moves) list = new List<Move>(moves.Values);
        list.RemoveAll(m => m.Seen < 2);
        list.Sort((a, b) => a.Order.CompareTo(b.Order));
        return list;
    }
    static List<Move> Sample()
    {
        var now = DateTime.UtcNow;
        return new List<Move> { new Move { Name = "Water Dragon", Total = 9, End = now.AddSeconds(6.4) }, new Move { Name = "Fireball", Total = 5, End = now.AddSeconds(1.5) } };
    }
    public void ShowSample() { lock (moves) foreach (var m in Sample()) { m.Seen = 2; m.Order = moves.Count; moves[Key(m.Name)] = m; } }
    // Keeps a slider in step with its setting. shown is told the value whenever it is set from the outside.
    Slider Follow(Func<int> get, Action<int> shown, Slider slider)
    {
        Action set = () => { slider.Value = Math.Max(slider.Min, Math.Min(slider.Max, get())); if (shown != null) shown(slider.Value); slider.Invalidate(); };
        refresh.Add(set); set();
        return slider;
    }
    CheckBox Check(Control parent, string text, int x, int y, Func<bool> get, Action<bool> set)
    {
        var c = new Tick { Text = text, Checked = get(), Bounds = new Rectangle(x - 2, y, 380, 30) };
        c.CheckedChanged += (s, e) => set(c.Checked);
        refresh.Add(() => c.Checked = get());
        parent.Controls.Add(c);
        return c;
    }
    void Slide(Control parent, string text, int x, int y, int w, int min, int max, Func<int, string> show, Func<int> get, Action<int> set)
    {
        Put(parent, Txt(text, 10, true), x - 3, y);
        var value = new Label { TextAlign = ContentAlignment.TopRight, Bounds = new Rectangle(x + w - 137, y, 140, 22) }; parent.Controls.Add(value); value.BringToFront();
        parent.Controls.Add(Follow(get, v => value.Text = show(v), new Slider { Min = min, Max = max, Bounds = new Rectangle(x, y + 24, w, 24), AccessibleName = text, Changed = v => { set(v); value.Text = show(v); Redraw(); } }));
    }
    void Pick(Control parent, string name, int slot, Func<int> get, Action<int> set)
    {
        var b = new Swatch { Text = name, Value = get, Size = new Size(201, 34) };
        b.Click += (s, e) =>
        {
            using (var d = new ColorDialog { FullOpen = true, Color = Ui.Rgb(get()) })
                if (d.ShowDialog(this) == DialogResult.OK) { set(d.Color.ToArgb() & 0xFFFFFF); b.Invalidate(); Redraw(); }
        };
        Put(parent, b, 428 + slot % 2 * 207, 98 + slot / 2 * 40);
    }
    void Choice(Control parent, int x, int y, int w, string[] names, Func<int> get, Action<int> set)
    {
        var all = new List<FlatButton>(); int each = (w + 2) / names.Length;
        Action<int> pick = n => { for (int i = 0; i < all.Count; i++) { all[i].BackColor = i == n ? Ui.Amber : Ui.Raised; all[i].ForeColor = i == n ? Ui.Deep : Ui.Ink; } };
        for (int i = 0; i < names.Length; i++)
        {
            int n = i;
            var b = Btn(names[i], () => { pick(n); set(n); }, each - 2, false); b.Font = new Font("Segoe UI", 9.5f);
            all.Add(b); Put(parent, b, x + i * each, y);
        }
        refresh.Add(() => pick(get())); pick(get());
    }
    Button updateButton; Label updateText; Version newVersion;
    void UpdateClick()
    {
        if (newVersion == null) { CheckUpdate(true); return; }
        updateButton.Enabled = false; updateText.Text = "Downloading version " + newVersion + "...";
        var version = newVersion;
        Background(() => Updater.Install(version), () => Close(), "Update failed");
    }
    void CheckUpdate(bool asked)
    {
        if (asked) { updateButton.Enabled = false; updateText.Text = "Checking..."; }
        Version latest = null;
        Background(() => latest = Updater.Latest(), () =>
        {
            updateButton.Enabled = true;
            if (latest <= Updater.Current) { if (asked) updateText.Text = "You have the latest version."; return; }
            newVersion = latest;
            updateButton.Text = "Update to " + latest; updateButton.BackColor = Ui.Amber; updateButton.ForeColor = Ui.Deep;
            updateText.Text = "Version " + latest + " is ready. The app restarts itself when it's done.";
            status.Text = "Update available: version " + latest + ". Open the last tab to install it.";
            tabs[HelpPage].Text = "Update ready"; LayoutTabs();
        }, asked ? "Could not check for updates" : null);
    }
    // Runs work off the window thread, then done on it. Failures are shown unless failText is null.
    void Background(Action work, Action done, string failText)
    {
        var t = new Thread(() =>
        {
            Action after = done;
            try { work(); }
            catch (Exception ex)
            {
                var msg = ex.GetBaseException().Message;
                after = () => { updateButton.Enabled = true; if (failText != null) updateText.Text = failText + ": " + msg; };
            }
            if (!closing) try { BeginInvoke(after); } catch (InvalidOperationException) { } // window closed meanwhile
        });
        t.IsBackground = true; t.Start();
    }
    Panel profileList; List<string> profileNames = new List<string>();
    void ListProfiles()
    {
        profileNames = Profiles.All();
        var shown = Profiles.Active;
        tabs[ProfilePage].Text = "Profile: " + (shown.Length > 14 ? shown.Substring(0, 13) + "\u2026" : shown); LayoutTabs();
        profileList.SuspendLayout();
        while (profileList.Controls.Count > 0) profileList.Controls[0].Dispose();
        for (int i = 0; i < profileNames.Count; i++)
        {
            var name = profileNames[i]; bool active = name == Profiles.Active;
            var row = new Panel { Bounds = new Rectangle(0, i * 56, 812, 52), BackColor = active ? Ui.Raised : Ui.Deep }; profileList.Controls.Add(row);
            Head(row, name, 18, 13);
            if (active) Put(row, Txt("In use", 10, true), 556, 16);
            else Put(row, Small("Use", () => UseProfile(name)), 546, 10);
            var rename = Small("Rename", () => { var n = AskName("Rename " + name, name); if (n != null && n != name) Try(() => Profiles.Rename(name, n)); });
            if (active) rename.BackColor = Ui.Ground;
            Put(row, rename, 634, 10);
            if (!active) Put(row, Small("Delete", () =>
            {
                if (MessageBox.Show(this, "Delete the profile \"" + name + "\" with its moves and settings? This can't be undone.", "Delete profile", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes) Try(() => Profiles.Delete(name));
            }), 722, 10);
        }
        profileList.ResumeLayout();
    }
    static FlatButton Small(string text, Action act) { var b = Btn(text, act, 82, false); b.Height = 32; return b; }

    // Runs a profile change, shows what went wrong if it fails, and redraws the list once the click is over.
    void Try(Action act)
    {
        try { act(); }
        catch (InvalidOperationException ex) { status.Text = ex.Message; }
        catch (IOException ex) { status.Text = "That didn't work: " + ex.Message; }
        catch (UnauthorizedAccessException ex) { status.Text = "That didn't work: " + ex.Message; }
        if (IsHandleCreated) BeginInvoke((Action)ListProfiles);
    }
    void NewProfile(string name)
    {
        SaveMoves(); SaveSettings();
        Profiles.Create(name); // starts as a copy of the current one
        UseProfile(name);
    }
    void NextProfile()
    {
        if (profileNames.Count < 2) { status.Text = "Make a second profile first."; return; }
        UseProfile(profileNames[(profileNames.IndexOf(Profiles.Active) + 1) % profileNames.Count]);
    }
    void UseProfile(string name)
    {
        if (name == Profiles.Active) return;
        if (finding || testing) { status.Text = "Wait for the reading to finish first."; return; }
        Try(() =>
        {
            SaveMoves(); SaveSettings();
            Profiles.Use(name);
            clickerBox.Checked = false; // never carry a running auto clicker into another setup
            cfg = Profiles.Load();
            timers.Location = cfg.TimerPos; keys.Location = cfg.KeyPos; timers.Fade = keys.Fade = cfg.Opacity / 100.0;
            lock (moves) moves.Clear();
            LoadNames(); movesBox.Text = string.Join("\r\n", knownNames);
            if (preview.Image != null) { preview.Image.Dispose(); preview.Image = null; testText.Text = ""; }
            foreach (var r in refresh) r();
            if (watching && cfg.Area.IsEmpty) ToggleWatch();
            status.Text = "Now using " + name + (cfg.Area.IsEmpty ? ". Set its cooldown area next." : ".");
            Say(name);
            Invalidate(true);
        });
    }
    string AskName(string title, string start)
    {
        using (var f = new Form { Text = title, ClientSize = new Size(340, 112), BackColor = Ui.Ground, ForeColor = Ui.Ink, Font = Font, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false, StartPosition = FormStartPosition.CenterParent })
        {
            var t = new TextBox { Text = start, MaxLength = 24, Bounds = new Rectangle(16, 18, 308, 28), BackColor = Ui.Deep, ForeColor = Ui.Ink, BorderStyle = BorderStyle.FixedSingle, AccessibleName = "Profile name" };
            var ok = Btn("Save", () => { }, 100, true); ok.DialogResult = DialogResult.OK;
            var no = Btn("Cancel", () => { }, 100, false); no.DialogResult = DialogResult.Cancel;
            f.Controls.Add(t); Put(f, ok, 224, 60); Put(f, no, 116, 60);
            f.AcceptButton = ok; f.CancelButton = no;
            return f.ShowDialog(this) == DialogResult.OK ? t.Text.Trim() : null;
        }
    }

    // Walks through creating, switching, renaming and deleting on a throwaway folder. Returns what failed, or null.
    public static string TestProfiles()
    {
        UseTestFolder();
        var f = new MainForm(); var handle = f.Handle;
        try
        {
            if (f.cfg.Cps != 17 || f.knownNames.Length != 2) return "old settings were not taken over";
            f.NewProfile("Fire");
            if (Profiles.Active != "Fire" || f.cfg.Cps != 17) return "new profile is not a copy";
            f.cfg.Cps = 25; f.cfg.Voice = false; f.cfg.Toggle = true; f.timers.Location = new Point(300, 310); f.movesBox.Text = "Fireball"; f.clickerBox.Checked = true;
            f.UseProfile("Main");
            if (f.clickerOn) return "auto clicker stayed on";
            if (f.cfg.Cps != 17 || f.SliderValue("Clicks per second") != 17 || f.cfg.Toggle || f.timers.Location != new Point(70, 80) || f.knownNames.Length != 2) return "Main was changed by Fire";
            f.UseProfile("Fire");
            if (f.cfg.Cps != 25 || f.SliderValue("Clicks per second") != 25 || !f.cfg.Toggle || f.timers.Location != new Point(300, 310) || f.movesBox.Text != "Fireball") return "Fire was not restored";
            Profiles.Rename("Fire", "Ice");
            f.cfg = Profiles.Load();
            if (Profiles.Active != "Ice" || f.cfg.Cps != 25) return "rename lost the settings";
            foreach (var bad in new[] { "", "a/b", "..", "con", "main" })
                try { Profiles.Create(bad); return "accepted the name '" + bad + "'"; } catch (InvalidOperationException) { }
            try { Profiles.Delete("Ice"); return "deleted the active profile"; } catch (InvalidOperationException) { }
            Profiles.Delete("Main");
            if (string.Join(",", Profiles.All().ToArray()) != "Ice") return "delete left something behind";
            Profiles.Active = "Main"; Profiles.Open();
            return Profiles.Active == "Ice" ? null : "active profile was not remembered";
        }
        finally { f.Unhook(); }
    }
    int SliderValue(string name)
    {
        foreach (var page in pages) foreach (Control c in page.Controls) if (c is Slider && c.AccessibleName == name) return ((Slider)c).Value;
        return -1;
    }
    public static void UseTestFolder()
    {
        var home = Path.Combine(Path.GetTempPath(), "cooldowncaller-test-" + Process.GetCurrentProcess().Id + "-" + DateTime.UtcNow.Ticks);
        Directory.CreateDirectory(home);
        File.WriteAllText(Path.Combine(home, "settings.txt"), "Cps=17\r\nVoice=False\r\nTimerPos=70,80\r\nArea=1464,838,455,241");
        File.WriteAllText(Path.Combine(home, "moves.txt"), "Water Dragon\r\nWater Wave");
        Profiles.Root = Path.Combine(home, "profiles");
    }

    void SaveSettings() { cfg.TimerPos = timers.Location; cfg.KeyPos = keys.Location; cfg.Save(); }
    void FindAuto()
    {
        WindowState = FormWindowState.Minimized;
        var wait = new System.Windows.Forms.Timer { Interval = 5000 };
        wait.Tick += (s, e) => { wait.Dispose(); finding = true; };
        wait.Start();
    }
    void FindArea()
    {
        try
        {
            Thread.Sleep(250); // the overlays hide first, so the app cannot find its own timers
            var screen = Screen.PrimaryScreen.Bounds;
            using (var shot = new Bitmap(screen.Width, screen.Height))
            {
                using (var g = Graphics.FromImage(shot)) g.CopyFromScreen(screen.Location, Point.Empty, screen.Size);
                finding = false;
                var box = Reader.Find(shot);
                if (box.IsEmpty) { BeginInvoke((Action)(() => { ShowWindow_(); status.Text = "No cooldown list found. Try again with a move on cooldown, or use Draw it myself."; })); return; }
                var crop = shot.Clone(box, shot.PixelFormat);
                var text = string.Join("\n", Reader.Read(crop).ToArray());
                box.Offset(screen.Location);
                BeginInvoke((Action)(() => { cfg.Area = box; cfg.Save(); ShowTest(crop, text); status.Text = "Found it. Check that the box covers your whole list."; }));
            }
        }
        catch (Exception ex)
        {
            finding = false;
            if (closing) return;
            var msg = ex.GetBaseException().Message;
            BeginInvoke((Action)(() => { ShowWindow_(); status.Text = "Finding failed: " + msg; }));
        }
    }

    // Right Shift: bring the window up over the game, or put it away again.
    bool shiftWas;
    void CheckRightShift(IntPtr front, int pid)
    {
        short state = Native.GetAsyncKeyState(0xA1);
        bool held = state < 0, tapped = !shiftWas && (held || (state & 1) != 0);
        shiftWas = held;
        if (!tapped || finding || testing) return;
        if (front == Handle)
        {
            if (ActiveControl is TextBox) return; // typing a capital letter
            WindowState = FormWindowState.Minimized;
        }
        else if (IsRoblox(pid) || frontName == "explorer") ShowWindow_();
    }
    void ShowWindow_()
    {
        int pid, other = Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out pid), me = Native.GetCurrentThreadId();
        if (other != me) Native.AttachThreadInput(me, other, true); // Windows otherwise refuses to bring a background app forward
        WindowState = FormWindowState.Normal;
        TopMost = true; TopMost = false;
        Native.SetForegroundWindow(Handle); Activate();
        if (other != me) Native.AttachThreadInput(me, other, false);
    }

    void TestReading()
    {
        if (cfg.Area.IsEmpty) { status.Text = "Draw the cooldown area first."; return; }
        WindowState = FormWindowState.Minimized;
        var wait = new System.Windows.Forms.Timer { Interval = 3000 };
        wait.Tick += (s, e) => { wait.Dispose(); testing = true; };
        wait.Start();
    }
    void ShowTest(Bitmap shot, string text)
    {
        ShowWindow_();
        if (preview.Image != null) preview.Image.Dispose();
        preview.Image = shot; testText.Text = text == "" ? "Nothing was read in this box." : text;
        status.Text = "Test finished.";
    }
    public void RefreshLive()
    {
        areaText.Text = cfg.Area.IsEmpty ? "Not set yet" : cfg.Area.Width + " by " + cfg.Area.Height + " pixels";
        int n; lock (clicks) n = clicks.Count;
        liveCps.Text = n + (n == 1 ? " click" : " clicks") + " in the last second";
        if (previewDown != down || previewRight != rightDown) { previewDown = down; previewRight = rightDown; keyPreview.Invalidate(); }
        if (!board.Visible) return;
        var stamp = new System.Text.StringBuilder(watching + "|" + cfg.Area.IsEmpty + "|" + cfg.Warn);
        foreach (var m in Running()) stamp.Append(m.Name).Append((m.End - DateTime.UtcNow).TotalSeconds.ToString("0.0"));
        if (boardStamp != stamp.ToString()) { boardStamp = stamp.ToString(); board.Invalidate(); }
    }
    bool previewDown, previewRight;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int dark = 1; Native.DwmSetWindowAttribute(Handle, 20, ref dark, 4);
        for (int i = 0; i < 3; i++) Native.RegisterHotKey(Handle, i, 0x4000, (int)System.Windows.Forms.Keys.F6 + i);
        Native.RegisterHotKey(Handle, 3, 0x4004, (int)System.Windows.Forms.Keys.F7); // Shift+F7
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x312)
        {
            int id = (int)m.WParam;
            if (id == 0) clickerBox.Checked = !clickerBox.Checked;
            if (id == 1) ToggleWatch();
            if (id == 2) ToggleLock();
            if (id == 3) NextProfile();
        }
        base.WndProc(ref m);
    }

    void ToggleWatch()
    {
        if (!watching && cfg.Area.IsEmpty) { status.Text = "Draw the cooldown area first."; return; }
        watching = !watching;
        lock (moves) moves.Clear();
        LoadNames();
        watchButton.Text = watching ? "Stop watching (F7)" : "Start watching (F7)";
        status.Text = watching ? (timers.Bounds.IntersectsWith(cfg.Area) ? "Watching. The timer overlay covers the cooldown area: press F8 and drag it away." : "Watching.") : "Paused.";
    }
    void ToggleLock()
    {
        bool locked = !timers.Locked;
        timers.SetLocked(locked); keys.SetLocked(locked);
        status.Text = locked ? "Overlays locked, clicks pass through them." : "Drag the overlays, then press F8 again.";
    }

    void DrawArea()
    {
        var screen = SystemInformation.VirtualScreen;
        var f = new Form { FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual, Bounds = screen, Opacity = 0.35, BackColor = Color.Black, TopMost = true, Cursor = Cursors.Cross, KeyPreview = true, ShowInTaskbar = false };
        Point start = Point.Empty; Rectangle box = Rectangle.Empty;
        f.MouseDown += (s, e) => start = e.Location;
        f.MouseMove += (s, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            box = Rectangle.FromLTRB(Math.Min(start.X, e.X), Math.Min(start.Y, e.Y), Math.Max(start.X, e.X), Math.Max(start.Y, e.Y));
            f.Invalidate();
        };
        f.Paint += (s, e) => { e.Graphics.FillRectangle(Brushes.White, box); };
        f.MouseUp += (s, e) => f.Close();
        f.KeyDown += (s, e) => { if (e.KeyCode == System.Windows.Forms.Keys.Escape) { box = Rectangle.Empty; f.Close(); } };
        WindowState = FormWindowState.Minimized;
        f.ShowDialog();
        WindowState = FormWindowState.Normal;
        if (box.Width < 40 || box.Height < 20) return;
        box.Offset(screen.Location);
        cfg.Area = box; cfg.Save();
        status.Text = "Area saved (" + box.Width + " x " + box.Height + "). Press F7 to start watching.";
    }

    // Timers run on their own clock, so quick reads are only needed while a new or changed cooldown is being confirmed.
    bool Unsettled()
    {
        lock (moves) foreach (var m in moves.Values) if (m.Seen < 2 && m.Retries++ < 2 || m.Doubts > 0) return true;
        return false;
    }
    void WatchLoop()
    {
        while (!closing)
        {
            Thread.Sleep(watching && !testing && !finding && !Unsettled() ? 450 : 120);
            if (finding) { FindArea(); continue; }
            if (!watching && !testing) continue;
            try
            {
                var area = cfg.Area;
                List<string> rows;
                DateTime taken;
                using (var shot = new Bitmap(area.Width, area.Height))
                {
                    using (var g = Graphics.FromImage(shot)) g.CopyFromScreen(area.Location, Point.Empty, area.Size);
                    taken = DateTime.UtcNow; // reading takes a while, so count from the screenshot
                    rows = Reader.Read(shot);
                    if (testing)
                    {
                        testing = false;
                        var copy = new Bitmap(shot); var found = string.Join("\n", rows.ToArray());
                        BeginInvoke((Action)(() => ShowTest(copy, found)));
                    }
                }
                if (watching) lock (moves)
                    foreach (var row in rows)
                    {
                        string name; double sec;
                        if (!Reader.Parse(row, out name, out sec)) continue;
                        var known = Known(name);
                        if (known != null) name = known;
                        var key = Key(name);
                        var end = taken.AddSeconds(sec);
                        Move mv;
                        if (!moves.TryGetValue(key, out mv)) mv = Similar(key);
                        if (mv == null) moves[key] = mv = new Move { Name = name, Total = sec, End = end, Order = ++order, Warned = sec <= cfg.Warn };
                        mv.Seen++;
                        int times; mv.Spellings.TryGetValue(name, out times);
                        mv.Spellings[name] = ++times;
                        int shown; mv.Spellings.TryGetValue(mv.Name, out shown);
                        if (known != null || times > shown) mv.Name = name;
                        // The countdown runs on its own clock. Small differences are reading noise and are ignored;
                        // a big one has to show up three times in a row before it is believed.
                        double slack = sec == Math.Floor(sec) ? 1.2 : 0.4;
                        if (Math.Abs((end - mv.End).TotalSeconds) <= slack) { mv.Doubts = 0; continue; }
                        mv.Doubts = mv.Doubts > 0 && Math.Abs((end - mv.Doubt).TotalSeconds) <= slack ? mv.Doubts + 1 : 1;
                        mv.Doubt = end;
                        if (mv.Doubts < 3) continue;
                        mv.End = end; mv.Total = sec; mv.Doubts = 0; mv.Warned = sec <= cfg.Warn;
                    }
                BeginInvoke((Action)(() => seen.Text = rows.Count == 0 ? "Read nothing in the area." : "Read: " + string.Join(", ", rows.ToArray())));
            }
            catch (Exception ex)
            {
                if (closing) return;
                var msg = ex.GetBaseException().Message;
                testing = false;
                BeginInvoke((Action)(() => { WindowState = FormWindowState.Normal; status.Text = "Reading failed: " + msg; }));
                Thread.Sleep(2000);
            }
        }
    }

    // A name with a letter or two misread is the same move, not a new one.
    static string Key(string name) { return Regex.Replace(name.ToLowerInvariant(), "[^a-z]", ""); }

    TextBox movesBox;
    void SaveMoves() { File.WriteAllLines(Profiles.MovesFile, movesBox.Lines); }
    string[] knownNames = new string[0];
    void LoadNames()
    {
        knownNames = File.Exists(Profiles.MovesFile) ? Array.FindAll(File.ReadAllLines(Profiles.MovesFile), l => Key(l).Length > 0) : new string[0];
    }
    // The closest name from the list you typed, if one is close enough.
    string Known(string name)
    {
        string key = Key(name), best = null;
        int bestDistance = Math.Max(1, key.Length / 4) + 1;
        foreach (var candidate in knownNames)
        {
            int d = Distance(Key(candidate), key);
            if (d < bestDistance) { bestDistance = d; best = candidate.Trim(); }
        }
        return best;
    }
    Move Similar(string key)
    {
        foreach (var pair in moves)
            if (Distance(pair.Key, key) <= Math.Max(1, key.Length / 5)) return pair.Value;
        return null;
    }
    static int Distance(string a, string b)
    {
        var d = new int[b.Length + 1];
        for (int j = 0; j <= b.Length; j++) d[j] = j;
        for (int i = 1; i <= a.Length; i++)
        {
            int diagonal = d[0]; d[0] = i;
            for (int j = 1; j <= b.Length; j++)
            {
                int up = d[j];
                d[j] = Math.Min(Math.Min(d[j] + 1, d[j - 1] + 1), diagonal + (a[i - 1] == b[j - 1] ? 0 : 1));
                diagonal = up;
            }
        }
        return d[b.Length];
    }

    void Say(string text) { if (cfg.Voice) voice.SpeakAsync(text); }

    void Tick()
    {
        var now = DateTime.UtcNow;
        lock (moves)
        {
            foreach (var key in new List<string>(moves.Keys))
            {
                var m = moves[key];
                double left = (m.End - now).TotalSeconds;
                // A name seen only once is usually a misread, so it is never announced.
                if (m.Seen >= 2 && !m.Warned && cfg.Warn > 0 && left <= cfg.Warn && left > 0) { m.Warned = true; Say(m.Name + " soon"); }
                if (left <= 0) { if (m.Seen >= 2) Say(m.Name + " ready"); moves.Remove(key); }
            }
        }
        lock (clicks) clicks.RemoveAll(t => (now - t).TotalSeconds > 1);

        if (WindowState != FormWindowState.Minimized) RefreshLive();
        int pid; var front = Native.GetForegroundWindow(); Native.GetWindowThreadProcessId(front, out pid);
        inGame = pid != ownId && (!cfg.RobloxOnly || IsRoblox(pid));
        CheckRightShift(front, pid);

        float k = cfg.Scale / 100f;
        string look = cfg.Scale + "|" + cfg.Opacity + "|" + cfg.BackOpacity + "|" + timers.Locked + "|" + cfg.StyleTimers + cfg.KeyColor + "," + cfg.PressedColor + "," + cfg.TextColor + "," + cfg.PressedText + "," + cfg.BorderColor + "," + cfg.KeySize + "," + cfg.KeyRound + "," + cfg.KeySpacing + "," + cfg.TimerRound;
        timers.Back = cfg.StyleTimers ? Ui.Rgb(cfg.KeyColor) : Color.FromArgb(18, 18, 22);
        var stamp = new System.Text.StringBuilder(look);
        int rowsShown = 0, n; lock (clicks) n = clicks.Count;
        lock (moves) foreach (var m in moves.Values) if (m.Seen >= 2) { rowsShown++; stamp.Append(m.Name).Append((m.End - now).TotalSeconds.ToString("0.0")); }
        timers.Size = new Size((int)(240 * k), (int)(Math.Max(1, rowsShown) * 30 * k + 18 * k));
        timers.Corner = (int)(cfg.TimerRound * k);
        keys.Size = KeysSize();
        Show(timers, !finding && cfg.Timers && (!timers.Locked || rowsShown > 0), cfg.BackOpacity, PaintTimers, stamp.ToString());
        Show(keys, !finding && cfg.Keys, 0, PaintKeys, look + down + rightDown + n);
    }
    // Overlays are only redrawn when something on them changed.
    static void Show(Overlay o, bool show, int back, Action<Graphics> draw, string stamp)
    {
        if (o.Visible != show) { o.Visible = show; o.Stamp = null; }
        if (!show || o.Stamp == stamp) return;
        o.Stamp = stamp; o.Render(back, draw);
    }
    bool IsRoblox(int pid)
    {
        if (pid != frontPid)
        {
            frontPid = pid; frontName = "";
            try { using (var p = Process.GetProcessById(pid)) frontName = p.ProcessName.ToLowerInvariant(); }
            catch (ArgumentException) { } catch (InvalidOperationException) { }
        }
        return frontName.StartsWith("roblox");
    }

    void PaintTimers(Graphics g) { PaintTimers(g, Running()); }
    void PaintTimers(Graphics g, List<Move> list)
    {
        float k = cfg.Scale / 100f; g.ScaleTransform(k, k); g.TranslateTransform(10, 4);
        using (var font = new Font("Segoe UI", 9, FontStyle.Bold))
        using (var red = new SolidBrush(cfg.StyleTimers ? Ui.Rgb(cfg.TextColor) : Red))
        using (var right = new StringFormat { Alignment = StringAlignment.Far })
        using (var track = new SolidBrush(Color.FromArgb(70, 70, 80)))
        {
            int y = 6;
            if (list.Count == 0) g.DrawString("Timers go here", font, red, 8, y);
            foreach (var m in list)
            {
                double left = Math.Max(0, (m.End - DateTime.UtcNow).TotalSeconds);
                g.DrawString(m.Name, font, red, 8, y);
                g.DrawString(left.ToString("0.0") + "s", font, Brushes.White, new RectangleF(110, y, 102, 18), right);
                Ui.Round(g, new Rectangle(10, y + 19, 200, 4), 2, track.Color);
                Ui.Round(g, new Rectangle(10, y + 19, Math.Max(4, (int)(200 * (1 - left / m.Total))), 4), 2, red.Color);
                y += 30;
            }
        }
    }
    int BarHeight { get { return Math.Max(14, cfg.KeySize * 36 / 100); } }
    Size KeysSize() { return new Size(cfg.KeySize * 2 + cfg.KeySpacing + 4, cfg.KeySize * 4 / 5 + cfg.KeySpacing + BarHeight + 4); }
    void PaintKeys(Graphics g)
    {
        int w = cfg.KeySize, h = w * 4 / 5, gap = cfg.KeySpacing;
        int n; lock (clicks) n = clicks.Count;
        KeyBox(g, new Rectangle(2, 2, w, h), "M1", down, w * 0.28f);
        KeyBox(g, new Rectangle(2 + w + gap, 2, w, h), "M2", rightDown, w * 0.28f);
        KeyBox(g, new Rectangle(2, 2 + h + gap, w * 2 + gap, BarHeight), n + " CPS", false, Math.Max(9, w * 0.19f));
    }
    void KeyBox(Graphics g, Rectangle r, string text, bool pressed, float size)
    {
        int round = Math.Min(cfg.KeyRound, r.Height / 2 - 1);
        Ui.Round(g, r, round, pressed ? Ui.Rgb(cfg.PressedColor) : Color.FromArgb(215, Ui.Rgb(cfg.KeyColor)));
        if (cfg.BorderColor != cfg.KeyColor) Ui.Outline(g, r, round, Ui.Rgb(cfg.BorderColor), 1.5f);
        using (var font = new Font("Segoe UI", size, FontStyle.Bold, GraphicsUnit.Pixel))
        using (var brush = new SolidBrush(Ui.Rgb(pressed ? cfg.PressedText : cfg.TextColor)))
        using (var mid = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
            g.DrawString(text, font, brush, r, mid);
    }

    IntPtr OnMouse(int code, IntPtr w, IntPtr l)
    {
        int msg = (int)w;
        if (code >= 0 && msg >= 0x201 && msg <= 0x205) // plain movement passes straight through
        {
            bool injected = (((Native.MouseData)Marshal.PtrToStructure(l, typeof(Native.MouseData))).flags & 1) != 0;
            if (msg == 0x201) lock (clicks) clicks.Add(DateTime.UtcNow);
            if (!injected)
            {
                bool flip = clickerOn && cfg.Toggle && inGame;
                if (msg == 0x201) { downAt = DateTime.UtcNow; down = true; if (flip) toggled = !toggled; }
                if (msg == 0x202) down = false;
                if (msg == 0x204) { rightAt = DateTime.UtcNow; rightDown = true; if (flip && cfg.RightToo) toggledRight = !toggledRight; }
                if (msg == 0x205) rightDown = false;
            }
        }
        return Native.CallNextHookEx(IntPtr.Zero, code, w, l);
    }

    void ClickLoop()
    {
        bool heldL = false, heldR = false, fine = false;
        DateTime began = DateTime.MinValue;
        while (!closing)
        {
            if (clickerOn != fine) { fine = clickerOn; if (fine) Native.timeBeginPeriod(1); else Native.timeEndPeriod(1); } // exact click timing, only while in use
            var now = DateTime.UtcNow;
            bool go = clickerOn && inGame;
            bool left = go && (cfg.Toggle ? toggled && !down : down && (now - downAt).TotalMilliseconds > 120);
            bool right = go && cfg.RightToo && (cfg.Toggle ? toggledRight && !rightDown : rightDown && (now - rightAt).TotalMilliseconds > 120);
            // Release a synthetic press that landed after the real button was let go.
            if (heldL && !down) { Native.Button(4); heldL = false; }
            if (heldR && !rightDown) { Native.Button(16); heldR = false; }
            if (!left && !right) { began = DateTime.MinValue; Thread.Sleep(clickerOn ? 5 : 50); continue; }

            if (began == DateTime.MinValue) began = now;
            double ramp = cfg.Wind == 0 ? 1 : Math.Min(1, 0.3 + 0.7 * (now - began).TotalSeconds / (cfg.Wind == 1 ? 0.5 : 1.2));
            int half = Math.Max(1, (int)(500 / (cfg.Cps * ramp)));
            bool hold = !cfg.Toggle;
            // Holding: the button is already down, so each click is release then press.
            if (left) Native.Button(hold ? 4 : 2);
            if (right) Native.Button(hold ? 16 : 8);
            Thread.Sleep(half);
            if (left) { if (!hold) Native.Button(4); else if (down) { Native.Button(2); heldL = true; } }
            if (right) { if (!hold) Native.Button(16); else if (rightDown) { Native.Button(8); heldR = true; } }
            Thread.Sleep(half);
        }
        if (fine) Native.timeEndPeriod(1);
    }
}

static class Program
{
    public static readonly EventWaitHandle ShowMe = new EventWaitHandle(false, EventResetMode.AutoReset, "CooldownCaller.Show");

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--selftest") return SelfTest();
        if (args.Length > 0 && args[0] == "--update") // same as the button, without the window
        {
            try
            {
                var latest = Updater.Latest();
                Console.WriteLine("have " + Updater.Current + ", latest " + latest);
                if (latest > Updater.Current) { Updater.Install(latest); Console.WriteLine("installed " + latest); }
                return 0;
            }
            catch (Exception ex) { Console.WriteLine("failed: " + ex.GetBaseException().Message); return 1; }
        }
        if (args.Length > 0 && args[0] == "--bench")
        {
            using (var b = new Bitmap(339, 224))
            using (var f = new Font("Segoe UI", 10, FontStyle.Bold))
            {
                using (var g = Graphics.FromImage(b)) { g.Clear(Color.FromArgb(25, 35, 55)); for (int i = 0; i < 4; i++) g.DrawString("Water Dragon          " + (i + 3) + ".5s", f, Brushes.Red, 6, 6 + i * 32); }
                Reader.Read(b);
                var me = Process.GetCurrentProcess(); var cpu = me.TotalProcessorTime; var sw = Stopwatch.StartNew();
                for (int i = 0; i < 40; i++) Reader.Read(b);
                me.Refresh();
                File.WriteAllText("bench.txt", "per read: " + sw.ElapsedMilliseconds / 40.0 + " ms wall, " + (me.TotalProcessorTime - cpu).TotalMilliseconds / 40 + " ms cpu");
            }
            return 0;
        }
        Native.SetProcessDPIAware();
        Application.EnableVisualStyles();
        if (args.Length > 0 && args[0] == "--shot")
        {
            MainForm.UseTestFolder(); Profiles.Open(); foreach (var n in new[] { "Fire", "Water build" }) Profiles.Create(n);
            var f = new MainForm { StartPosition = FormStartPosition.Manual, Location = new Point(-4000, 0) }; f.Show();
            f.ShowSample(); f.RefreshLive();
            for (int i = 0; i < 7; i++)
                using (var b = new Bitmap(f.Width, f.Height)) { f.ShowPage(i); Application.DoEvents(); f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height)); b.Save("shot" + i + ".png"); }
            f.Unhook();
            return 0;
        }
        Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal; // the game always goes first
        // Two copies would click and talk twice. A second one brings the first forward and quits.
        bool first;
        using (var one = new Mutex(false, "CooldownCaller.Running", out first))
        {
            if (!first) { ShowMe.Set(); return 0; }
            Application.Run(new MainForm());
        } // let go before a restart, so the new version is allowed to open
        if (Updater.Restart != null) Process.Start(Updater.Restart);
        return 0;
    }

    // Draws a fake cooldown list and checks that it is read back.
    static int SelfTest()
    {
        using (var b = new Bitmap(221, 70))
        {
            using (var g = Graphics.FromImage(b))
            using (var f = new Font("Segoe UI", 10, FontStyle.Bold))
            using (var red = new SolidBrush(Color.FromArgb(255, 70, 100)))
            {
                g.Clear(Color.FromArgb(25, 35, 55));
                g.DrawString("Water Dragon", f, red, 6, 6); g.DrawString("4.5s", f, red, 180, 6);
                g.DrawString("Water Wave", f, red, 6, 38); g.DrawString("8.1s", f, red, 180, 38);
            }
            var log = new List<string>();
            int good = 0;
            foreach (var row in Reader.Read(b))
            {
                string name; double sec;
                bool ok = Reader.Parse(row, out name, out sec);
                if (ok) good++;
                log.Add(row + " => " + (ok ? name + " / " + sec.ToString(CultureInfo.InvariantCulture) : "not parsed"));
            }
            File.WriteAllLines(Path.Combine(Application.StartupPath, "selftest.txt"), log.ToArray());
            using (var big = new Bitmap(1920, 1080))
            {
                using (var g = Graphics.FromImage(big))
                using (var f = new Font("Segoe UI", 11))
                {
                    g.Clear(Color.FromArgb(40, 60, 50));
                    g.DrawString("Health 100   Chakra 250   [Player]: hello there", f, Brushes.White, 40, 60);
                    g.DrawImage(b, 1650, 800, b.Width, b.Height);
                }
                var box = Reader.Find(big);
                bool ok = box.Contains(new Rectangle(1656, 806, 205, 54)) && box.Width < 400;
                File.AppendAllText(Path.Combine(Application.StartupPath, "selftest.txt"), "find: " + box + " " + ok);
                if (!ok) return 2;
            }
            var wrong = MainForm.TestProfiles();
            File.AppendAllText(Path.Combine(Application.StartupPath, "selftest.txt"), "\r\nprofiles: " + (wrong ?? "ok"));
            if (wrong != null) return 3;
            return good == 2 ? 0 : 1;
        }
    }
}
