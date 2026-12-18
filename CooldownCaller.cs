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
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, string l);
    [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr icon);
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] public static extern int SetWindowTheme(IntPtr h, string app, string ids);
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

    const int Radius = 9; // pixels around a letter that count as its background
    // Text is brighter than what is right around it, in at least one color. The game world behind it mostly is not.
    // Returns that difference as black on white, so walls, sand and sky drop out before the text is read.
    static Bitmap Ink(Bitmap src)
    {
        int w = src.Width, h = src.Height; var all = new Rectangle(0, 0, w, h);
        var p = new byte[w * h * 4];
        var d = src.LockBits(all, ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
        Marshal.Copy(d.Scan0, p, 0, p.Length); src.UnlockBits(d);
        var diff = new byte[w * h]; var sum = new int[(w + 1) * (h + 1)];
        for (int c = 0; c < 3; c++)
        {
            for (int y = 0; y < h; y++) for (int x = 0, run = 0; x < w; x++) { run += p[(y * w + x) * 4 + c]; sum[(y + 1) * (w + 1) + x + 1] = sum[y * (w + 1) + x + 1] + run; }
            for (int y = 0; y < h; y++)
            {
                int top = Math.Max(0, y - Radius) * (w + 1), bottom = Math.Min(h, y + Radius + 1) * (w + 1), rows = (bottom - top) / (w + 1);
                for (int x = 0; x < w; x++)
                {
                    int left = Math.Max(0, x - Radius), right = Math.Min(w, x + Radius + 1);
                    int v = p[(y * w + x) * 4 + c] - (sum[bottom + right] - sum[bottom + left] - sum[top + right] + sum[top + left]) / (rows * (right - left));
                    if (v > diff[y * w + x]) diff[y * w + x] = (byte)v;
                }
            }
        }
        var count = new int[256]; foreach (var v in diff) count[v]++;
        int peak = 255; for (int seen = 0; peak > 60 && (seen += count[peak]) < w * h / 200; peak--) { }
        double low = peak * 0.15, span = peak - low;
        for (int i = 0; i < diff.Length; i++) { byte v = (byte)(255 - Math.Max(0, Math.Min(255, (diff[i] - low) * 255 / span))); p[i * 4] = p[i * 4 + 1] = p[i * 4 + 2] = v; p[i * 4 + 3] = 255; }
        var ink = new Bitmap(w, h, PixelFormat.Format32bppRgb);
        d = ink.LockBits(all, ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb); Marshal.Copy(p, 0, d.Scan0, p.Length); ink.UnlockBits(d);
        return ink;
    }

    static List<OcrWord> Words(Bitmap src, out double k) { using (var ink = Ink(src)) return Recognize(ink, out k); }
    static List<OcrWord> Recognize(Bitmap ink, out double k)
    {
        if (engine == null) engine = OcrEngine.TryCreateFromLanguage(new Windows.Globalization.Language("en-US"));
        if (engine == null) engine = OcrEngine.TryCreateFromUserProfileLanguages();
        if (engine == null) throw new InvalidOperationException("Windows has no OCR language installed. Add English under Settings > Time & Language > Language.");
        k = Math.Min(3.0, (double)OcrEngine.MaxImageDimension / Math.Max(ink.Width, ink.Height));
        int w = (int)(ink.Width * k), h = (int)(ink.Height * k);
        using (var big = new Bitmap(w, h, PixelFormat.Format32bppRgb))
        {
            using (var g = Graphics.FromImage(big))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                g.DrawImage(ink, 0, 0, w, h);
            }
            var data = big.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, big.PixelFormat);
            if (px.Length != data.Stride * h) px = new byte[data.Stride * h];
            Marshal.Copy(data.Scan0, px, 0, px.Length);
            big.UnlockBits(data);
            for (int i = 3; i < px.Length; i += 4) px[i] = 255;
        }
        var buffer = Windows.Security.Cryptography.CryptographicBuffer.CreateFromByteArray(px);
        var words = new List<OcrWord>();
        using (var soft = SoftwareBitmap.CreateCopyFromBuffer(buffer, BitmapPixelFormat.Bgra8, w, h))
            foreach (var line in Wait(engine.RecognizeAsync(soft)).Lines) words.AddRange(line.Words);
        return words;
    }

    class Line { public string Text; public Rectangle Box; public int Limit; } // Limit: where the next text on the same height starts

    // Returns the text rows found in the image, words on the same height joined left to right.
    // boxes, if given, receives where the rows with a time are.
    public static List<string> Read(Bitmap src, List<Rectangle> boxes = null)
    {
        lock (gate)
            using (var ink = Ink(src))
            {
                double k; var lines = Lines(Recognize(ink, out k), k, src.Width);
                string name; double sec;
                var late = lines.FindAll(l => !Parse(l.Text, out name, out sec) && Regex.Matches(l.Text, "[A-Za-z]").Count >= 4);
                if (late.Count > 0) SecondLook(ink, late.GetRange(0, Math.Min(8, late.Count)));
                if (boxes != null) foreach (var l in lines) if (Exact.IsMatch(l.Text)) boxes.Add(l.Box);
                return lines.ConvertAll(l => l.Text);
            }
    }
    static List<Line> Lines(List<OcrWord> words, double k, int width)
    {
        words.Sort((a, b) => a.BoundingRect.Y.CompareTo(b.BoundingRect.Y));
        var rows = new List<List<OcrWord>>();
        foreach (var w in words)
        {
            var last = rows.Count > 0 ? rows[rows.Count - 1] : null;
            if (last != null && SameRow(w, last[0])) last.Add(w);
            else rows.Add(new List<OcrWord> { w });
        }
        var lines = new List<Line>();
        foreach (var row in rows)
        {
            row.Sort((a, b) => a.BoundingRect.X.CompareTo(b.BoundingRect.X));
            var line = new Line { Text = row[0].Text, Box = Box(row[0], k), Limit = width }; lines.Add(line);
            for (int i = 1; i < row.Count; i++)
            {
                var a = row[i - 1]; var b = row[i];
                // A name after a finished time or a wide gap is the next move, in lists with more than one column.
                bool far = b.BoundingRect.X - a.BoundingRect.Right > Math.Max(a.BoundingRect.Height, b.BoundingRect.Height) * 2.5;
                if ((far || Done.IsMatch(line.Text)) && Regex.IsMatch(b.Text, "[A-Za-z]{2}") && !TimePart.IsMatch(b.Text))
                {
                    line.Limit = Box(b, k).Left;
                    line = new Line { Text = b.Text, Box = Box(b, k), Limit = width }; lines.Add(line);
                    continue;
                }
                bool split = TimePart.IsMatch(a.Text) && TimePart.IsMatch(b.Text) && b.BoundingRect.X - a.BoundingRect.Right < Math.Max(a.BoundingRect.Height, b.BoundingRect.Height) * 0.45;
                line.Text += (split ? "" : " ") + b.Text; // "1" and "5.6s" right next to each other are one time
                line.Box = Rectangle.Union(line.Box, Box(b, k));
            }
        }
        return lines;
    }
    // Short times standing far from their name are sometimes skipped. Those rows are read again,
    // put under each other on a clean sheet with the empty space between name and time taken out.
    static void SecondLook(Bitmap ink, List<Line> late)
    {
        var strips = new List<Rectangle>(); int tall = 0;
        foreach (var l in late)
        {
            int pad = l.Box.Height / 4 + 2, top = Math.Max(0, l.Box.Top - pad), left = Math.Max(0, l.Box.Left - 4);
            var r = Rectangle.FromLTRB(left, top, Math.Max(left + 1, l.Limit), Math.Min(ink.Height, l.Box.Bottom + pad));
            strips.Add(r); tall += r.Height + 12;
        }
        using (var sheet = new Bitmap(ink.Width + 40, tall + 24, PixelFormat.Format32bppRgb))
        {
            var starts = new List<int>();
            using (var g = Graphics.FromImage(sheet))
            {
                g.Clear(Color.White); int y = 12;
                foreach (var r in strips)
                {
                    starts.Add(y); int x = 12, empty = 0, from = r.Left;
                    for (int c = r.Left; c <= r.Right; c++)
                    {
                        bool blank = c == r.Right;
                        if (!blank) { blank = true; for (int n = r.Top; n < r.Bottom && blank; n++) blank = ink.GetPixel(c, n).R > 110; }
                        empty = blank ? empty + 1 : 0;
                        if (empty == 10 || c == r.Right) // copy what came before a wide gap, then skip the rest of the gap
                        {
                            var part = new Rectangle(from, r.Top, c - from, r.Height);
                            if (part.Width > 0) { g.DrawImage(ink, new Rectangle(x, y, part.Width, part.Height), part, GraphicsUnit.Pixel); x += part.Width; }
                        }
                        if (empty >= 10) from = c + 1;
                    }
                    y += r.Height + 12;
                }
            }
            double k; var again = Lines(Recognize(sheet, out k), k, sheet.Width);
            foreach (var l in again)
            {
                string name; double sec; if (!Parse(l.Text, out name, out sec)) continue;
                int middle = l.Box.Top + l.Box.Height / 2, n = starts.FindLastIndex(top => top <= middle);
                if (n >= 0) late[n].Text = l.Text;
            }
        }
    }

    // Looks for "name ... 4.5s" rows anywhere on a screenshot and returns a box around them.
    public static Rectangle Find(Bitmap screen)
    {
        double k; List<OcrWord> words;
        lock (gate) words = Words(screen, out k);
        var found = new List<Rectangle>();
        foreach (var t in words)
        {
            if (!Regex.IsMatch(t.Text, "^(" + Digit + "{1,3}[.,]" + Digit + @"[sS5$]?|\d{1,3}[sS])$")) continue;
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

    // Letters that digits are often mistaken for, and what they really are.
    const string Wrong = "OoQDIiLl|!SsGbBZzTA", Right = "0000111111556682274";
    const string Digit = @"[0-9OoQDIiLl|!SsGbBZzTA]";
    // What was understood, for showing to the user.
    public static string Tidy(List<string> rows, string between)
    {
        var good = new List<string>(); string name; double sec;
        foreach (var r in rows) if (Parse(r, out name, out sec)) good.Add(name + " " + sec.ToString("0.0", CultureInfo.InvariantCulture) + "s");
        return string.Join(between, (good.Count > 0 ? good : rows).ToArray());
    }
    static readonly Regex TimePart = new Regex("^(" + Digit + @"|[.,:])+[sS$]?$");
    static readonly Regex Exact = new Regex(@"^(?<name>.*?[A-Za-z]{2}.*?)\s+(?<a>" + Digit + @"{1,3})\s?[.,:]\s?(?<b>" + Digit + @")\s*[sS5$]?[.,]?$");
    static readonly Regex Whole = new Regex(@"^(?<name>.*?[A-Za-z]{2}.*?)\s+((?<a>\d{1,3})\s*[sS$]?|(?<a>" + Digit + @"{1,2})[s$])$");
    static readonly Regex Done = new Regex(@"[A-Za-z]{2}.*\s(" + Digit + @"{1,3}\s?[.,:]\s?" + Digit + @"\s*[sS5$]?|\d{1,3}\s?[sS$])$");
    static double Number(string t)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var c in t) { int n = Wrong.IndexOf(c); sb.Append(n < 0 ? c : Right[n]); }
        return double.Parse(sb.ToString(), CultureInfo.InvariantCulture);
    }
    public static bool Parse(string text, out string name, out double seconds) { bool whole; return Parse(text, out name, out seconds, out whole); }
    // whole: the time had no decimal point, so it is either whole seconds or the point was missed.
    public static bool Parse(string text, out string name, out double seconds, out bool whole)
    {
        name = null; seconds = 0; text = text.Trim();
        var m = Exact.Match(text); whole = !m.Success;
        if (whole) m = Whole.Match(text);
        if (!m.Success) return false;
        name = Clean(m.Groups["name"].Value);
        seconds = Number(m.Groups["a"].Value) + (whole ? 0 : Number(m.Groups["b"].Value) / 10);
        return seconds > 0 && seconds <= 300;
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

// Windows search finds programs by their Start menu shortcut.
static class StartMenu
{
    public static string Folder = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
    static string Link { get { return Path.Combine(Folder, "Cooldown Caller.lnk"); } }
    public static bool On { get { return File.Exists(Link); } }
    static object Call(object on, string what, System.Reflection.BindingFlags how, params object[] with) { return on.GetType().InvokeMember(what, how, null, on, with); }
    static object Open() { return Call(Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")), "CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, Link); }
    public static string Target() { return (string)Call(Open(), "TargetPath", System.Reflection.BindingFlags.GetProperty); }
    public static void Set(bool on)
    {
        if (!on) { File.Delete(Link); return; }
        var link = Open(); var set = System.Reflection.BindingFlags.SetProperty;
        Call(link, "TargetPath", set, Application.ExecutablePath);
        Call(link, "WorkingDirectory", set, Application.StartupPath);
        Call(link, "Description", set, "Calls out your Roblox cooldowns");
        Call(link, "Save", System.Reflection.BindingFlags.InvokeMethod);
    }
    // The app was moved to another folder: point the shortcut at where it is now.
    public static void Repair() { if (On && !string.Equals(Target(), Application.ExecutablePath, StringComparison.OrdinalIgnoreCase)) Set(true); }
}

// Turns single readings, some of them wrong, into steady timers.
// Every reading says when its move will be ready. Right readings agree on that moment, wrong ones are scattered,
// so a timer is only shown once readings agree, and it always follows the moment most of the recent ones point to.
class Tracker
{
    class Reading { public DateTime End, Other; public double Slack; public bool Split; }
    class Track : Move { internal List<Reading> Readings = new List<Reading>(); public int Hits, Unsure; public DateTime First, Last; }
    public readonly Dictionary<string, Move> Moves = new Dictionary<string, Move>();
    readonly Dictionary<string, int> heard = new Dictionary<string, int>(); // how often each spelling was read
    readonly Dictionary<string, DateTime> finished = new Dictionary<string, DateTime>();
    int count;

    // The letters of a name, and any number that stands on its own: "Skill 2" is not "Skill 1".
    public static string Key(string name)
    {
        var numbers = new System.Text.StringBuilder();
        foreach (Match m in Regex.Matches(name, @"\b\d+\b")) numbers.Append(m.Value);
        return Regex.Replace(name.ToLowerInvariant(), "[^a-z]", "") + numbers;
    }
    static string Number(string key) { return key.TrimStart("abcdefghijklmnopqrstuvwxyz".ToCharArray()); }

    public void Add(List<string> rows, DateTime taken, string[] known, int warn)
    {
        var used = new HashSet<Move>(); var left = new List<KeyValuePair<string, Reading>>(); bool any = false;
        foreach (var row in rows)
        {
            string name; double sec; bool whole;
            if (!Reader.Parse(row, out name, out sec, out whole)) continue;
            any = true;
            name = Closest(name, known) ?? name;
            var r = new Reading { End = taken.AddSeconds(sec), Slack = whole ? 1.1 : 0.4, Split = whole && sec >= 10, Other = taken.AddSeconds(sec / 10) };
            DateTime done; if (finished.TryGetValue(Key(name), out done) && Math.Abs((r.End - done).TotalSeconds) < 1) continue; // the last moments of one already called
            int times; heard.TryGetValue(name, out times); heard[name] = times + 1;
            var track = Find(Key(name), used);
            if (track == null) { left.Add(new KeyValuePair<string, Reading>(name, r)); continue; }
            used.Add(track); Count(track, r, taken, warn); track.Name = Spelling(track.Name, known);
        }
        foreach (var pair in left)
        {
            // Half a name with the same time as a move that was not read this round is that move.
            Track track = null; var key = Key(pair.Key);
            foreach (var m in Moves)
                if (m.Value.Seen >= 2 && !used.Contains(m.Value) && Math.Abs((m.Value.End - pair.Value.End).TotalSeconds) < 0.35 && Distance(m.Key, key) <= m.Key.Length * 0.6) track = (Track)m.Value;
            if (track == null)
            {
                if (key.Length < 3 || Moves.ContainsKey(key)) continue;
                Moves[key] = track = new Track { Name = Spelling(pair.Key, known), Order = ++count, First = taken, End = pair.Value.End };
            }
            used.Add(track); Count(track, pair.Value, taken, warn);
        }
        // A name read once or twice and never again was not a move.
        if (any) foreach (var key in new List<string>(Moves.Keys)) { var t = Moves[key] as Track; if (t != null && t.Hits < 4 && (taken - t.Last).TotalSeconds > 3) Moves.Remove(key); }
    }
    public void Finish(string key, Move m) { Moves.Remove(key); if (m.Seen >= 2) { finished[key] = m.End; finished[Key(m.Name)] = m.End; } }
    public void Clear() { Moves.Clear(); finished.Clear(); }
    // Read again soon while a timer is not certain, but not forever.
    public bool Unsettled() { foreach (var m in Moves.Values) { var t = m as Track; if (t != null && t.Unsure > 0 && t.Unsure < 4) return true; } return false; }

    static void Count(Track t, Reading r, DateTime taken, int warn)
    {
        t.Hits++; t.Last = taken; t.Readings.Add(r); if (t.Readings.Count > 8) t.Readings.RemoveAt(0);
        double best = 0; int votes = 0; var end = t.End; double slack = 0;
        foreach (var from in t.Readings)
            for (int side = 0; side < (from.Split ? 2 : 1); side++)
            {
                var at = side == 0 ? from.End : from.Other; double wide = side == 0 ? from.Slack : 0.4, score = 0, weight = 1; int n = 0;
                var exact = new List<DateTime>(); var rough = new List<DateTime>();
                for (int i = t.Readings.Count - 1; i >= 0; i--, weight *= 0.85)
                {
                    var o = t.Readings[i];
                    bool main = Math.Abs((o.End - at).TotalSeconds) <= Math.Max(wide, o.Slack), other = !main && o.Split && Math.Abs((o.Other - at).TotalSeconds) <= 0.4;
                    if (!main && !other) continue;
                    n++; score += main ? weight : weight * 0.9; (main && o.Slack > 1 ? rough : exact).Add(main ? o.End : o.Other);
                }
                if (score <= best + 0.001) continue;
                var agreed = exact.Count > 0 ? exact : rough; agreed.Sort();
                best = score; votes = n; end = agreed[agreed.Count / 2]; slack = exact.Count > 0 ? 0.25 : 0.8;
            }
        if (votes < 2) { t.Unsure++; return; }
        bool fits = Math.Abs((r.End - end).TotalSeconds) <= r.Slack || r.Split && Math.Abs((r.Other - end).TotalSeconds) <= 0.4;
        t.Unsure = fits ? 0 : t.Unsure + 1;
        bool first = t.Seen < 2; double moved = (end - t.End).TotalSeconds;
        if (first || Math.Abs(moved) > slack) t.End = end; // smaller differences are reading noise
        if (first || Math.Abs(moved) > 1) { t.Total = Math.Max(0.5, (end - (first ? t.First : taken)).TotalSeconds); t.Warned = (end - taken).TotalSeconds <= warn; }
        t.Seen = votes;
    }
    Track Find(string key, HashSet<Move> used)
    {
        Track best = null; int far = Math.Max(1, key.Length / 4) + 1;
        foreach (var m in Moves)
        {
            if (used.Contains(m.Value) || !(m.Value is Track)) continue;
            if (Number(m.Key) != Number(key)) continue;
            int d = Math.Min(Distance(m.Key, key), Distance(Key(m.Value.Name), key));
            if (d < far) { far = d; best = (Track)m.Value; }
        }
        return best;
    }
    // Without a move list, the spelling that was read most often is taken.
    string Spelling(string name, string[] known)
    {
        if (Array.IndexOf(known, name) >= 0) return name;
        string key = Key(name), best = name; int most; heard.TryGetValue(name, out most);
        foreach (var h in heard) if (h.Value > most && Number(Key(h.Key)) == Number(key) && Distance(Key(h.Key), key) <= Math.Max(1, key.Length / 4)) { best = h.Key; most = h.Value; }
        return best;
    }
    // The closest name from the list, if one is close enough.
    public static string Closest(string name, string[] known)
    {
        string key = Key(name), best = null; int far = Math.Max(1, key.Length / 4) + 1;
        foreach (var k in known) { if (Number(Key(k)) != Number(key)) continue; int d = Distance(Key(k), key); if (d < far) { far = d; best = k.Trim(); } }
        return best;
    }
    // How many letters have to change to get from one word to the other.
    public static int Distance(string a, string b)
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
}
class Move { public string Name; public DateTime End; public double Total; public int Seen, Order; public bool Warned; }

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
    // The window's colors. All of them come from the "Pressed" color of the style.
    public static Color Accent, OnAccent, Tint, Side, Line; public static int Theme = -1;
    static Ui() { SetTheme(0xA594F9); }
    public static Color Mix(Color a, Color b, double t) { return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t)); }
    public static double Light(Color c) { return 0.299 * c.R + 0.587 * c.G + 0.114 * c.B; }
    public static void SetTheme(int rgb)
    {
        Theme = rgb; var c = Rgb(rgb);
        while (Light(c) < 105) c = Mix(c, Color.White, 0.12); // a dark pick still has to be readable on black
        Accent = c; OnAccent = Light(c) > 135 ? Color.Black : Color.White;
        Tint = Mix(Color.FromArgb(22, 22, 23), c, 0.28);
        Side = Mix(Color.FromArgb(11, 11, 12), c, 0.03); Line = Mix(Color.FromArgb(33, 33, 36), c, 0.1);
        Card.Fill = Mix(Color.FromArgb(19, 19, 20), c, 0.04); Card.Edge = Mix(Color.FromArgb(37, 37, 40), c, 0.07);
        Grid.SetBack(Mix(Color.FromArgb(6, 6, 7), c, 0.02));
    }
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
class Card : Panel
{
    public static Color Fill, Edge;
    public Card() { BackColor = Fill; DoubleBuffered = true; }
    protected override void OnPaint(PaintEventArgs e)
    {
        Grid.Under(e.Graphics, this);
        Ui.Round(e.Graphics, new Rectangle(0, 0, Width - 1, Height - 1), 9, Edge);
        Ui.Round(e.Graphics, new Rectangle(1, 1, Width - 3, Height - 3), 8, Fill);
    }
}
// The window's background: thin lines that fade out towards the edges and light up around the mouse.
static class Grid
{
    public static Color Back;
    public static void SetBack(Color c) { Back = c; if (sheet != null) sheet.Dispose(); sheet = null; }
    const int Step = 20; public const int Reach = 150;
    public static Point Mouse; public static float Glow; // 0 is off, 1 is full
    static Bitmap sheet;

