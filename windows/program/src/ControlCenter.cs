// The MX Bridge Control Center. Everything you change is tried out in the preview first.
// Apply puts it on the bar at once, Cancel leaves the bar as it is. Nothing here sends the mouse anywhere.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace MouseSwitcher
{
    public class ControlCenter : Form
    {
        public const int Appearance = 0, Devices = 1, Behaviour = 2, BatteryPage = 3, Profiles = 4;
        const int Wide = 960, Tall = 720, Side = 204, Edge = 26, Foot = 64, RowHeight = 56;
        static readonly string[] Titles = { "Appearance", "Devices", "Behaviour", "Battery", "Profiles" };
        static readonly string[] Hints = { "Choose the bar's theme, size and colours.", "Names, pictures and shortcuts for the mouse's three channels.",
            "How the bar behaves on this PC.", "When to read the battery, and when to tell you.", "Take your settings with you, or bring some in." };
        static readonly string[] States = { "Connected", "Sent", "Switching", "Failed", "Charging", "Last reading", "No reading" };

        // The window's own colours, so that a theme can be judged against something neutral.
        static readonly Palette PaperLight = Palette.From(false, 0xF8F8F6, 0x262521, 0xA64A28, 0xFFFFFF, 0xECEBE6, 0xA64A28, 0xDFDED8), CardLight = Palette.From(false, 0xFFFFFF, 0x262521, 0xA64A28, 0xFFFFFF, 0xF0EFEB, 0xA64A28, 0xDFDED8);
        static readonly Palette PaperDark = Palette.From(true, 0x1D1C1A, 0xF3F1EC, 0xDE8A66, 0x211A16, 0x2E2C29, 0xE39A7A, 0x403D38), CardDark = Palette.From(true, 0x262522, 0xF3F1EC, 0xDE8A66, 0x211A16, 0x35332F, 0xE39A7A, 0x45423C);

        // Scrolls when a page is longer than the window, but doesn't jump about when something is clicked.
        class Sheet : Panel
        {
            public Sheet() { AutoScroll = true; DoubleBuffered = true; }
            protected override Point ScrollToControl(Control c) { return Part.Keyboard ? base.ScrollToControl(c) : DisplayRectangle.Location; }
        }

        class Stage : Part
        {
            public ControlCenter Of;
            public Stage(float scale) : base(scale, "Preview of the bar") { TabStop = false; SetStyle(ControlStyles.Selectable, false); Cursor = Cursors.Default; AccessibleRole = AccessibleRole.Graphic; }
            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.Clear(P.Back);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                Of.PaintStage(e.Graphics, new RectangleF(0, 0, Width - 1, Height - 1), Over);
            }
            protected override void Draw(Graphics g, RectangleF r) { }
        }

        readonly WidgetForm widget;
        readonly Prefs real;
        readonly float scale;
        readonly NavItem[] nav = new NavItem[5];
        readonly Panel side = new Panel();
        readonly Sheet body = new Sheet();
        readonly Stage stage;
        readonly Drop state;
        readonly Words title, hint, news;
        readonly PushButton apply, cancel, reset;
        readonly NameBox[] names = new NameBox[3];
        readonly KeyBox[] keys = new KeyBox[3];
        Prefs before;                           // the real settings when this window last looked at them
        internal Prefs draft;                   // what you are trying out
        bool startup, startupBefore;
        int page = -1, y;
        int sample = 82;
        bool applying, sure;
        Palette paper, sheet;

        // A file that was read and checked, waiting for your choice.
        Profile brought;
        string broughtFrom = "";
        bool withShortcuts, withStartup;

        public ControlCenter(WidgetForm widget, float scale)
        {
            this.widget = widget;
            this.scale = scale;
            real = widget.prefs;
            Start();

            Text = "MX Bridge Control Center";
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            ShowInTaskbar = true;
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;
            Rectangle room = Screen.FromPoint(Cursor.Position).WorkingArea;
            ClientSize = new Size(Math.Min(S(Wide), room.Width - S(40)), Math.Min(S(Tall), room.Height - S(70)));
            if (Program.OnWindows) Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);

            int main = S(Side + Edge), wide = ClientSize.Width - main - S(Edge);
            side.SetBounds(0, 0, S(Side), ClientSize.Height);
            side.Paint += delegate(object o, PaintEventArgs e) { PaintSide(e.Graphics); };
            for (int i = 0; i < 5; i++)
            {
                int which = i;
                nav[i] = new NavItem(Titles[i], i, scale);
                nav[i].SetBounds(S(12), S(92 + 46 * i), S(Side - 24), S(42));
                nav[i].Click += delegate { Open(which, -1); };
                side.Controls.Add(nav[i]);
            }
            title = new Words("", scale, 23, true, false);
            title.SetBounds(main, S(16), wide, S(34));
            hint = new Words("", scale, 13, false, true);
            hint.SetBounds(main, S(50), wide, S(22));
            stage = new Stage(scale);
            stage.Of = this;
            stage.SetBounds(main, S(80), wide, S(156));
            state = new Drop(States, scale, "What the preview shows");
            state.SetBounds(main + wide - S(140), S(90), S(128), S(30));
            state.Picked += delegate { stage.Invalidate(); };
            state.Behind = delegate(Graphics g)
            {
                g.TranslateTransform(stage.Left - state.Left, stage.Top - state.Top);
                Sky.Draw(g, new RectangleF(0, 0, stage.Width - 1, stage.Height - 1), draft.Skin, S(18));
                g.ResetTransform();
            };
            body.SetBounds(main, S(246), ClientSize.Width - main, ClientSize.Height - S(246 + Foot));
            news = new Words("", scale, 13, false, true);
            news.SetBounds(main, ClientSize.Height - S(Foot - 15), wide - S(330), S(38));
            apply = Key("Apply", main + wide - S(110), 110);
            apply.Main = true;
            apply.Click += delegate { ApplyNow(); };
            cancel = Key("Cancel", main + wide - S(220), 100);
            cancel.Click += delegate { Close(); };
            reset = Key("Reset\u2026", main + wide - S(324), 94);
            reset.Click += delegate { Reset(); };
            Controls.AddRange(new Control[] { side, title, hint, state, stage, body, news, reset, cancel, apply });
            state.BringToFront();
            Colour();
            real.Changed += Elsewhere;
            Open(Appearance, -1);
        }

        PushButton Key(string text, int x, int width)
        {
            PushButton b = new PushButton(text, scale);
            b.SetBounds(x, ClientSize.Height - S(Foot - 14), S(width), S(38));
            return b;
        }

        int S(float v) { return (int)Math.Round(v * scale); }
        int Inside { get { return ClientSize.Width - S(Side + Edge * 2); } }

        void Start()
        {
            before = real.Trial();
            draft = real.Trial();
            startup = startupBefore = Program.OnWindows && Startup.IsOn;
            draft.Changed += Tried;
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            real.Changed -= Elsewhere;
            widget.Typing = false;
            base.OnFormClosed(e);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Titlebar();
        }

        void Titlebar() { if (Program.OnWindows && IsHandleCreated) { Native.DarkTitle(Handle, paper.IsDark); Native.DarkScroll(body.Handle, paper.IsDark); } }

        protected override bool ProcessCmdKey(ref Message m, Keys k)
        {
            if (!Part.Keyboard) { Part.Keyboard = true; Invalidate(true); }
            return base.ProcessCmdKey(ref m, k);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape && !e.Handled) Close();
        }

        // ---- trying out, applying, going back ----

        internal bool Untouched { get { return draft.SameAs(real) && startup == startupBefore; } }

        // Something in the draft changed.
        void Tried()
        {
            if (sure) { sure = false; reset.Text = "Reset\u2026"; reset.Invalidate(); }
            stage.Invalidate();
            state.Invalidate();
            Tell(null);
        }

        void Tell(string text)
        {
            bool same = Untouched;
            apply.Enabled = !same;
            news.Text = text ?? (same ? "The bar uses these settings." : "Not on the bar yet. Apply keeps it, Cancel leaves everything as it was.");
            news.Invalidate();
        }

        // Changed in the bar's own menu, or by Windows, while this window is open.
        void Elsewhere()
        {
            if (applying || IsDisposed) return;
            Colour();
            if (before.SameAs(real)) { stage.Invalidate(); return; }
            draft.Changed -= Tried;
            draft.Follow(real, before);
            draft.Changed += Tried;
            before = real.Trial();
            Fill();
            Tried();
        }

        internal bool ApplyNow()
        {
            string problem, refused = null;
            applying = true;
            try
            {
                if (startup != startupBefore)
                {
                    refused = SetStartup(startup);
                    if (refused == null) startupBefore = startup; else startup = startupBefore;
                }
                if (!real.Take(draft, out problem)) { Tell("Couldn't save, so nothing has changed: " + problem); return false; }
                before = real.Trial();
            }
            finally { applying = false; }
            Fill();
            stage.Invalidate();
            string taken = "";
            for (int i = 0; i < 3; i++) if (widget.ShortcutTaken(i)) taken = draft.Shortcut(i);
            Tell(refused != null ? "Applied, but Windows didn't allow \"Start with Windows\": " + refused : taken.Length > 0 ? "Applied, but another program already uses " + taken + "." : "Applied. The bar uses these settings now.");
            return true;
        }

        // The tests put their own answer here.
        internal Converter<bool, string> SetStartup = delegate(bool on) { return Program.OnWindows ? Startup.Set(on) : null; };

        void Reset()
        {
            if (!sure) { sure = true; reset.Text = "Sure?"; reset.Invalidate(); news.Text = "Click again for the usual settings. Names, pictures, shortcuts and the bar's place stay."; news.Invalidate(); return; }
            draft.Reset();
            startup = false;
            Fill();
            Tried();
        }

        // ---- the frame ----

        void Colour()
        {
            bool dark = Palette.SystemIsDark();
            if (paper != null && paper.IsDark == dark) return;
            paper = dark ? PaperDark : PaperLight;
            sheet = dark ? CardDark : CardLight;
            BackColor = side.BackColor = body.BackColor = paper.Back;
            foreach (Part p in new Part[] { title, hint, stage, news, apply, cancel, reset }) p.Use(paper);
            state.Use(sheet);
            foreach (NavItem n in nav) n.Use(paper);
            Titlebar();
            if (page >= 0) Fill();
        }

        void PaintSide(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            RectangleF mark = new RectangleF(S(24), S(24), S(38), S(38));
            Logo(g, mark);
            using (Font big = Typeface.Semibold(S(18)))
            using (Font small = Typeface.Regular(S(12.5f)))
            using (SolidBrush ink = new SolidBrush(paper.Ink))
            using (SolidBrush quiet = new SolidBrush(paper.Quiet))
            using (Pen line = new Pen(paper.Divider))
            {
                g.DrawString("MX Bridge", big, ink, S(70), S(20));
                g.DrawString("Control Center", small, quiet, S(71), S(44));
                g.DrawString("Version " + Program.Version, small, quiet, S(22), side.Height - S(34));
                g.DrawLine(line, side.Width - 1, 0, side.Width - 1, side.Height);
            }
        }

        // Two bridges side by side.
        public static void Logo(Graphics g, RectangleF r)
        {
            Shape.Fill(g, r, r.Width * 0.3f, Color.FromArgb(0xA3, 0x4D, 0x2D));
            float u = r.Width / 36;
            using (Pen p = new Pen(Color.White, 2.4f * u))
            using (GraphicsPath a = new GraphicsPath())
            {
                p.StartCap = p.EndCap = LineCap.Round;
                a.AddLine(r.X + 8 * u, r.Y + 24 * u, r.X + 8 * u, r.Y + 14 * u);
                a.AddArc(r.X + 8 * u, r.Y + 9 * u, 10 * u, 10 * u, 180, 180);
                a.AddLine(r.X + 18 * u, r.Y + 14 * u, r.X + 18 * u, r.Y + 22 * u);
                a.AddArc(r.X + 18 * u, r.Y + 17 * u, 10 * u, 10 * u, 180, -180);
                a.AddLine(r.X + 28 * u, r.Y + 22 * u, r.X + 28 * u, r.Y + 12 * u);
                g.DrawPath(p, a);
                g.DrawLine(p, r.X + 13 * u, r.Y + 24 * u, r.X + 13 * u, r.Y + 16 * u);
                g.DrawLine(p, r.X + 23 * u, r.Y + 12 * u, r.X + 23 * u, r.Y + 20 * u);
            }
        }

        // ---- the preview ----

        internal string NameOf(int host)
        {
            string own = draft.Name(host);
            return own.Length > 0 ? own : widget.StoredLabel(host);
        }

        internal string IconOf(int host) { return draft.Icon(host, NameOf(host), host == widget.status.ThisHost); }

        List<int> Channels3()
        {
            List<int> l = widget.status.Shown();
            l.RemoveAll(delegate(int h) { return h > 2; });
            if (l.Count == 0) l.AddRange(new[] { 0, 1, 2 });
            return l;
        }

        internal WidgetModel Model(bool open)
        {
            WidgetModel m = new WidgetModel();
            List<int> shown = Channels3();
            int at = shown.Contains(widget.status.ThisHost) ? widget.status.ThisHost : shown[shown.Count - 1];
            int s = state.Value;
            Link link = s == 1 ? Link.Sent : s == 2 ? Link.Switching : s == 3 ? Link.Failed : Link.Connected;
            foreach (int h in shown)
            {
                DeviceButton b = new DeviceButton();
                b.Host = h;
                b.Name = NameOf(h);
                b.Icon = IconOf(h);
                b.Link = h == at ? link : Link.None;
                b.On.Go(h == at ? 1 : 0, 0);
                m.Buttons.Add(b);
            }
            m.ShowMouse = draft.ShowMouse;
            m.ShowBattery = draft.ShowBattery;
            m.Level = s == 6 ? -1 : sample / 100f;
            m.Percent = s == 6 ? "--%" : sample + "%";
            m.Charge = s == 6 ? Charge.Unknown : s == 4 ? Charge.Charging : Charge.Discharging;
            m.Stale = s == 5 || s == 1;
            m.Turn = 0.1f;
            m.Summary = NameOf(at);
            m.SummaryLink = link;
            m.Open = open ? 1 : 0;
            return m;
        }

        void PaintStage(Graphics g, RectangleF r, bool over)
        {
            Skin skin = draft.Skin;
            Sky.Draw(g, r, skin, S(18));
            using (Bitmap b = Preview.Draw(Model(!draft.Compact || over), skin, Palette.For(skin, draft.Theme), widget.Solid, scale * draft.Size / 100f, r.Width - S(10), draft.Opacity / 100f))
                g.DrawImageUnscaled(b, (int)(r.X + (r.Width - b.Width) / 2), (int)(r.Y + (r.Height - b.Height) / 2 + S(1)));
            using (Font f = Typeface.Semibold(S(12)))
            using (SolidBrush white = new SolidBrush(Color.FromArgb(235, 255, 255, 255)))
            {
                g.DrawString("Preview", f, white, r.X + S(14), r.Y + S(13));
                g.DrawString(skin.Name + ", " + ProfileFile.Words(draft.Theme) + (draft.Compact ? ", compact" : "") + ". The percentage is a sample.", f, white, r.X + S(14), r.Bottom - S(27));
            }
        }

        // ---- pages ----

        public void Open(int which, int renameHost)
        {
            if (which != page)
            {
                page = which;
                for (int i = 0; i < 5; i++) { nav[i].On = i == which; nav[i].Invalidate(); }
                title.Text = Titles[which];
                hint.Text = Hints[which];
                title.Invalidate();
                hint.Invalidate();
                body.AutoScrollPosition = Point.Empty;
                Fill();
                Tell(null);
            }
            if (renameHost >= 0 && renameHost < 3 && names[renameHost] != null) names[renameHost].Edit();
        }

        void Fill()
        {
            Point was = body.AutoScrollPosition;
            body.SuspendLayout();
            body.AutoScrollPosition = Point.Empty;
            while (body.Controls.Count > 0) body.Controls[0].Dispose();
            for (int i = 0; i < 3; i++) { names[i] = null; keys[i] = null; }
            y = S(4);
            if (page == Appearance) Look();
            else if (page == Devices) Channels();
            else if (page == Behaviour) Behave();
            else if (page == BatteryPage) Power();
            else if (page == Profiles) Files();
            Control end = new Control();                        // a little air under the last row
            end.SetBounds(0, y, 1, S(10));
            body.Controls.Add(end);
            body.ResumeLayout();
            body.AutoScrollPosition = new Point(0, -was.Y);
        }

        void Look()
        {
            Heading("Theme");
            int gap = S(12), wide = (Inside - gap * 2) / 3, tall = S(112);
            for (int i = 0; i < Skin.All.Length; i++)
            {
                Skin skin = Skin.All[i];
                ThemeCard c = new ThemeCard(skin, scale);
                c.On = draft.Skin == skin;
                c.Use(sheet);
                c.Behind(paper.Back);
                c.SetBounds(i % 3 * (wide + gap), y + i / 3 * (tall + gap), wide, tall);
                c.Click += delegate { ChooseTheme(skin); };
                body.Controls.Add(c);
            }
            y += tall * 2 + gap + S(18);
            Heading("Display");
            Begin();
            int[] sizes = { 85, 100, 125 };
            Pick("Colours", "Original: as the theme was drawn", new[] { "Original", "System", "Light", "Dark" }, draft.Theme == ThemeChoice.Original ? 0 : (int)draft.Theme + 1, delegate(int v) { draft.Theme = v == 0 ? ThemeChoice.Original : (ThemeChoice)(v - 1); });
            Pick("Size", "", new[] { "Small", "Medium", "Large" }, draft.Size <= 90 ? 0 : draft.Size < 112 ? 1 : 2, delegate(int v) { draft.Size = sizes[v]; });
            Slide("Opacity", "How solid the bar is", 40, 100, 5, draft.Opacity, delegate(int v) { return v + "%"; }, delegate(int v) { draft.Opacity = v; });
            Switch("Show the mouse picture", "", draft.ShowMouse, delegate(bool v) { draft.ShowMouse = v; });
            Switch("Show the battery", "", draft.ShowBattery, delegate(bool v) { draft.ShowBattery = v; });
            End();
        }

        // A new theme starts in the colours it was drawn in. Studio starts as Windows is set.
        internal void ChooseTheme(Skin skin)
        {
            if (draft.Skin == skin) return;
            draft.Changed -= Tried;
            draft.Skin = skin;
            draft.Theme = skin == Skin.Studio ? ThemeChoice.System : ThemeChoice.Original;
            draft.Changed += Tried;
            Fill();
            Tried();
        }

        void Channels()
        {
            List<int> shown = widget.status.Shown();
            if (shown.Count == 0) { Note("Your devices appear here once the mouse has been on this PC."); return; }
            foreach (int h in shown)
            {
                if (h > 2) continue;
                int host = h;
                Begin();
                Part number = Label((host + 1).ToString(CultureInfo.InvariantCulture), 16, true);
                number.SetBounds(S(18), y, S(26), S(38));
                NameBox box = new NameBox(widget.StoredLabel(host), scale, "Name for channel " + (host + 1));
                box.Value = draft.Name(host);
                box.SetBounds(S(46), y, Inside - S(46 + 18 + 190 + 12 + 150 + 12), S(38));
                box.Use(sheet);
                box.Edited += delegate { draft.SetName(host, box.Value.Trim()); };
                names[host] = box;
                IconChoice icon = new IconChoice(IconOf(host), scale, "Picture for channel " + (host + 1));
                icon.SetBounds(Inside - S(18 + 150 + 12 + 190), y, S(190), S(38));
                icon.Use(sheet);
                icon.Picked += delegate { draft.SetIcon(host, icon.Value); };
                KeyBox key = new KeyBox(draft.Shortcut(host), scale, "Shortcut for channel " + (host + 1));
                key.SetBounds(Inside - S(18 + 150), y, S(150), S(38));
                key.Use(sheet);
                key.Set(draft.Shortcut(host), draft.Shortcut(host) == real.Shortcut(host) && widget.ShortcutTaken(host));
                key.Edited += delegate
                {
                    for (int i = 0; i < 3; i++)                 // one shortcut, one device
                        if (i != host && key.Value.Length > 0 && draft.Shortcut(i) == key.Value) { draft.SetShortcut(i, ""); if (keys[i] != null) keys[i].Set("", false); }
                    draft.SetShortcut(host, key.Value);
                };
                key.GotFocus += delegate { widget.Typing = true; };
                key.LostFocus += delegate { widget.Typing = false; };
                keys[host] = key;
                Part stored = Label("In the mouse: " + widget.StoredLabel(host), 12, false);
                stored.SetBounds(S(47), y + S(41), S(330), S(18));
                body.Controls.AddRange(new Control[] { number, box, icon, key, stored });
                y += S(62);
                End();
                y -= S(8);
            }
            y += S(8);
            Note("Leave a name empty to use the one stored in the mouse. Names never change the pairing.");
            Note("For a shortcut, click the last box and press the keys, for example Ctrl+Alt+1. Backspace clears it. Shortcuts work in every program.");
        }

        void Behave()
        {
            Begin();
            Pick("Animations", "System follows Windows", new[] { "System", "On", "Off" }, (int)draft.Motion, delegate(int v) { draft.Motion = (Motion)v; });
            Switch("Compact mode", "Shrinks to the mouse, battery and current device", draft.Compact, delegate(bool v) { draft.Compact = v; });
            Slide("Shrink after", "Once the pointer has left the bar", 500, 10000, 500, draft.CollapseMs,
                delegate(int v) { return (v / 1000f).ToString("0.0", CultureInfo.InvariantCulture) + " s"; }, delegate(int v) { draft.CollapseMs = v; });
            End();
            Begin();
            Switch("Always on top", "", draft.OnTop, delegate(bool v) { draft.OnTop = v; });
            Switch("Start with Windows", "Only for you, and only once you apply it", startup, delegate(bool v) { startup = v; Tried(); });
            Switch("Icon beside the clock", "Click it to open this window", draft.Tray, delegate(bool v) { draft.Tray = v; });
            End();
            Note("Only the notch with the three dots moves the bar. Pressed a device by mistake? Pull away before letting go, and it won't switch.");
        }

        void Power()
        {
            Note(widget.BatteryHint().Split('\n')[0]);
            Begin();
            int[] minutes = { 0, 15, 30, 60 };
            Pick("Read it again", "", new[] { "On arrival", "15 min", "30 min", "60 min" }, Math.Max(0, Array.IndexOf(minutes, draft.RefreshMinutes)), delegate(int v) { draft.RefreshMinutes = minutes[v]; });
            Switch("Show the battery", "", draft.ShowBattery, delegate(bool v) { draft.ShowBattery = v; });
            End();
            Begin();
            Switch("Tell me at 20%", "", draft.AlertLow, delegate(bool v) { draft.AlertLow = v; });
            Switch("Tell me at 10%", "", draft.AlertCritical, delegate(bool v) { draft.AlertCritical = v; });
            Switch("Tell me when it is full", "", draft.AlertFull, delegate(bool v) { draft.AlertFull = v; });
            End();
            Begin();
            Slide("Sample for the preview", "Only for looking at the colours", 0, 100, 1, sample, delegate(int v) { return v + "%"; }, delegate(int v) { sample = v; stage.Invalidate(); });
            End();
            Note("With a time chosen, the bar also hears the mouse's own battery news, such as the cable going in. It asks only while you are using the mouse, so the mouse can still sleep.");
        }

        // ---- profiles ----

        void Files()
        {
            if (brought != null) { Summary(); return; }
            Begin();
            Act("Export", "One file for all six kinds of device. It holds your device names, so keep it to yourself.", "Export\u2026", delegate { ExportTo(null); });
            Act("Import", "Checks the file and shows what would change. Nothing changes until you apply it.", "Import\u2026", delegate { ImportFrom(null); });
            if (real.BeforeImport != null) Act("Before the last import", "Puts the settings you had back into the preview.", "Bring back", delegate { GoBack(); });
            End();
            Begin();
            Act("Check the mouse", "Reads it and never switches it.", "Check\u2026", delegate { new CheckForm().Show(); });
            End();
            Note("Exports leave out the battery reading, the mouse's own details and the bar's place. Your settings from version 2.1 are kept beside the program in a file that ends in \"before-mx-bridge\".");
        }

        void Summary()
        {
            Prefs all = draft.Trial();
            ProfileFile.TakeAll(brought, all, withShortcuts, IconOf);
            List<string> changes = ProfileFile.Differences(draft, all);
            if (withStartup && brought.StartAtLogin != startup) changes.Add("Start with Windows: " + (brought.StartAtLogin ? "on" : "off"));
            bool keysIn = false;
            foreach (ChannelProfile c in brought.Channels) if (c.Shortcut.Length > 0) keysIn = true;
            Heading("From " + broughtFrom);
            Begin();
            y += S(8);
            Note("Theme in the file: " + Skin.Find(brought.Theme).Name + ", " + (brought.Mode == "signature" ? "theme original" : brought.Mode == "system" ? "as Windows" : brought.Mode) + ".", 18);
            Note(changes.Count == 0 ? "Everything in it is already as you have it." : "Taking everything would change:", 18);
            foreach (string c in changes) { y -= S(5); Note("   " + c, 18); }
            if (keysIn) Switch("Also take its keyboard shortcuts", "They work in every program", withShortcuts, delegate(bool v) { withShortcuts = v; Fill(); });
            if (brought.StartAtLogin != startup) Switch("Also take its \"Start with Windows\"", "The file says " + (brought.StartAtLogin ? "on" : "off"), withStartup, delegate(bool v) { withStartup = v; Fill(); });
            End();
            PushButton theme = new PushButton("Only the theme", scale), every = new PushButton("Take everything", scale), no = new PushButton("Leave it", scale);
            every.Main = true;
            int x = 0;
            foreach (PushButton b in new[] { every, theme, no }) { b.SetBounds(x, y, S(b == no ? 100 : 150), S(38)); b.Use(paper); body.Controls.Add(b); x += b.Width + S(10); }
            y += S(48);
            theme.Click += delegate { Bring(false); };
            every.Click += delegate { Bring(true); };
            no.Click += delegate { brought = null; Fill(); Tell(null); };
        }

        // Into the preview, not yet onto the bar.
        internal void Bring(bool everything)
        {
            real.KeepBeforeImport();
            draft.Changed -= Tried;
            if (everything) { ProfileFile.TakeAll(brought, draft, withShortcuts, IconOf); if (withStartup) startup = brought.StartAtLogin; }
            else ProfileFile.TakeTheme(brought, draft);
            draft.Changed += Tried;
            brought = null;
            Fill();
            Tried();
            if (!Untouched) Tell("In the preview now. Apply puts it on the bar, Cancel leaves the bar as it was.");
        }

        internal bool ImportFrom(string file)
        {
            if (file == null)
                using (OpenFileDialog d = new OpenFileDialog())
                {
                    d.Title = "Choose an MX Bridge profile file";
                    d.Filter = "MX Bridge profiles (*.json)|*.json|All files|*.*";
                    if (d.ShowDialog(this) != DialogResult.OK) return false;
                    file = d.FileName;
                }
            try
            {
                if (new FileInfo(file).Length > ProfileFile.Largest) throw new ProfileError("This file is too large for a profile export.");
                Profile p = ProfileFile.Read(File.ReadAllText(file, new UTF8Encoding(false, true)))["windows"];
                brought = p;
                broughtFrom = Path.GetFileName(file);
                withShortcuts = withStartup = false;
                Fill();
                Tell("Read and checked. Nothing has changed yet.");
                return true;
            }
            catch (ProfileError x) { Tell("Not taken: " + x.Message + " Your settings are as they were."); }
            catch (ArgumentException) { Tell("Not taken: this isn't a text file. Your settings are as they were."); }
            catch (IOException x) { Tell("Couldn't read the file: " + x.Message); }
            catch (UnauthorizedAccessException x) { Tell("Couldn't read the file: " + x.Message); }
            return false;
        }

        internal bool ExportTo(string file)
        {
            if (file == null)
                using (SaveFileDialog d = new SaveFileDialog())
                {
                    d.Title = "Save your MX Bridge profiles";
                    d.Filter = "MX Bridge profiles (*.json)|*.json";
                    d.FileName = "MX-Bridge-Profiles.json";
                    if (d.ShowDialog(this) != DialogResult.OK) return false;
                    file = d.FileName;
                }
            try
            {
                File.WriteAllText(file, ProfileFile.Export(draft, startup, IconOf), new UTF8Encoding(false));
                bool left = false;
                for (int i = 0; i < 3; i++) if (draft.Shortcut(i).Length > 0 && ProfileFile.FromPrefs(draft, false, IconOf).Channels[i].Shortcut.Length == 0) left = true;
                Tell("Saved as " + Path.GetFileName(file) + "." + (left ? " The file can only hold shortcuts with a letter or digit, so one was left out." : ""));
                return true;
            }
            catch (IOException x) { Tell("Couldn't save the file: " + x.Message); }
            catch (UnauthorizedAccessException x) { Tell("Couldn't save the file: " + x.Message); }
            return false;
        }

        internal void GoBack()
        {
            Prefs old = real.BeforeImport;
            if (old == null) return;
            draft.Changed -= Tried;
            draft.Follow(old, draft.Trial());
            draft.Changed += Tried;
            Fill();
            Tried();
        }

        // ---- rows ----

        int cardTop, rows;

        void Begin() { cardTop = y; rows = 0; y += S(6); }

        void End()
        {
            y += S(6);
            Card c = new Card(scale, paper.Back);
            c.Use(sheet);
            c.SetBounds(0, cardTop, Inside, y - cardTop);
            body.Controls.Add(c);
            c.SendToBack();
            y += S(16);
        }

        Part Label(string text, float size, bool strong)
        {
            Words w = new Words(text, scale, size, strong, false);
            if (strong) w.Use(sheet); else { w.Soft = true; w.Use(sheet); }
            return w;
        }

        void Heading(string text)
        {
            Words w = new Words(text, scale, 16, true, false);
            w.SetBounds(0, y, Inside, S(26));
            w.Use(paper);
            body.Controls.Add(w);
            y += S(32);
        }

        void Note(string text) { Note(text, 0); }

        void Note(string text, int inset)
        {
            Words w = new Words(text, scale, 12.5f, false, true);
            int width = Inside - S(inset * 2);
            w.SetBounds(S(inset), y, width, w.HeightFor(width));
            w.Use(inset > 0 ? sheet : paper);
            body.Controls.Add(w);
            y += w.Height + S(8);
        }

        void Row(string title, string hint, Control what, int width, int height)
        {
            if (rows++ > 0)
            {
                Control line = new Control();
                line.BackColor = sheet.Divider;
                line.SetBounds(S(18), y, Inside - S(36), 1);
                body.Controls.Add(line);
            }
            Words t = new Words(title, scale, 14, true, false);
            t.Hint = hint;
            t.SetBounds(S(18), y + 1, Inside - S(36) - width - S(12), S(RowHeight) - 2);
            t.Use(sheet);
            what.SetBounds(Inside - S(18) - width, y + (S(RowHeight) - height) / 2, width, height);
            Part p = what as Part;
            if (p != null) p.Use(sheet);
            body.Controls.Add(t);
            body.Controls.Add(what);
            y += S(RowHeight);
        }

        void Switch(string title, string hint, bool on, Action<bool> changed)
        {
            Toggle t = new Toggle(on, scale, title);
            t.Flipped += delegate { changed(t.On); };
            Row(title, hint, t, S(48), S(30));
        }

        void Pick(string title, string hint, string[] what, int now, Action<int> changed)
        {
            Choice c = new Choice(what, scale, title);
            c.Value = now;
            c.Picked += delegate { changed(c.Value); };
            Row(title, hint, c, S(what.Length > 3 ? 330 : 250), S(34));
        }

        void Slide(string title, string hint, int low, int high, int step, int now, Converter<int, string> words, Action<int> changed)
        {
            Range r = new Range(low, high, step, now, words, scale, title);
            r.Moved += delegate { changed(r.Value); };
            Row(title, hint, r, S(250), S(34));
        }

        void Act(string title, string hint, string button, MethodInvoker press)
        {
            PushButton b = new PushButton(button, scale);
            b.Click += delegate { press(); };
            Row(title, hint, b, S(116), S(36));
        }
    }
}
