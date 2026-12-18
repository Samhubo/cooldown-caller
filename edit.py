s=open('CooldownCaller.cs',encoding='utf-8',newline='').read().replace('\r\n','\n')
def rep(a,b,n=1):
    global s
    assert s.count(a)==n,(a,s.count(a))
    s=s.replace(a,b)
def cut(a,b,new):
    global s
    assert s.count(a)==1,(a,s.count(a))
    i=s.index(a); j=s.index(b,i); s=s[:i]+new+s[j:]

rep('    public static readonly Color Accent = Color.FromArgb(165, 148, 249);\n','''    // The window's whole palette. Amber is only used for the main action and for values that are switched on.
    public static readonly Color Ground = Rgb(0x2B363D), Deep = Rgb(0x202930), Raised = Rgb(0x40505A), Ink = Rgb(0xEDF1F2), Quiet = Rgb(0xABB8BE), Amber = Rgb(0xF0B03C);
    public static Font Head(float size) { return new Font("Bahnschrift", size); }
    public static void Fill(Graphics g, Color color, int x, int y, int w, int h) { using (var b = new SolidBrush(color)) g.FillRectangle(b, x, y, w, h); }
    public static void Focus(Graphics g, Control c) { using (var p = new Pen(Ink, 2)) g.DrawRectangle(p, 1, 1, c.Width - 2, c.Height - 2); }
''')
cut('class Card : Panel','class MainForm : Form','''class Canvas : Panel { public Canvas() { DoubleBuffered = true; } }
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

''')
rep('    static readonly Color Back = Color.FromArgb(14, 14, 16), Panel_ = Color.FromArgb(30, 30, 36), Accent = Color.FromArgb(165, 148, 249), Red','    static readonly Color Red')
rep('BackColor = Back; ForeColor = Color.White; Font = new Font("Segoe UI", 10);\n        ClientSize = new Size(1000, 600);','BackColor = Ui.Ground; ForeColor = Ui.Ink; Font = new Font("Segoe UI", 10);\n        ClientSize = new Size(900, 580);')
rep('    Label status, seen;','    Label status, seen; Canvas board, keyPreview, timerPreview;')

cut('        side = new Panel { Dock','        ShowPage(0);\n','''        using (var b = new Bitmap(32, 32))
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
        Head(p, "Cooldown area", 532, -4);
        areaText = Note(p, "", 532, 26, 304, 20);
        preview = new PictureBox { Bounds = new Rectangle(532, 54, 304, 130), BackColor = Ui.Deep, SizeMode = PictureBoxSizeMode.Zoom }; p.Controls.Add(preview);
        testText = Note(p, "", 532, 190, 304, 58);
        Put(p, Btn("Find automatically", FindAuto, 304, false), 532, 258);
        Put(p, Btn("Draw it myself", DrawArea, 148, false), 532, 302); Put(p, Btn("Test reading", TestReading, 148, false), 688, 302);
        Note(p, "Have a few moves on cooldown first, so the list is on screen. After you click, you get a few seconds to switch to Roblox.", 532, 350, 304, 70);

        p = Page("Moves");
        Head(p, "Your moves", 0, -4);
        Note(p, "One per line, spelled like in the game. If the app misreads a name, it picks the closest one from this list.", 0, 26, 400, 40);
        var paper = new Panel { Bounds = new Rectangle(0, 76, 400, 304), BackColor = Ui.Deep }; p.Controls.Add(paper);
        movesBox = new TextBox { Multiline = true, BorderStyle = BorderStyle.None, BackColor = Ui.Deep, ForeColor = Ui.Ink, Font = new Font("Segoe UI", 12), Bounds = new Rectangle(14, 12, 372, 280), Text = string.Join("\\r\\n", knownNames), AccessibleName = "Your moves" }; paper.Controls.Add(movesBox);
        Put(p, Btn("Save moves", () => Try(() =>
        {
            SaveMoves(); LoadNames();
            lock (moves) moves.Clear();
            status.Text = "Moves saved for " + Profiles.Active + ".";
        }), 148, false), 0, 394);
        Head(p, "Voice", 456, -4);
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
        liveCps = Head(p, "", 456, -4);
        Note(p, "Quick taps stay normal clicks. It only starts once you hold the button a moment.", 456, 34, 380, 44);
        Note(p, "Some games ban auto clickers. Check the rules of yours before you switch this on.", 456, 84, 380, 44);

        Page("Profiles");
        p = pages[ProfilePage];
        Put(p, Btn("New profile", () => { var n = AskName("New profile", ""); if (n != null) Try(() => NewProfile(n)); }, 148, false), 0, 0);
        Note(p, "Each profile has its own moves, area, looks and settings. A new one starts as a copy of the one in use. Shift+F7 switches to the next.", 172, -1, 560, 42);
        profileList = new Panel { Bounds = new Rectangle(0, 60, 836, 372), AutoScroll = true }; p.Controls.Add(profileList);

        p = Page("Help");
        Head(p, "Keys", 0, -4);
        string[] hints = { "Right Shift", "Open or hide this window", "F6", "Auto clicker on or off", "F7", "Start or stop watching", "F8", "Move the overlays, then lock them again", "Shift+F7", "Next profile" };
        for (int i = 0; i < hints.Length; i += 2) { Put(p, Txt(hints[i], 10, true), -3, 34 + i * 15); Put(p, Txt(hints[i + 1], 10, false), 96, 34 + i * 15); }
        Head(p, "Version " + Updater.Current, 456, -4);
        updateText = Note(p, "Updating keeps your profiles and settings.", 456, 30, 380, 44);
        updateButton = Btn("Check for updates", UpdateClick, 190, false); Put(p, updateButton, 456, 82);
        Head(p, "Privacy", 456, 152);
        Note(p, "The app looks at your screen, never at the game's memory. It collects nothing about you and only goes online to check GitHub for a new version.", 456, 184, 380, 70);

        LayoutTabs();
        ListProfiles();
''')
cut('    readonly List<NavItem> tabs','    // Keeps a slider in step','''    const int ProfilePage = 5, HelpPage = 6;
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
''')
cut('    CheckBox Switch_(','    Button updateButton;','''    CheckBox Check(Control parent, string text, int x, int y, Func<bool> get, Action<bool> set)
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
''')
rep('''updateButton.BackColor = Ui.Accent; updateButton.ForeColor = Color.Black;''','''updateButton.BackColor = Ui.Amber; updateButton.ForeColor = Ui.Deep;''')
rep('''". Open Overview to install it.";
            Badge(0, "New");''','''". Open the last tab to install it.";
            tabs[HelpPage].Text = "Update ready"; LayoutTabs();''')