    // The resting grid never changes, so it is drawn once and then only copied.
    static Bitmap Sheet()
    {
        if (sheet != null) return sheet;
        sheet = new Bitmap(1000, 600, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(sheet))
        using (var brush = new SolidBrush(Back))
        {
            g.Clear(Back);
            for (int along = 0; along < 1000; along += 4)
                for (int across = 0; across < 1000; across += Step)
                {
                    if (across < 600) Dash(g, brush, along, across, 4, 1);
                    if (along < 600) Dash(g, brush, across, along, 1, 4);
                }
        }
        return sheet;
    }
    static void Dash(Graphics g, SolidBrush brush, int x, int y, int w, int h)
    {
        double dx = (x - 600) / 470.0, dy = (y - 340) / 330.0, alpha = 34 * (1 - Math.Sqrt(dx * dx + dy * dy));
        if (alpha < 1) return;
        brush.Color = Color.FromArgb((int)alpha, Ui.Mix(Color.White, Ui.Accent, 0.45)); g.FillRectangle(brush, x, y, w, h);
    }

    // Paints the part of the grid behind a control whose corner is at this place in the window.
    public static void Draw(Graphics g, Point at, Rectangle clip)
    {
        g.DrawImage(Sheet(), clip, new Rectangle(clip.X + at.X, clip.Y + at.Y, clip.Width, clip.Height), GraphicsUnit.Pixel);
        if (Glow <= 0) return;
        var seen = new Rectangle(clip.X + at.X, clip.Y + at.Y, clip.Width, clip.Height);
        using (var brush = new SolidBrush(Back))
            for (int a = Mouse.X - Reach; a < Mouse.X + Reach; a += 10)
                for (int b = Mouse.Y - Reach; b < Mouse.Y + Reach; b += 10)
                {
                    int x = a - a % 10, y = b - b % 10; // pieces of ten pixels, lined up with the grid
                    double dx = x + 5 - Mouse.X, dy = y + 5 - Mouse.Y, near = 1 - Math.Sqrt(dx * dx + dy * dy) / Reach;
                    if (near <= 0) continue;
                    brush.Color = Color.FromArgb((int)(120 * near * near * Glow), Ui.Accent);
                    if (y % Step == 0 && seen.IntersectsWith(new Rectangle(x, y, 10, 1))) g.FillRectangle(brush, x - at.X, y - at.Y, 10, 1);
                    if (x % Step == 0 && seen.IntersectsWith(new Rectangle(x, y, 1, 10))) g.FillRectangle(brush, x - at.X, y - at.Y, 1, 10);
                }
    }
    static Point Place(Control c) { int x = 0, y = 0; for (; c != null && !(c is Form); c = c.Parent) { x += c.Left; y += c.Top; } return new Point(x, y); }
    public static void Behind(Control c, Graphics g, Rectangle clip) { Draw(g, Place(c), clip); }
    // For controls with rounded corners: whatever they sit on shows through at the edges.
    public static void Under(Graphics g, Control c) { if (c.Parent is Backdrop) Behind(c, g, c.ClientRectangle); else g.Clear(c.Parent.BackColor); }

    // Redraws only the spot around the mouse, not the whole window.
    public static void Touch(Control parent, Point at)
    {
        parent.Invalidate(new Rectangle(at.X - Reach, at.Y - Reach, Reach * 2, Reach * 2));
        foreach (Control c in parent.Controls)
            if (c.Visible && (c is Backdrop || c is Label && c.BackColor == Color.Transparent)) Touch(c, new Point(at.X - c.Left, at.Y - c.Top));
    }
}
class Backdrop : Panel
{
    public Backdrop() { DoubleBuffered = true; }
    protected override void OnPaintBackground(PaintEventArgs e) { Grid.Behind(this, e.Graphics, e.ClipRectangle); }
    protected override void OnScroll(ScrollEventArgs e) { base.OnScroll(e); Invalidate(true); }
    protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); Invalidate(true); }
}
class Canvas : Panel { public Canvas() { DoubleBuffered = true; } }
// A button showing a colour (with its code) or a two-colour preset.
class StyleButton : Button
{
    public Func<int> First, Second; bool hover;
    protected override void OnMouseEnter(EventArgs e) { hover = true; base.OnMouseEnter(e); Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; base.OnMouseLeave(e); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; Grid.Under(g, this);
        Ui.Round(g, new Rectangle(0, 0, Width - 1, Height - 1), 7, Color.FromArgb(48, 48, 52));
        Ui.Round(g, new Rectangle(1, 1, Width - 3, Height - 3), 6, hover ? Color.FromArgb(36, 36, 39) : Color.FromArgb(27, 27, 29));
        int y = Height / 2, x;
        if (Second != null)
        {
            using (var b = new SolidBrush(Ui.Rgb(Second()))) g.FillEllipse(b, 17, y - 5, 10, 10);
            using (var b = new SolidBrush(Ui.Rgb(First()))) g.FillEllipse(b, 9, y - 5, 10, 10);
            x = 31;
        }
        else
        {
            Ui.Round(g, new Rectangle(8, y - 9, 20, 18), 5, Color.FromArgb(70, 70, 76));
            Ui.Round(g, new Rectangle(9, y - 8, 18, 16), 4, Ui.Rgb(First()));
            x = 36;
            using (var f = new Font("Segoe UI", 8)) TextRenderer.DrawText(g, "#" + First().ToString("X6"), f, new Rectangle(0, 0, Width - 8, Height), Color.Gray, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        }
        using (var f = new Font("Segoe UI Semibold", 8.5f)) TextRenderer.DrawText(g, Text, f, new Rectangle(x, 0, Width - x, Height), Color.Gainsboro, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -3, -3));
    }
}
class Chip : Control
{
    public Color Fill = Color.FromArgb(36, 36, 39);
    public Chip(string text, int width, int height) { DoubleBuffered = true; Size = new Size(width, height); ForeColor = Color.Silver; Font = new Font("Segoe UI Semibold", 8.5f); Text = text; }
    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        Grid.Under(e.Graphics, this);
        Ui.Round(e.Graphics, new Rectangle(0, 0, Width - 1, Height - 1), 6, Color.FromArgb(52, 52, 56));
        Ui.Round(e.Graphics, new Rectangle(1, 1, Width - 3, Height - 3), 5, Fill);
        TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, ForeColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}
// The profile in use, and a way to change it.
class ProfileButton : Button
{
    public bool Open; bool hover;
    protected override void OnMouseEnter(EventArgs e) { hover = true; base.OnMouseEnter(e); Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; base.OnMouseLeave(e); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; Grid.Under(g, this);
        if (hover || Open) Ui.Round(g, new Rectangle(0, 0, Width - 1, Height - 1), 7, Color.FromArgb(30, 30, 32));
        using (var f = new Font("Segoe UI Semibold", 11)) TextRenderer.DrawText(g, Text, f, new Rectangle(12, 0, Width - 68, Height), Color.White, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        using (var f = new Font("Segoe UI", 9)) TextRenderer.DrawText(g, "Switch", f, new Rectangle(0, 0, Width - 10, Height), hover || Open ? Ui.Accent : Color.Gray, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -3, -3));
    }
}
class DarkMenu : ToolStripProfessionalRenderer
{
    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { e.Graphics.Clear(Color.FromArgb(30, 30, 32)); }
    protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }
    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { using (var p = new Pen(Color.FromArgb(58, 58, 62))) e.Graphics.DrawRectangle(p, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1); }
    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e) { using (var p = new Pen(Color.FromArgb(58, 58, 62))) e.Graphics.DrawLine(p, 10, e.Item.Height / 2, e.Item.Width - 10, e.Item.Height / 2); }
    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e) { if (e.Item.Selected) using (var b = new SolidBrush(Ui.Tint)) e.Graphics.FillRectangle(b, 3, 1, e.Item.Width - 6, e.Item.Height - 2); }
}
class SidePanel : Panel
{
    public SidePanel() { DoubleBuffered = true; }
    protected override void OnPaintBackground(PaintEventArgs e) { Rail.Draw(e.Graphics, 0, 0); }
}
// The two highlights behind the sidebar rows: one on the open page, one that travels with the mouse.
// Rows and panel each paint their own part, so a highlight can slide across both.
static class Rail
{
    public static float Top, Bottom, HoverY, Hover;
    public static void Draw(Graphics g, int x, int y)
    {
        g.Clear(Ui.Side);
        if (Hover > 0.02f) Ui.Round(g, new Rectangle(10 - x, (int)Math.Round(HoverY) - y, 179, 31), 7, Ui.Mix(Ui.Side, Card.Edge, 0.6 * Hover));
        if (Bottom > Top) Ui.Round(g, new Rectangle(10 - x, (int)Math.Round(Top) - y, 179, (int)Math.Round(Bottom - Top) - 1), 7, Ui.Mix(Card.Edge, Ui.Accent, 0.16));
    }
}
class NavItem : Button
{
    public string Badge = ""; public bool Selected;
    public float Near, Flash;  // how close the mouse is, and how much of the last event still shows
    public int Level;          // pixels of the row that are filled
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; Rail.Draw(g, Left, Top);
        if (Level > 0) Ui.Round(g, new Rectangle(0, 0, Math.Max(14, Math.Min(Level, Width - 1)), Height - 1), 7, Color.FromArgb(50, Ui.Accent));
        if (Flash > 0.02f) Ui.Round(g, new Rectangle(0, 0, Width - 1, Height - 1), 7, Color.FromArgb((int)(110 * Math.Min(1, Flash)), Ui.Accent));
        var left = TextFormatFlags.Left | TextFormatFlags.VerticalCenter;
        using (var f = new Font("Segoe UI", 9.5f)) TextRenderer.DrawText(g, Text, f, new Rectangle(12 + (int)Math.Round(7 * Near), 0, 126, Height), Selected ? Color.White : Ui.Mix(Color.FromArgb(172, 172, 176), Color.White, Near), left);
        if (Badge != "")
            using (var f = new Font("Segoe UI", 8))
            {
                var r = new Rectangle(Width - 40, 7, 32, 18); bool on = Badge == "On" || Badge == "Set" || Badge[0] == 'M';
                Ui.Round(g, r, 5, on ? Ui.Tint : Color.FromArgb(36, 36, 39));
                TextRenderer.DrawText(g, Badge, f, r, on ? Ui.Mix(Ui.Accent, Color.White, 0.15) : Color.Silver, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -3, -3));
    }
}
class RoundButton : Button
{
    bool hover, pressed;
    protected override void OnMouseDown(MouseEventArgs e) { pressed = true; base.OnMouseDown(e); Invalidate(); }
    protected override void OnMouseUp(MouseEventArgs e) { pressed = false; base.OnMouseUp(e); Invalidate(); }
    protected override void OnMouseEnter(EventArgs e) { hover = true; base.OnMouseEnter(e); Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; base.OnMouseLeave(e); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        Grid.Under(e.Graphics, this);
        Ui.Round(e.Graphics, new Rectangle(0, 0, Width - 1, Height - 1), 8, pressed ? ControlPaint.Dark(BackColor, 0.02f) : hover ? ControlPaint.Light(BackColor, 0.15f) : BackColor);
        TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, BackColor == Ui.Accent ? Ui.OnAccent : ForeColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -4, -4));
    }
}
class Switch : CheckBox
{
    public Switch() { AutoSize = false; }
    protected override void OnPaint(PaintEventArgs e)
    {
        Grid.Under(e.Graphics, this);
        Ui.Round(e.Graphics, new Rectangle(0, 1, 43, 22), 11, Checked ? Ui.Accent : Color.FromArgb(75, 75, 86));
        e.Graphics.FillEllipse(Checked && Ui.Light(Ui.Accent) > 200 ? Brushes.Black : Brushes.White, Checked ? 24 : 3, 4, 16, 16);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, ClientRectangle);
    }
}
class Slider : Control
{
    public int Min, Max, Value, Pad = 60; public Action<int> Changed;
    public Slider() { DoubleBuffered = true; SetStyle(ControlStyles.Selectable, true); TabStop = true; }
    void Set(int v) { v = Math.Max(Min, Math.Min(Max, v)); if (v == Value) return; Value = v; Changed(v); Invalidate(); }
    void Drag(MouseEventArgs e) { if (e.Button == MouseButtons.Left) Set(Min + (int)Math.Round((e.X - 8) * (double)(Max - Min) / (Width - Pad))); }
    protected override void OnMouseDown(MouseEventArgs e) { Focus(); Drag(e); }
    protected override void OnMouseMove(MouseEventArgs e) { Drag(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); }
    protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Left) Set(Value - 1); if (e.KeyCode == Keys.Right) Set(Value + 1); }
    protected override void OnPaint(PaintEventArgs e)
    {
        int w = Width - Pad, x = 8 + w * (Value - Min) / (Max - Min), y = Height / 2;
        Ui.Round(e.Graphics, new Rectangle(8, y - 2, w, 4), 2, Color.FromArgb(75, 75, 86));
        if (x > 12) Ui.Round(e.Graphics, new Rectangle(8, y - 2, x - 8, 4), 2, Ui.Accent);
        e.Graphics.FillEllipse(Brushes.White, x - 7, y - 7, 14, 14);
        if (Pad == 60) TextRenderer.DrawText(e.Graphics, Value.ToString(), Font, new Rectangle(Width - 44, 0, 44, Height), Focused ? Ui.Accent : Color.White, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
    }
}