cut('    Panel profileList;','    // Runs a profile change','''    Panel profileList; List<string> profileNames = new List<string>();
    void ListProfiles()
    {
        profileNames = Profiles.All();
        var shown = Profiles.Active;
        tabs[ProfilePage].Text = "Profile: " + (shown.Length > 14 ? shown.Substring(0, 13) + "\\u2026" : shown); LayoutTabs();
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
                if (MessageBox.Show(this, "Delete the profile \\"" + name + "\\" with its moves and settings? This can't be undone.", "Delete profile", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes) Try(() => Profiles.Delete(name));
            }), 722, 10);
        }
        profileList.ResumeLayout();
    }
    static FlatButton Small(string text, Action act) { var b = Btn(text, act, 82, false); b.Height = 32; return b; }

''')
rep('BackColor = Back, ForeColor = Color.White, Font = Font,','BackColor = Ui.Ground, ForeColor = Ui.Ink, Font = Font,')
rep('BackColor = Card.Edge, ForeColor = Color.White, BorderStyle','BackColor = Ui.Deep, ForeColor = Ui.Ink, BorderStyle')
cut('        foreach (var page in pages) foreach (Control card','        return -1;','''        foreach (var page in pages) foreach (Control c in page.Controls) if (c is Slider && c.AccessibleName == name) return ((Slider)c).Value;
''')
cut('    void Badge(int i','    protected override void OnHandleCreated','''    public void RefreshLive()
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

''')
cut('    // Saves a sample of the cooldown overlay','    void PaintTimers(Graphics g)','')
rep('    void PaintTimers(Graphics g)\n    {','    void PaintTimers(Graphics g) { PaintTimers(g, Running()); }\n    void PaintTimers(Graphics g, List<Move> list)\n    {')
rep('        lock (moves)\n        {\n            int y = 6;\n            if (moves.Count == 0)','        {\n            int y = 6;\n            if (list.Count == 0)')
rep('''            var list = new List<Move>(moves.Values);
            list.Sort((a, b) => a.Order.CompareTo(b.Order)); // rows keep their place
''','')
rep('''                if (m.Seen < 2) continue;
                double left''','''                double left''')
rep('seen.Text = "Sees: " + (rows.Count == 0 ? "nothing" : string.Join("  |  ", rows.ToArray()))','seen.Text = rows.Count == 0 ? "Read nothing in the area." : "Read: " + string.Join(", ", rows.ToArray())')
rep('"Area saved. Press Start watching."','"Ready. Press F7 to start watching."')
rep('"First: draw a box around your cooldown list."','"Set your cooldown area first."')
rep('"). Press Start watching."','"). Press F7 to start watching."')
cut('            using (var b = new Bitmap(f.Width * 2, f.Height))','            return 0;','''            f.ShowSample(); f.RefreshLive();
            for (int i = 0; i < 7; i++)
                using (var b = new Bitmap(f.Width, f.Height)) { f.ShowPage(i); Application.DoEvents(); f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height)); b.Save("shot" + i + ".png"); }
            f.Unhook();
''')
open('CooldownCaller.cs','w',encoding='utf-8',newline='').write(s.replace('\n','\r\n'))