class MainForm : Form, IMessageFilter
{
    static Color Back { get { return Grid.Back; } }
    static readonly Color Panel_ = Color.FromArgb(30, 30, 36), Red = Color.FromArgb(255, 70, 100);
    Settings cfg = Profiles.Open();
    readonly List<Action> refresh = new List<Action>(); // brings every control in line with cfg
    readonly Tracker tracker = new Tracker(); Dictionary<string, Move> moves { get { return tracker.Moves; } }
    readonly SpeechSynthesizer voice = new SpeechSynthesizer();
    readonly List<DateTime> clicks = new List<DateTime>();
    readonly Overlay timers, keys;
    Label status, seen;
    Button watchButton;
    CheckBox clickerBox;
    volatile bool watching, clickerOn, down, rightDown, toggled, toggledRight, inGame, closing, finding;
    DateTime downAt, rightAt;
    int ownId = Process.GetCurrentProcess().Id, frontPid = -1; string frontName = "";
    Native.Hook hook; IntPtr hookId;
    public void Unhook() { closing = true; Native.UnhookWindowsHookEx(hookId); }

    public MainForm()
    {
        Ui.SetTheme(cfg.PressedColor);
        Text = "Cooldown Caller"; BackColor = Back; ForeColor = Color.White; Font = new Font("Segoe UI", 10);
        ClientSize = new Size(1000, 600); FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false;

        timers = new Overlay { Fade = cfg.Opacity / 100.0, Location = cfg.TimerPos };
        keys = new Overlay { Fade = cfg.Opacity / 100.0, Location = cfg.KeyPos };

        LoadNames();
        side = new SidePanel { Dock = DockStyle.Left, Width = 200, BackColor = Ui.Side };
        Controls.Add(side);
        side.Paint += (s, e) => Ui.Round(e.Graphics, new Rectangle(199, -9, 20, side.Height + 18), 1, Ui.Line);
        var brand = new Card { Bounds = new Rectangle(10, 12, 180, 46) }; side.Controls.Add(brand);
        Put(brand, Txt("Cooldown Caller", 11, true), 12, 12);
        MakeIcon();
        sideState = Txt("", 9, true); Put(side, sideState, 22, 550); Put(side, Txt("Version " + Updater.Current, 8, false), 23, 570);
        Controls.Add(new Panel { Bounds = new Rectangle(200, 44, 800, 1), BackColor = Ui.Line });
        crumb = Txt("", 9, true); Put(this, crumb, 224, 15);
        live = Txt("", 9, true); Put(this, live, 890, 15);
        status = new Label { BackColor = Color.Transparent, Bounds = new Rectangle(224, 558, 750, 34), ForeColor = Ui.Accent, TextAlign = ContentAlignment.MiddleLeft };
        Controls.Add(status);

        var p = Page("Overview", "Start here once your cooldown area is set.", 76);
        watchButton = Btn("Start watching (F7)", ToggleWatch, 200, true); Put(p, watchButton, 556, 14);
        Card c;
        board = new Backdrop { Bounds = new Rectangle(0, 84, 756, 388) }; p.Controls.Add(board);
        board.Paint += (s, e) => PaintBoard(e.Graphics);
        seen = new Label { Bounds = new Rectangle(0, 480, 756, 22), BackColor = Color.Transparent, ForeColor = Color.Gray, Font = new Font("Segoe UI", 9), AutoEllipsis = true, UseMnemonic = false }; p.Controls.Add(seen);

        p = Page("Cooldown area", "Show the app where your cooldowns appear.\nYou only need to do this once per resolution.", 110);
        Put(p, Btn("Test reading", TestReading, 110, false), 356, 14); Put(p, Btn("Draw it myself", DrawArea, 124, false), 474, 14); Put(p, Btn("Find automatically", FindAuto, 148, true), 608, 14);
        c = CardAt(p, "Current area", "Only this box is read", 0, 84, 474, 370);
        setChip = new Chip("Set", 60, 22); Put(c, setChip, 398, 16);
        var well = new Card { Bounds = new Rectangle(16, 64, 442, 178) }; c.Controls.Add(well);
        preview = new PictureBox { Bounds = new Rectangle(4, 4, 434, 170), BackColor = Color.FromArgb(14, 14, 15), SizeMode = PictureBoxSizeMode.Zoom }; well.Controls.Add(preview);
        preview.Paint += (s, e) =>
        {
            if (preview.Image != null) return;
            TextRenderer.DrawText(e.Graphics, "Run a test to see what the app sees", Font, preview.ClientRectangle, Color.Gray, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };
        testText = new Label { Bounds = new Rectangle(16, 248, 442, 42), ForeColor = Color.Silver, Font = new Font("Segoe UI", 9), AutoEllipsis = true }; c.Controls.Add(testText);
        areaSize = Tile(c, "Size", 16); areaPos = Tile(c, "Position", 168); Tile(c, "Reads", 320).Text = "2x a second";
        c = CardAt(p, "How it works", "", 490, 84, 266, 370);
        string[] steps = { "Click Find automatically", "You get 5 seconds to switch to Roblox. Use a move so its cooldown is on screen.", "Check the box", "If it missed the list or the box is too small, use Draw it myself.", "Test, then play", "Test reading shows if the names come out right. Then press F7." };
        for (int i = 0; i < 3; i++)
        {
            Put(c, new Chip((i + 1).ToString(), 26, 24), 16, 54 + i * 100); Put(c, Txt(steps[i * 2], 10, true), 52, 54 + i * 100);
            c.Controls.Add(new Label { Text = steps[i * 2 + 1], ForeColor = Color.Gray, Font = new Font("Segoe UI", 9), Bounds = new Rectangle(52, 78 + i * 100, 204, 70) });
        }
        Put(p, Txt("Reads only this box. Never touches game memory.", 9, false), 0, 470);

        p = Page("Voice", "Hear when your moves are ready.", 144);
        c = CardAt(p, "Callouts", "", 0, 84, 756, 150);
        Switch_(c, "Say moves out loud", 52, () => cfg.Voice, v => cfg.Voice = v);
        Slide(c, "Early warning (seconds, 0 = off)", 98, 0, 10, () => cfg.Warn, v => cfg.Warn = v);

        p = Page("Moves", "Misread names are matched to this list, so spell them like in the game.", 178);
        c = CardAt(p, "Your moves", "", 0, 84, 756, 396);
        var field = new Card { Bounds = new Rectangle(16, 46, 610, 36) }; c.Controls.Add(field);
        moveBox = new TextBox { BorderStyle = BorderStyle.None, BackColor = Card.Fill, ForeColor = Color.White, Bounds = new Rectangle(12, 9, 586, 20), MaxLength = 40, AccessibleName = "New move" }; field.Controls.Add(moveBox);
        moveBox.HandleCreated += (s, e) => Native.SendMessage(moveBox.Handle, 0x1501, (IntPtr)1, "Add a move, like Water Dragon"); // hint while empty
        moveBox.KeyDown += (s, e) => { if (e.KeyCode == System.Windows.Forms.Keys.Enter) { e.SuppressKeyPress = true; AddMove(); } };
        Put(c, Btn("Add move", AddMove, 106, true), 634, 46);
        moveList = new Panel { Bounds = new Rectangle(16, 94, 734, 290), AutoScroll = true }; c.Controls.Add(moveList);
        moveList.HandleCreated += (s, e) => Native.SetWindowTheme(moveList.Handle, "DarkMode_Explorer", null); // dark scroll bar
        ListMoves();

        p = Page("Auto clicker", "Hold M1 and it keeps clicking. Let go and it stops.\nQuick taps stay normal clicks. Check your game's rules first.", 236);
        clickerBox = Switch_(p, null, 34, () => clickerOn, v => { clickerOn = v; toggled = toggledRight = false; });
        Put(p, new Chip("F6 turns it on / off", 140, 30), 556, 19);
        c = CardAt(p, "Speed", "", 0, 84, 474, 396);
        var big = Txt(cfg.Cps.ToString(), 26, true); Put(c, big, 10, 34); Put(c, Txt("clicks per second", 9, false), 80, 58);
        c.Controls.Add(Follow(() => cfg.Cps, v => big.Text = v.ToString(), new Slider { Pad = 16, Min = 1, Max = 30, Changed = v => { cfg.Cps = v; big.Text = v.ToString(); }, Bounds = new Rectangle(8, 84, 458, 28), AccessibleName = "Clicks per second" }));
        Put(c, Txt("1", 8, false), 14, 110); Put(c, Txt("15", 8, false), 224, 110); Put(c, Txt("30", 8, false), 440, 110);
        Put(c, Txt("Wind-up", 10, true), 16, 134);
        Segments(c, 160, new[] { "Fast", "Medium", "Slow" }, () => cfg.Wind, v => cfg.Wind = v);
        Put(c, Txt("Mode", 10, true), 16, 212);
        Segments(c, 238, new[] { "Hold", "Toggle" }, () => cfg.Toggle ? 1 : 0, v => { cfg.Toggle = v == 1; toggled = toggledRight = false; });
        Switch_(c, "Also auto-click M2", 290, () => cfg.RightToo, v => { cfg.RightToo = v; toggledRight = false; });
        Put(c, Txt("The right mouse button works the same way.", 9, false), 16, 311);
        Switch_(c, "Only in Roblox", 342, () => cfg.RobloxOnly, v => cfg.RobloxOnly = v);
        Put(c, Txt("Never clicks in Discord, your browser or anywhere else.", 9, false), 16, 363);
        c = CardAt(p, "Live", "Clicks in the last second", 490, 84, 266, 396);
        liveCps = Txt("0", 26, true); Put(c, liveCps, 10, 60);
        bars = new Canvas { Bounds = new Rectangle(16, 130, 238, 34) }; c.Controls.Add(bars);
        bars.Paint += (s, e) => { int n; lock (clicks) n = clicks.Count; for (int i = 0; i < 30; i++) Ui.Round(e.Graphics, i < n ? new Rectangle(i * 8, 2, 5, 30) : new Rectangle(i * 8, 26, 5, 6), 2, i < n ? Ui.Accent : Card.Edge); };
        m1Chip = new Chip("", 104, 26); Put(c, m1Chip, 16, 182); m2Chip = new Chip("", 104, 26); Put(c, m2Chip, 128, 182);

        p = Page("Key display", "Shows your clicks on screen, nice for recording.", 270);
        Put(p, Btn("Move / lock (F8)", ToggleLock, 160, false), 596, 14);
        c = CardAt(p, "Preview", "Click to see the pressed look", 0, 84, 306, 412);
        keyPreview = new Canvas { Bounds = new Rectangle(16, 64, 274, 220) }; c.Controls.Add(keyPreview);
        keyPreview.Paint += (s, e) =>
        {
            Ui.Round(e.Graphics, new Rectangle(0, 0, 273, 219), 8, Color.FromArgb(62, 92, 112)); // sky-like, so dark keys stay visible
            var size = KeysSize(); float fit = Math.Min(1, Math.Min(254f / size.Width, 200f / size.Height));
            e.Graphics.TranslateTransform((274 - size.Width * fit) / 2, (220 - size.Height * fit) / 2);
            e.Graphics.ScaleTransform(fit, fit);
            e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            PaintKeys(e.Graphics);
        };
        Switch_(c, "Show on screen", 308, () => cfg.Keys, v => cfg.Keys = v);
        Switch_(c, "Use colors on timers too", 350, () => cfg.StyleTimers, v => cfg.StyleTimers = v);

        var style = CardAt(p, "Style", "", 322, 84, 434, 412);
        Put(style, Txt("Presets", 9, false), 16, 36);
        string[] looks = { "Crimson", "Mono", "Ice", "Lime", "Violet", "Gold" };
        int[][] tones = { // key, pressed, text, pressed text, border
            new[] { 0x0C0C10, 0xFF2D55, 0xFF2D55, 0xFFFFFF, 0x5A1426 }, new[] { 0x101012, 0xF2F2F2, 0xF2F2F2, 0x101012, 0x4A4A50 },
            new[] { 0x08141C, 0x38B6FF, 0x38B6FF, 0x04121C, 0x164A68 }, new[] { 0x0C140A, 0x7CE04A, 0x7CE04A, 0x0A1406, 0x2E5A1C },
            new[] { 0x100C18, 0xA594F9, 0xC4A1FF, 0x120C20, 0x4A3A80 }, new[] { 0x141006, 0xFFC83D, 0xFFC83D, 0x1A1304, 0x66500F } };
        for (int i = 0; i < looks.Length; i++)
        {
            var t = tones[i];
            var b = new StyleButton { Text = looks[i], First = () => t[1], Second = () => t[4], Size = new Size(94, 28) };
            b.Click += (s, e) => { cfg.KeyColor = t[0]; cfg.PressedColor = t[1]; cfg.TextColor = t[2]; cfg.PressedText = t[3]; cfg.BorderColor = t[4]; style.Invalidate(true); keyPreview.Invalidate(); };
            Put(style, b, 16 + i % 4 * 102, 56 + i / 4 * 34);
        }
        Put(style, Txt("Colors", 9, false), 16, 123);
        Swatch(style, "Key", 0, () => cfg.KeyColor, v => cfg.KeyColor = v); Swatch(style, "Pressed", 1, () => cfg.PressedColor, v => cfg.PressedColor = v);
        Swatch(style, "Text", 2, () => cfg.TextColor, v => cfg.TextColor = v); Swatch(style, "Pressed text", 3, () => cfg.PressedText, v => cfg.PressedText = v);
        Swatch(style, "Border", 4, () => cfg.BorderColor, v => cfg.BorderColor = v);
        Pixels(style, "Size", 262, 30, 140, () => cfg.KeySize, v => cfg.KeySize = v);
        Pixels(style, "Roundness", 310, 0, 40, () => cfg.KeyRound, v => cfg.KeyRound = v);
        Pixels(style, "Spacing", 358, 0, 30, () => cfg.KeySpacing, v => cfg.KeySpacing = v);

        p = Page("Timer overlay", "Your cooldowns, wherever you want them.", 304);
        Put(p, Btn("Move / lock (F8)", ToggleLock, 160, false), 596, 14);
        c = CardAt(p, "Appearance", "", 0, 84, 756, 296);
        Switch_(c, "Show on screen", 56, () => cfg.Timers, v => cfg.Timers = v);
        Slide(c, "Background opacity %", 102, 0, 100, () => cfg.BackOpacity, v => cfg.BackOpacity = v);
        Slide(c, "Overall opacity %", 148, 20, 100, () => cfg.Opacity, v => { cfg.Opacity = v; timers.Fade = keys.Fade = v / 100.0; });
        Slide(c, "Size %", 194, 60, 250, () => cfg.Scale, v => cfg.Scale = v);
        Slide(c, "Roundness", 240, 0, 24, () => cfg.TimerRound, v => cfg.TimerRound = v);

        p = Page("Profiles", "One for each character or game, with its own moves, area, style and settings.", 338);
        Put(p, new Chip("Shift+F7  next profile", 160, 30), 432, 17);
        Put(p, Btn("New profile", () => { var n = AskName("New profile", ""); if (n != null) Try(() => NewProfile(n)); }, 148, true), 608, 14);
        profileList = new Backdrop { Bounds = new Rectangle(0, 84, 760, 410), AutoScroll = true }; p.Controls.Add(profileList);
        profileButton = new ProfileButton { Bounds = new Rectangle(10, 504, 180, 38) };
        profileButton.Click += (s, e) => ProfileMenu();
        side.Controls.Add(profileButton);

        p = Page("Settings", "Hotkeys, updates and Windows search.", 372);
        c = CardAt(p, "Hotkeys", "", 0, 84, 370, 240);
        string[] hints = { "Right Shift", "Open or hide this window", "F6", "Auto clicker on or off", "F7", "Start or stop watching", "F8", "Move or lock the overlays", "Shift+F7", "Next profile" };
        for (int i = 0; i < 5; i++) { Put(c, new Chip(hints[i * 2], 84, 26), 16, 50 + i * 36); Put(c, Txt(hints[i * 2 + 1], 10, false), 112, 53 + i * 36); }
        c = CardAt(p, "Updates", "You have version " + Updater.Current, 386, 84, 370, 240);
        updateText = new Label { Text = "Your profiles and settings are kept when you update.", ForeColor = Color.Gray, Font = new Font("Segoe UI", 9), Bounds = new Rectangle(14, 64, 340, 40) }; c.Controls.Add(updateText);
        updateButton = Btn("Check for updates", UpdateClick, 190, false); Put(c, updateButton, 16, 112);
        c.Controls.Add(new Label { Text = "The app collects nothing about you. It only goes online to check GitHub for a new version.", ForeColor = Color.Gray, Font = new Font("Segoe UI", 9), Bounds = new Rectangle(14, 178, 340, 44) });
        c = CardAt(p, "Windows", "", 0, 340, 756, 104);
        searchBox = Switch_(c, "Show in Windows search", 44, () => StartMenu.On, SetSearch);
        Put(c, Txt("Press the Windows key and type Cooldown Caller to open the app.", 9, false), 17, 68);
        ListProfiles();
        ShowPage(0);

        status.Text = cfg.Area.IsEmpty ? "First: draw a box around your cooldown list." : "Area saved. Press Start watching.";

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
        DoubleBuffered = true;
        Shown += (s, e) => Application.AddMessageFilter(this);
        Shown += (s, e) => { try { StartMenu.Repair(); } catch (Exception) { } }; // only a shortcut, never worth stopping for
        Shown += (s, e) => { new Thread(Updater.CleanUp) { IsBackground = true }.Start(); CheckUpdate(false); };
        var save = new System.Windows.Forms.Timer { Interval = 1000 };
        save.Tick += (s, e) => SaveSettings(); // only touches the disk when something changed
        save.Start();
        Shown += (s, e) => new Thread(() => { while (!closing) if (Program.ShowMe.WaitOne(1000) && !closing) try { BeginInvoke((Action)ShowWindow_); } catch (InvalidOperationException) { } }) { IsBackground = true }.Start();
        FormClosing += (s, e) => { Unhook(); SaveSettings(); };
    }

    readonly List<Panel> pages = new List<Panel>();
    readonly List<NavItem> tabs = new List<NavItem>();
    Panel side, bars; PictureBox preview;
    Label sideState, crumb, live, testText, areaSize, areaPos, liveCps; Chip setChip, m1Chip, m2Chip;
    volatile bool testing;

    static Label Txt(string text, float size, bool bright) { return new Label { Text = text, AutoSize = true, ForeColor = bright ? Color.White : Color.Gray, Font = new Font(bright && size > 9 ? "Segoe UI Semibold" : "Segoe UI", size) }; }
    static void Put(Control parent, Control c, int x, int y)
    {
        c.Location = new Point(x, y);
        if (c is Label && (parent is Backdrop || parent is Form)) c.BackColor = Color.Transparent; // lets the grid through
        parent.Controls.Add(c);
    }
    Panel Page(string title, string sub, int navY)
    {
        int n = pages.Count;
        var page = new Backdrop { Bounds = new Rectangle(224, 48, 760, 506), BackColor = Grid.Back };
        Put(page, Txt(title, 16, true), -4, 8); Put(page, Txt(sub, 9, false), -1, 42);
        Controls.Add(page); pages.Add(page);
        var tab = new NavItem { Text = title, Bounds = new Rectangle(10, navY, 180, 32) };
        tab.Click += (s, e) => ShowPage(n);
        side.Controls.Add(tab); tabs.Add(tab);
        return page;
    }
    static Card CardAt(Control page, string title, string sub, int x, int y, int w, int h)
    {
        var c = new Card { Bounds = new Rectangle(x, y, w, h) };
        Put(c, Txt(title, 10, true), 16, 14); if (sub != "") Put(c, Txt(sub, 9, false), 17, 36);
        page.Controls.Add(c);
        return c;
    }
    public void ShowPage(int n)
    {
        for (int i = 0; i < pages.Count; i++) { pages[i].Visible = i == n; tabs[i].Selected = i == n; tabs[i].Invalidate(); }
        crumb.Text = "Cooldown Caller  /  " + tabs[n].Text;
        page = n; if (Rail.Bottom == 0) { Rail.Top = tabs[n].Top; Rail.Bottom = tabs[n].Bottom; }
        WakeSide();
    }
    static RoundButton Btn(string text, Action act, int width, bool main)
    {
        var b = new RoundButton { Text = text, Size = new Size(width, 36), BackColor = main ? Ui.Accent : Card.Edge, ForeColor = main ? Color.Black : Color.White };
        b.Click += (s, e) => act();
        return b;
    }
    // Keeps a slider in step with its setting. shown is told the value whenever it is set from the outside.
    Slider Follow(Func<int> get, Action<int> shown, Slider slider)
    {
        Action set = () => { slider.Value = Math.Max(slider.Min, Math.Min(slider.Max, get())); if (shown != null) shown(slider.Value); slider.Invalidate(); };
        refresh.Add(set); set();
        return slider;
    }
    CheckBox Switch_(Control parent, string text, int y, Func<bool> get, Action<bool> set)
    {
        if (text != null) Put(parent, Txt(text, 10, true), 16, y);
        var c = new Switch { Checked = get(), Size = new Size(44, 24), AccessibleName = text ?? "Auto clicker" };
        c.CheckedChanged += (s, e) => set(c.Checked);
        refresh.Add(() => c.Checked = get());
        Put(parent, c, parent.Width - (text == null ? 48 : 62), text == null ? 22 : y - 1);
        return c;
    }
    void Slide(Control parent, string text, int y, int min, int max, Func<int> get, Action<int> set)
    {
        Put(parent, Txt(text, 10, true), 16, y);
        parent.Controls.Add(Follow(get, null, new Slider { Min = min, Max = max, Changed = set, Bounds = new Rectangle(parent.Width - 378, y - 5, 360, 30), AccessibleName = text }));
    }
    Canvas keyPreview; bool previewDown, previewRight;
    void Swatch(Control parent, string name, int slot, Func<int> get, Action<int> set)
    {
        var b = new StyleButton { Text = name, First = get, Size = new Size(198, 32) };
        b.Click += (s, e) =>
        {
            using (var d = new ColorDialog { FullOpen = true, Color = Ui.Rgb(get()) })
                if (d.ShowDialog(this) == DialogResult.OK) { set(d.Color.ToArgb() & 0xFFFFFF); b.Invalidate(); keyPreview.Invalidate(); }
        };
        Put(parent, b, 16 + slot % 2 * 204, 144 + slot / 2 * 37);
    }
    void Pixels(Control parent, string text, int y, int min, int max, Func<int> get, Action<int> set)
    {
        Put(parent, Txt(text, 9.5f, true), 16, y);
        var label = new Label { ForeColor = Color.Silver, Font = new Font("Segoe UI", 9), TextAlign = ContentAlignment.MiddleRight, Bounds = new Rectangle(338, y, 80, 20) };
        parent.Controls.Add(label);
        parent.Controls.Add(Follow(get, v => label.Text = v + " px", new Slider { Pad = 16, Min = min, Max = max, Bounds = new Rectangle(8, y + 20, 418, 24), AccessibleName = text, Changed = v => { set(v); label.Text = v + " px"; keyPreview.Invalidate(); } }));
    }
    static Label Tile(Control parent, string title, int x)
    {
        var t = new Card { Bounds = new Rectangle(x, 298, 138, 56) }; parent.Controls.Add(t);
        var value = Txt("", 10, true);
        Put(t, Txt(title, 8, false), 10, 7); Put(t, value, 9, 26);
        return value;
    }
    void Segments(Control parent, int y, string[] names, Func<int> get, Action<int> set)
    {
        var frame = new Card { Bounds = new Rectangle(16, y, 442, 36) }; parent.Controls.Add(frame);
        var all = new List<RoundButton>(); int w = 434 / names.Length;
        Action<int> pick = n => { for (int i = 0; i < all.Count; i++) { all[i].BackColor = i == n ? Ui.Accent : Card.Fill; all[i].ForeColor = i == n ? Color.Black : Color.Silver; } };
        for (int i = 0; i < names.Length; i++)
        {
            int n = i;
            var b = Btn(names[i], () => { pick(n); set(n); }, w - 2, false); b.Height = 28;
            all.Add(b); Put(frame, b, 4 + i * w, 4);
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
            updateButton.Text = "Update to " + latest; updateButton.BackColor = Ui.Accent; updateButton.ForeColor = Color.Black;
            updateText.Text = "Version " + latest + " is ready. The app restarts itself when it's done.";
            status.Text = "Update available: version " + latest + ". Open Settings to install it.";
            Badge(8, "New");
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
    Panel profileList; ProfileButton profileButton; List<string> profileNames = new List<string>();
    void ListProfiles()
    {
        profileNames = Profiles.All();
        profileButton.Text = Profiles.Active; profileButton.AccessibleName = "Profile " + Profiles.Active;
        profileList.SuspendLayout();
        while (profileList.Controls.Count > 0) profileList.Controls[0].Dispose();
        for (int i = 0; i < profileNames.Count; i++)
        {
            var name = profileNames[i]; bool active = name == Profiles.Active;
            var row = new Card { Bounds = new Rectangle(0, i * 58, 736, 50) }; profileList.Controls.Add(row);
            var title = Txt(name, 10.5f, true); title.UseMnemonic = false; Put(row, title, 16, 14);
            if (active) Put(row, new Chip("Active", 84, 30) { ForeColor = Ui.Accent, Fill = Ui.Tint }, 440, 10);
            else Put(row, Small("Use", () => UseProfile(name), true), 440, 10);
            Put(row, Small("Rename", () => { var n = AskName("Rename " + name, name); if (n != null && n != name) Try(() => Profiles.Rename(name, n)); }, false), 536, 10);
            var delete = Small("Delete", () =>
            {
                if (MessageBox.Show(this, "Delete the profile \"" + name + "\" with its moves and settings? This can't be undone.", "Delete profile", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes) Try(() => Profiles.Delete(name));
            }, false);
            if (!active) Put(row, delete, 632, 10);
        }
        profileList.ResumeLayout();
    }
    ContextMenuStrip profileMenu;
    void ProfileMenu()
    {
        BuildProfileMenu();
        profileButton.Open = true; profileButton.Invalidate();
        profileMenu.Show(profileButton, new Point(0, -4), ToolStripDropDownDirection.AboveRight);
    }
    void BuildProfileMenu()
    {
        if (profileMenu != null) profileMenu.Dispose();
        profileMenu = new ContextMenuStrip { Renderer = new DarkMenu(), ShowImageMargin = false, Font = Font, ForeColor = Color.White, MinimumSize = new Size(180, 0), Padding = new Padding(0, 4, 0, 4) };
        Action<string, Color, Action> add = (text, color, act) =>
        {
            var item = new ToolStripMenuItem(text.Replace("&", "&&")) { ForeColor = color, AutoSize = false, Size = new Size(178, 32), TextAlign = ContentAlignment.MiddleLeft };
            item.Click += (s, e) => act();
            profileMenu.Items.Add(item);
        };
        foreach (var n in profileNames) { var name = n; add(name, name == Profiles.Active ? Ui.Accent : Color.White, () => UseProfile(name)); }
        profileMenu.Items.Add(new ToolStripSeparator());
        add("Manage profiles", Color.Silver, () => ShowPage(7));
        profileMenu.Closed += (s, e) => { profileButton.Open = false; profileButton.Invalidate(); };
    }
    public void DrawMenu(Bitmap b) { BuildProfileMenu(); profileMenu.CreateControl(); profileMenu.PerformLayout(); profileMenu.Size = profileMenu.PreferredSize; profileMenu.DrawToBitmap(b, new Rectangle(14, 360, profileMenu.Width, profileMenu.Height)); }
    static RoundButton Small(string text, Action act, bool main) { var b = Btn(text, act, 84, main); b.Height = 30; return b; }

    // Runs a profile change, shows what went wrong if it fails, and redraws the list once the click is over.
    CheckBox searchBox;
    void SetSearch(bool on)
    {
        if (on == StartMenu.On) return;
        try { StartMenu.Set(on); status.Text = on ? "Added. It can take a moment to show up in Windows search." : "Removed from Windows search."; }
        catch (Exception ex) { status.Text = "That didn't work: " + ex.GetBaseException().Message; searchBox.Checked = StartMenu.On; }
    }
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
        SaveSettings();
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
            SaveSettings();
            Profiles.Use(name);
            clickerBox.Checked = false; // never carry a running auto clicker into another setup
            cfg = Profiles.Load();
            timers.Location = cfg.TimerPos; keys.Location = cfg.KeyPos; timers.Fade = keys.Fade = cfg.Opacity / 100.0;
            lock (moves) tracker.Clear();
            LoadNames(); ListMoves();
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
        using (var f = new Form { Text = title, ClientSize = new Size(340, 112), BackColor = Back, ForeColor = Color.White, Font = Font, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false, StartPosition = FormStartPosition.CenterParent })
        {
            var t = new TextBox { Text = start, MaxLength = 24, Bounds = new Rectangle(16, 18, 308, 28), BackColor = Card.Edge, ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle, AccessibleName = "Profile name" };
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
            f.searchBox.Checked = true;
            if (!StartMenu.On || StartMenu.Target() != Application.ExecutablePath) return "the Start menu shortcut is wrong: " + f.status.Text;
            f.searchBox.Checked = false; if (StartMenu.On) return "the Start menu shortcut was not removed";
            if (f.cfg.Cps != 17 || f.knownNames.Length != 2) return "old settings were not taken over";
            f.NewProfile("Fire");
            if (Profiles.Active != "Fire" || f.cfg.Cps != 17) return "new profile is not a copy";
            f.cfg.Cps = 25; f.cfg.Voice = false; f.cfg.Toggle = true; f.timers.Location = new Point(300, 310); f.moveBox.Text = "Fireball"; f.AddMove(); f.AddMove(); f.RemoveMove("Water Wave"); f.clickerBox.Checked = true;
            f.UseProfile("Main");
            if (f.clickerOn) return "auto clicker stayed on";
            if (f.cfg.Cps != 17 || f.SliderValue("Clicks per second") != 17 || f.cfg.Toggle || f.timers.Location != new Point(70, 80) || f.knownNames.Length != 2) return "Main was changed by Fire";
            f.UseProfile("Fire");
            if (f.cfg.Cps != 25 || f.SliderValue("Clicks per second") != 25 || !f.cfg.Toggle || f.timers.Location != new Point(300, 310) || string.Join(",", f.knownNames) != "Water Dragon,Fireball") return "Fire was not restored";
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
        foreach (var page in pages) foreach (Control card in page.Controls) foreach (Control c in card.Controls) if (c is Slider && c.AccessibleName == name) return ((Slider)c).Value;
        return -1;
    }
    public static void UseTestFolder()
    {
        var home = Path.Combine(Path.GetTempPath(), "cooldowncaller-test-" + Process.GetCurrentProcess().Id + "-" + DateTime.UtcNow.Ticks);
        Directory.CreateDirectory(home);
        File.WriteAllText(Path.Combine(home, "settings.txt"), "Cps=17\r\nVoice=False\r\nTimerPos=70,80\r\nArea=1464,838,455,241");
        File.WriteAllText(Path.Combine(home, "moves.txt"), "Water Dragon\r\nWater Wave");
        Profiles.Root = Path.Combine(home, "profiles"); StartMenu.Folder = home;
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

    void MakeIcon()
    {
        using (var b = new Bitmap(32, 32))
        {
            using (var g = Graphics.FromImage(b)) { g.Clear(Ui.Accent); using (var f = new Font("Segoe UI Semibold", 16)) TextRenderer.DrawText(g, "C", f, new Rectangle(0, 0, 33, 32), Ui.OnAccent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter); }
            var old = iconHandle; iconHandle = b.GetHicon(); Icon = Icon.FromHandle(iconHandle);
            if (old != IntPtr.Zero) Native.DestroyIcon(old);
        }
    }
    IntPtr iconHandle;
    // Gives the whole window the colors of the style in use.
    void ApplyTheme()
    {
        var from = new[] { Ui.Accent, Ui.Tint, Ui.Side, Ui.Line, Card.Fill, Card.Edge, Grid.Back };
        Ui.SetTheme(cfg.PressedColor);
        Recolor(this, from, new[] { Ui.Accent, Ui.Tint, Ui.Side, Ui.Line, Card.Fill, Card.Edge, Grid.Back });
        MakeIcon(); Invalidate(true);
    }
    static void Recolor(Control c, Color[] from, Color[] to)
    {
        int n = Array.IndexOf(from, c.BackColor); if (n >= 0) c.BackColor = to[n];
        n = Array.IndexOf(from, c.ForeColor); if (n >= 0) c.ForeColor = to[n];
        var chip = c as Chip; if (chip != null && (n = Array.IndexOf(from, chip.Fill)) >= 0) chip.Fill = to[n];
        foreach (Control child in c.Controls) Recolor(child, from, to);
    }

    Backdrop board; string boardStamp;
    // Every cooldown is a bar that empties as the move comes back.
    void PaintBoard(Graphics g)
    {
        var list = Running();
        using (var f = new Font("Segoe UI Semibold", 12))
        {
            for (int i = 0; i < list.Count && i < 7; i++)
            {
                var m = list[i]; double left = Math.Max(0, (m.End - DateTime.UtcNow).TotalSeconds);
                int y = i * 56;
                Ui.Round(g, new Rectangle(0, y, 755, 48), 8, Card.Fill);
                Ui.Round(g, new Rectangle(0, y, Math.Max(16, (int)(755 * Math.Min(1, left / m.Total))), 48), 8, Ui.Tint);
                var color = left <= cfg.Warn ? Ui.Accent : Color.White;
                TextRenderer.DrawText(g, m.Name, f, new Rectangle(14, y, 580, 48), color, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, left.ToString("0.0") + "s", f, new Rectangle(630, y, 112, 48), color, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            }
            if (list.Count == 0) TextRenderer.DrawText(g, cfg.Area.IsEmpty ? "Set your cooldown area first" : watching ? "Nothing on cooldown" : "Press F7, then use a move", Font, board.ClientRectangle, Color.Gray, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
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
    public void SettleSide() { for (int i = 0; i < 200 && StepSide(false, Point.Empty); i++) { } }
    public void TryStyle(int rgb) { cfg.PressedColor = cfg.TextColor = rgb; }
    public void SideCost()
    {
        using (var b = new Bitmap(200, 600))
        {
            var sw = Stopwatch.StartNew(); for (int i = 0; i < 100; i++) tabs[0].DrawToBitmap(b, tabs[0].Bounds);
            Console.WriteLine("one sidebar row: " + sw.ElapsedMilliseconds / 100.0 + " ms");
            sw.Restart(); for (int i = 0; i < 20; i++) { cfg.PressedColor = i; ApplyTheme(); }
            Console.WriteLine("style change: " + sw.ElapsedMilliseconds / 20.0 + " ms");
        }
    }
    public void ShowSample()
    {
        var now = DateTime.UtcNow;
        SaveMoves(new[] { "Kunai Throw", "Kunai Spin", "Lightning Ripple", "Water Dragon", "Water Wave", "Fireball", "Thrusting Fireball", "Crow Illusion", "Twin Flame Dragons" });
        lock (moves) { moves["a"] = new Move { Name = "Water Dragon", Total = 9, End = now.AddSeconds(6.4), Seen = 2, Order = 1 }; moves["b"] = new Move { Name = "Fireball", Total = 5, End = now.AddSeconds(1.9), Seen = 2, Order = 2 }; }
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
    int page, readsShown; volatile int reads;
    System.Windows.Forms.Timer glide;
    // Runs only while something in the sidebar is moving. Behind a game it slows down to ten steps a second.
    void WakeSide()
    {
        if (glide == null)
        {
            glide = new System.Windows.Forms.Timer();
            glide.Tick += (s, e) => { var p = side.PointToClient(Cursor.Position); if (!StepSide(ActiveForm == this && side.ClientRectangle.Contains(p), p)) glide.Stop(); };
        }
        if (glide.Enabled) return;
        glide.Interval = ActiveForm == this ? 15 : 100; glide.Start();
    }
    void Pulse(int row, float strength) { tabs[row].Flash = strength; tabs[row].Invalidate(); WakeSide(); }
    void Fill(int row, double part) { int level = (int)(180 * Math.Max(0, Math.Min(1, part))); if (tabs[row].Level != level) { tabs[row].Level = level; tabs[row].Invalidate(); } }
    static bool Ease(ref float value, float to, float speed)
    {
        if (value == to) return false;
        value += (to - value) * speed; if (Math.Abs(to - value) < 0.02f) value = to;
        return true;
    }
    // One frame. Returns whether anything is still moving.
    public bool StepSide(bool inside, Point mouse)
    {
        float top = tabs[page].Top, bottom = tabs[page].Bottom; bool down = top > Rail.Top;
        // The front edge moves faster than the back edge, so the highlight stretches on its way.
        bool slid = Ease(ref Rail.Top, top, down ? 0.2f : 0.4f) | Ease(ref Rail.Bottom, bottom, down ? 0.4f : 0.2f), moving = false;
        NavItem under = null;
        foreach (var t in tabs) if (inside && t.Bounds.Contains(mouse)) under = t;
        if (under != null && Rail.Hover < 0.05f) Rail.HoverY = under.Top;
        if (under != null) slid |= Ease(ref Rail.HoverY, under.Top, 0.35f);
        slid |= Ease(ref Rail.Hover, under != null ? 1 : 0, 0.25f);
        foreach (var t in tabs)
        {
            float near = inside ? Math.Max(0, 1 - Math.Abs(mouse.Y - t.Top - t.Height / 2) / 75f) : 0;
            float n = t.Near, flash = t.Flash;
            bool changed = Ease(ref n, near, 0.3f) | Ease(ref flash, 0, glide != null && glide.Interval > 50 ? 0.5f : 0.09f);
            t.Near = n; t.Flash = flash;
            if (changed || slid) t.Invalidate();
            moving |= changed;
        }
        if (slid) side.Invalidate(new Rectangle(0, tabs[0].Top, side.Width, tabs[tabs.Count - 1].Bottom - tabs[0].Top));
        return moving || slid;
    }
    void Badge(int i, string text) { if (tabs[i].Badge != text) { tabs[i].Badge = text; tabs[i].Invalidate(); } }
    public void RefreshLive()
    {
        if (Ui.Theme != cfg.PressedColor) ApplyTheme();
        live.Text = watching ? "\u25CF  Watching" : "\u25CF  Paused"; live.ForeColor = watching ? Color.MediumAquamarine : Color.Orange;
        sideState.Text = watching ? "Watching" : "Paused"; sideState.ForeColor = live.ForeColor;
        Badge(1, cfg.Area.IsEmpty ? "" : "Set"); Badge(2, cfg.Voice ? "On" : "Off"); Badge(3, knownNames.Length.ToString());
        Badge(7, profileNames.Count.ToString());
        
        int cps; lock (clicks) cps = clicks.Count;
        // The rows follow the game: the next move coming back, your clicks, the keys you hold and each reading.
        var list = Running(); double next = 0, soonest = double.MaxValue;
        foreach (var m in list) { double left = (m.End - DateTime.UtcNow).TotalSeconds; if (left < soonest) { soonest = left; next = left / m.Total; } }
        Badge(0, list.Count == 0 ? "" : list.Count.ToString()); Fill(0, next);
        Badge(4, !clickerOn ? "Off" : cps > 0 ? cps.ToString() : "On"); Fill(4, clickerOn ? cps / 30.0 : 0);
        Badge(5, !cfg.Keys ? "Off" : down ? "M1" : rightDown ? "M2" : "On");
        if (reads != readsShown) { readsShown = reads; if (ActiveForm == this) Pulse(1, 0.35f); }
        Badge(6, cfg.Timers ? "On" : "Off");
        if (board.Visible)
        {
            var stamp = new System.Text.StringBuilder(watching + "|" + cfg.Area.IsEmpty + "|" + cfg.Warn);
            foreach (var m in Running()) stamp.Append(m.Name).Append((m.End - DateTime.UtcNow).TotalSeconds.ToString("0.0"));
            if (boardStamp != stamp.ToString()) { boardStamp = stamp.ToString(); board.Invalidate(); }
        }
        areaSize.Text = cfg.Area.IsEmpty ? "Not set" : cfg.Area.Width + " x " + cfg.Area.Height;
        areaPos.Text = cfg.Area.IsEmpty ? "Not set" : cfg.Area.X + ", " + cfg.Area.Y;
        int n; lock (clicks) n = clicks.Count;
        if (liveCps.Text != n.ToString()) { liveCps.Text = n.ToString(); bars.Invalidate(); }
        if (previewDown != down || previewRight != rightDown) { previewDown = down; previewRight = rightDown; keyPreview.Invalidate(); }
        m1Chip.Text = down ? "M1 pressed" : "M1 released"; m2Chip.Text = rightDown ? "M2 pressed" : "M2 released";
        bool set = !cfg.Area.IsEmpty;
        setChip.Text = set ? "Set" : "Not set"; setChip.ForeColor = set ? Ui.Accent : Color.Orange; setChip.Fill = set ? Ui.Tint : Color.FromArgb(58, 44, 24);
    }

    protected override void OnPaintBackground(PaintEventArgs e) { Grid.Draw(e.Graphics, Point.Empty, e.ClipRectangle); }

    // The grid follows the mouse only while it is over this window, so it costs nothing during a game.
    public bool PreFilterMessage(ref Message m) { if (m.Msg == 0x200) MoveGlow(); return false; }
    void MoveGlow()
    {
        var p = PointToClient(Cursor.Position);
        if (Math.Abs(p.X - Grid.Mouse.X) + Math.Abs(p.Y - Grid.Mouse.Y) < 3) return;
        if (Grid.Glow > 0) Grid.Touch(this, Grid.Mouse);
        Grid.Mouse = p; WakeSide();
        Grid.Touch(this, p);
    }
    // Fades the light in when the mouse arrives and out when it leaves.
    void FadeGlow()
    {
        bool over = ClientRectangle.Contains(PointToClient(Cursor.Position)) && ActiveForm == this;
        float next = Math.Max(0, Math.Min(1, Grid.Glow + (over ? 0.25f : -0.15f)));
        if (next == Grid.Glow) return;
        Grid.Glow = next; Grid.Touch(this, Grid.Mouse); WakeSide();
    }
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
        lock (moves) tracker.Clear();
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
        status.Text = "Area saved (" + box.Width + " x " + box.Height + "). Press Start watching.";
    }

    // Timers run on their own clock, so quick reads are only needed while a new or changed cooldown is being confirmed.
    bool Unsettled() { lock (moves) return tracker.Unsettled(); }
    int atEdge;
    // Moves below or above the area are never seen. When a row sits right at its edge, there is probably more behind it.
    public static Rectangle Grow(Rectangle area, List<Rectangle> rows, Rectangle screen)
    {
        if (rows.Count == 0) return area;
        rows.Sort((a, b) => a.Top.CompareTo(b.Top));
        int step = rows[0].Height * 3; // distance from row to row
        for (int i = 1; i < rows.Count; i++) { int d = rows[i].Top - rows[i - 1].Top; if (d > rows[i].Height / 2) step = Math.Min(step, d); }
        int top = area.Top, bottom = area.Bottom, most = Math.Max(area.Height, screen.Height / 2);
        if (rows[0].Top < step * 0.8) top -= step * 2;
        if (area.Height - rows[rows.Count - 1].Bottom < step * 0.8) bottom += step * 2;
        top = Math.Max(top, Math.Min(area.Top, screen.Top)); bottom = Math.Min(bottom, Math.Max(area.Bottom, screen.Bottom));
        return bottom - top > most ? area : Rectangle.FromLTRB(area.Left, top, area.Right, bottom);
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
                DateTime taken; var places = new List<Rectangle>();
                using (var shot = new Bitmap(area.Width, area.Height))
                {
                    using (var g = Graphics.FromImage(shot)) g.CopyFromScreen(area.Location, Point.Empty, area.Size);
                    taken = DateTime.UtcNow; // reading takes a while, so count from the screenshot
                    rows = Reader.Read(shot, places); if (!testing) reads++;
                    if (testing)
                    {
                        testing = false;
                        var copy = new Bitmap(shot); var found = Reader.Tidy(rows, "\n");
                        BeginInvoke((Action)(() => ShowTest(copy, found)));
                    }
                }
                if (watching) lock (moves) tracker.Add(rows, taken, knownNames, cfg.Warn);
                var bigger = watching ? Grow(area, places, Screen.FromRectangle(area).Bounds) : area;
                atEdge = bigger == area ? 0 : atEdge + 1;
                if (atEdge >= 3) // not for a single odd reading
                {
                    atEdge = 0;
                    BeginInvoke((Action)(() => { if (cfg.Area == area) { cfg.Area = bigger; status.Text = "Your list reached the edge of the area, so the area was made bigger."; } }));
                }
                BeginInvoke((Action)(() => seen.Text = rows.Count == 0 ? "Read nothing in the area." : "Read: " + Reader.Tidy(rows, ", ")));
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

    static string Key(string name) { return Tracker.Key(name); }

    TextBox moveBox; Panel moveList;
    void SaveMoves(string[] names)
    {
        File.WriteAllLines(Profiles.MovesFile, names);
        LoadNames(); ListMoves();
        lock (moves) tracker.Clear();
    }
    void AddMove()
    {
        var name = moveBox.Text.Trim();
        if (Key(name).Length == 0) { status.Text = "Type the name of a move first."; return; }
        if (Array.Exists(knownNames, k => Key(k) == Key(name))) { status.Text = name + " is already on the list."; return; }
        Try(() =>
        {
            var names = new List<string>(knownNames); names.Add(name);
            SaveMoves(names.ToArray());
            moveBox.Text = ""; status.Text = "Added " + name + ".";
        });
        moveBox.Focus();
    }
    void RemoveMove(string name)
    {
        Try(() => { SaveMoves(Array.FindAll(knownNames, k => k != name)); status.Text = "Removed " + name + "."; });
    }
    void ListMoves()
    {
        var at = moveList.AutoScrollPosition;
        moveList.SuspendLayout();
        while (moveList.Controls.Count > 0) moveList.Controls[0].Dispose();
        moveList.AutoScrollPosition = Point.Empty;
        for (int i = 0; i < knownNames.Length; i++)
        {
            var name = knownNames[i];
            Put(moveList, Txt(name, 10, true), 2, i * 40 + 7);
            var remove = Btn("Remove", () => BeginInvoke((Action)(() => RemoveMove(name))), 84, false); remove.Height = 30; // after the click, as the button itself goes away
            Put(moveList, remove, 624, i * 40 + 2);
        }
        if (knownNames.Length == 0) Put(moveList, Txt("No moves yet. Add the ones you use.", 10, false), 2, 7);
        moveList.ResumeLayout();
        moveList.AutoScrollPosition = new Point(0, -at.Y);
    }
    string[] knownNames = new string[0];
    void LoadNames()
    {
        knownNames = File.Exists(Profiles.MovesFile) ? Array.FindAll(File.ReadAllLines(Profiles.MovesFile), l => Key(l).Length > 0) : new string[0];
    }
    void Say(string text) { if (cfg.Voice) { voice.SpeakAsync(text); Pulse(2, 1); } }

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
                if (left <= 0) { if (m.Seen >= 2) { Say(m.Name + " ready"); Pulse(0, 1); } tracker.Finish(key, m); }
            }
        }
        lock (clicks) clicks.RemoveAll(t => (now - t).TotalSeconds > 1);

        if (WindowState != FormWindowState.Minimized) { RefreshLive(); FadeGlow(); }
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

    void PaintTimers(Graphics g)
    {
        float k = cfg.Scale / 100f; g.ScaleTransform(k, k); g.TranslateTransform(10, 4);
        using (var font = new Font("Segoe UI", 9, FontStyle.Bold))
        using (var red = new SolidBrush(cfg.StyleTimers ? Ui.Rgb(cfg.TextColor) : Red))
        using (var right = new StringFormat { Alignment = StringAlignment.Far })
        using (var track = new SolidBrush(Color.FromArgb(70, 70, 80)))
        lock (moves)
        {
            int y = 6;
            if (moves.Count == 0) g.DrawString("Timers go here", font, red, 8, y);
            var list = new List<Move>(moves.Values);
            list.Sort((a, b) => a.Order.CompareTo(b.Order)); // rows keep their place
            foreach (var m in list)
            {
                if (m.Seen < 2) continue;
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
        if (args.Length > 0 && args[0] == "--search") { StartMenu.Set(true); return 0; } // same as the switch in Settings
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
            f.ShowSample();
            f.ShowPage(8); Grid.Glow = 1; Grid.Mouse = new Point(620, 460);
            using (var b = new Bitmap(1000, 600)) using (var g = Graphics.FromImage(b))
            {
                Grid.Draw(g, Point.Empty, new Rectangle(0, 0, 10, 10));
                var area = new Rectangle(470, 310, 300, 300); var sw = Stopwatch.StartNew();
                for (int i = 0; i < 100; i++) Grid.Draw(g, Point.Empty, area);
                Console.WriteLine("one grid redraw: " + sw.ElapsedMilliseconds / 100.0 + " ms");
            }
            for (int i = 0; i < 9; i++)
                using (var b = new Bitmap(f.Width, f.Height)) { Grid.Glow = 1; f.ShowPage(i); f.ShowSample(); f.RefreshLive(); f.SettleSide(); Application.DoEvents(); f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height)); if (i == 7) f.DrawMenu(b); b.Save("shot" + i + ".png"); }
            int[] styles = { 0xFF2D55, 0xF2F2F2, 0x7CE04A, 0x101060 };
            for (int i = 0; i < 4; i++)
                using (var b = new Bitmap(f.Width, f.Height))
                {
                    f.TryStyle(styles[i]); f.ShowPage(i == 1 ? 6 : i == 3 ? 5 : 0); f.ShowSample(); f.RefreshLive(); f.SettleSide();
                    if (i == 2) f.ShowPage(6);
                    if (i > 0) for (int n = 0; n < (i == 2 ? 3 : 12); n++) f.StepSide(true, new Point(90, 160));
                    f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height)); b.Save("shot" + (9 + i) + ".png");
                }
            f.SideCost();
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

    static string TestReading()
    {
        // Times as they really come back from the text recognition.
        var lines = new[] { "Kunai Throw 4. Is|4.1", "Thrusting Fireball 2.7$|2.7", "Fireball o.6s|0.6", "Kunai Throw L5.Gs|15.6", "Crow Illusion 22,9 s|22.9", "Fireball 2.ss|2.5", "Water Dragon 12s|12" };
        foreach (var l in lines)
        {
            string name; double sec; var p = l.Split('|');
            if (!Reader.Parse(p[0], out name, out sec) || Math.Abs(sec - double.Parse(p[1], CultureInfo.InvariantCulture)) > 0.01) return p[0] + " became " + sec;
        }
        // Half a second between readings. Each line: the readings, then the seconds that should be left after the last one.
        var runs = new[] {
            "45s 4.0s 3.5s 3.0s|3.0", "9.5s 9.0s 3.5s 8.0s|8.0", "8.7s 82s 7.7s 72s|7.2", "87s 82s 77s 72s|7.2", // a missed point or a wrong digit
            "12s 12s 11s 11s 10s|10.3", // a game that only shows whole seconds
            "5.0s 4.5s 4.0s 20.0s 19.5s 19.0s|19.0" }; // used again before it ran out
        foreach (var run in runs)
        {
            var p = run.Split('|'); var t = new Tracker(); var now = new DateTime(2026, 1, 1); var known = new string[0];
            foreach (var r in p[0].Split(' ')) { now = now.AddSeconds(0.5); t.Add(new List<string> { "Water Dragon " + r }, now, known, 2); }
            if (t.Moves.Count != 1) return run + " gave " + t.Moves.Count + " timers";
            foreach (var m in t.Moves.Values) { double left = (m.End - now).TotalSeconds; if (m.Seen < 2 || Math.Abs(left - double.Parse(p[1], CultureInfo.InvariantCulture)) > 0.7) return run + " gave " + left; }
        }
        var once = new Tracker(); once.Add(new List<string> { "Water Dragon 45s" }, DateTime.UtcNow, new string[0], 2);
        foreach (var m in once.Moves.Values) if (m.Seen >= 2) return "one reading was believed";

        // Two moves next to each other, names that differ by a number, and a short time far from its name.
        using (var b = new Bitmap(455, 120))
        {
            using (var g = Graphics.FromImage(b))
            using (var f = new Font("Segoe UI", 15, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                g.Clear(Color.FromArgb(40, 60, 50)); g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                string[] text = { "Skill 1", "8.4s", "Skill 2", "3.6s", "Skill 3", "12.7s", "Fireball", "7s" };
                for (int i = 0; i < 8; i++) g.DrawString(text[i], f, Brushes.White, i < 4 ? 10 + i * 110 : 10 + i % 2 * 380, i < 4 ? 14 : 14 + (i / 2 - 1) * 34);
            }
            var two = new Tracker(); var start = new DateTime(2026, 1, 1); var lines2 = Reader.Read(b);
            two.Add(lines2, start, new string[0], 2); two.Add(lines2, start.AddSeconds(0.1), new string[0], 2);
            int sure = 0; foreach (var m in two.Moves.Values) if (m.Seen >= 2) sure++;
            if (sure != 4) return "a full list gave " + sure + " of 4: " + string.Join(", ", lines2.ToArray());
        }
        var screen = new Rectangle(0, 0, 1920, 1080); var box = new Rectangle(1400, 700, 400, 100);
        if (MainForm.Grow(box, new List<Rectangle> { new Rectangle(5, 35, 90, 14), new Rectangle(5, 65, 90, 14) }, screen).Height <= 100) return "a list at the edge did not grow the area";
        if (MainForm.Grow(new Rectangle(1400, 700, 400, 200), new List<Rectangle> { new Rectangle(5, 70, 90, 14), new Rectangle(5, 100, 90, 14) }, screen).Height != 200) return "the area grew for no reason";
        if (!screen.Contains(MainForm.Grow(new Rectangle(1464, 838, 455, 241), new List<Rectangle> { new Rectangle(5, 2, 90, 14), new Rectangle(5, 220, 90, 14) }, screen))) return "the area grew off the screen";

        // White outlined text right over a busy, bright background that keeps changing, as in many games.
        var chance = new Random(7); var fight = new Tracker(); var time = new DateTime(2026, 1, 1);
        for (int round = 0; round < 8; round++, time = time.AddSeconds(0.5))
            using (var b = new Bitmap(360, 120))
            {
                using (var g = Graphics.FromImage(b))
                using (var f = new Font("Arial", 17, FontStyle.Bold, GraphicsUnit.Pixel))
                {
                    g.Clear(Color.FromArgb(176, 146, 62));
                    for (int i = 0; i < 500; i++) using (var pen = new Pen(Color.FromArgb(120 + chance.Next(80), 100 + chance.Next(60), 30 + chance.Next(60)), 2)) { int x = chance.Next(360), y = chance.Next(120); g.DrawLine(pen, x, y, x + 24, y + 7); }
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                    string[] text = { "Water Dragon", (8.4 - round * 0.5).ToString("0.0", CultureInfo.InvariantCulture) + "s", "Kunai Throw", (18.1 - round * 0.5).ToString("0.0", CultureInfo.InvariantCulture) + "s" };
                    for (int i = 0; i < 4; i++)
                    {
                        int x = i % 2 == 0 ? 20 : 220, y = 20 + i / 2 * 40;
                        for (int n = 0; n < 9; n++) g.DrawString(text[i], f, Brushes.Black, x + n % 3 - 1, y + n / 3 - 1);
                        g.DrawString(text[i], f, Brushes.White, x, y);
                    }
                }
                fight.Add(Reader.Read(b), time, new string[0], 2);
            }
        var shown = new List<string>();
        foreach (var m in fight.Moves.Values) if (m.Seen >= 2) shown.Add(m.Name + " " + (m.End - new DateTime(2026, 1, 1)).TotalSeconds.ToString("0", CultureInfo.InvariantCulture));
        shown.Sort();
        if (string.Join(", ", shown.ToArray()) != "Kunai Throw 18, Water Dragon 8") return "busy background gave: " + string.Join(", ", shown.ToArray());
        return null;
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
            var bad = TestReading();
            File.AppendAllText(Path.Combine(Application.StartupPath, "selftest.txt"), "\r\nreading: " + (bad ?? "ok"));
            if (bad != null) return 4;
            var wrong = MainForm.TestProfiles();
            File.AppendAllText(Path.Combine(Application.StartupPath, "selftest.txt"), "\r\nprofiles: " + (wrong ?? "ok"));
            if (wrong != null) return 3;
            return good == 2 ? 0 : 1;
        }
    }
}
