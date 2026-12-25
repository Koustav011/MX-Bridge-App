// The parts of the Control Center: switches, choices, sliders and boxes, drawn in one style and usable from the keyboard.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Windows.Forms;

namespace MouseSwitcher
{
    public abstract class Part : Control
    {
        protected Palette P = Palette.Light;
        protected readonly float scale;
        protected bool Over;
        public static bool Keyboard;             // the focus ring is for keyboard use
        public string Hint = "";

        protected Part(float scale, string name)
        {
            this.scale = scale;
            AccessibleName = name;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Cursor = Cursors.Hand;
        }

        public virtual void Use(Palette p) { P = p; BackColor = p.Back; Invalidate(); }
        protected float F(float v) { return v * scale; }
        protected override void OnMouseDown(MouseEventArgs e) { Keyboard = false; base.OnMouseDown(e); }
        protected override void OnMouseEnter(EventArgs e) { Over = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { Over = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        public virtual int HeightFor(int width) { return Height; }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(P.Back);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            Draw(g, new RectangleF(F(1.5f), F(1.5f), Width - F(3), Height - F(3)));
        }

        protected abstract void Draw(Graphics g, RectangleF r);

        protected void FocusRing(Graphics g, float radius)
        {
            if (Focused && Keyboard) Shape.Outline(g, new RectangleF(0, 0, Width - 1, Height - 1), radius, P.Accent, F(1.5f));
        }

        protected void Write(Graphics g, string text, float size, bool strong, Color c, RectangleF r, StringAlignment across)
        {
            using (Font f = strong ? Typeface.Semibold(F(size)) : Typeface.Regular(F(size)))
            using (SolidBrush b = new SolidBrush(c))
            using (StringFormat s = new StringFormat(StringFormat.GenericTypographic))
            {
                s.Alignment = across;
                s.LineAlignment = StringAlignment.Center;
                s.Trimming = StringTrimming.EllipsisCharacter;
                s.FormatFlags = StringFormatFlags.NoWrap;
                g.DrawString(text, f, b, r, s);
            }
        }
    }

    public class Words : Part
    {
        readonly float size;
        readonly bool strong, wrap;
        public bool Soft;                       // in the quiet colour

        public Words(string text, float scale, float size, bool strong, bool wrap) : base(scale, text)
        {
            Text = text;
            this.size = size;
            this.strong = strong;
            this.wrap = wrap;
            TabStop = false;
            SetStyle(ControlStyles.Selectable, false);
            Cursor = Cursors.Default;
        }

        public override int HeightFor(int width)
        {
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
            using (Font f = strong ? Typeface.Semibold(F(size)) : Typeface.Regular(F(size)))
                return (int)Math.Ceiling(g.MeasureString(Text, f, width).Height) + 2;
        }

        protected override void Draw(Graphics g, RectangleF r)
        {
            if (wrap)
            {
                using (Font f = Typeface.Regular(F(size)))
                using (SolidBrush b = new SolidBrush(P.Quiet)) g.DrawString(Text, f, b, new RectangleF(0, 0, Width, Height + F(4)));
                return;
            }
            if (Hint.Length == 0) { Write(g, Text, size, strong, Soft ? P.Quiet : P.Ink, new RectangleF(0, 0, Width, Height), StringAlignment.Near); return; }
            Write(g, Text, size, strong, P.Ink, new RectangleF(0, Height / 2f - F(19), Width, F(20)), StringAlignment.Near);
            Write(g, Hint, 12, false, P.Quiet, new RectangleF(0, Height / 2f + F(1), Width + F(12), F(18)), StringAlignment.Near);
        }
    }

    public class Toggle : Part
    {
        public bool On;
        public event EventHandler Flipped;

        public Toggle(bool on, float scale, string name) : base(scale, name) { On = on; AccessibleRole = AccessibleRole.CheckButton; }

        void Flip() { On = !On; Invalidate(); if (Flipped != null) Flipped(this, EventArgs.Empty); }
        protected override void OnClick(EventArgs e) { Focus(); Flip(); base.OnClick(e); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { e.Handled = true; Flip(); } base.OnKeyDown(e); }

        protected override void Draw(Graphics g, RectangleF r)
        {
            r.Inflate(-F(1.5f), -F(1.5f));
            Shape.Fill(g, r, r.Height / 2, On ? P.Active : P.Divider);
            float d = r.Height - F(6);
            RectangleF knob = new RectangleF(On ? r.Right - d - F(3) : r.X + F(3), r.Y + F(3), d, d);
            Shape.Fill(g, knob, d / 2, On ? P.OnActive : P.IsDark ? P.Quiet : P.Back);
            FocusRing(g, Height / 2f);
        }
    }

    public class Choice : Part
    {
        readonly string[] what;
        int value, over = -1;
        public event EventHandler Picked;

        public Choice(string[] what, float scale, string name) : base(scale, name) { this.what = what; AccessibleRole = AccessibleRole.PageTabList; }

        public int Value { get { return value; } set { this.value = value; Invalidate(); } }

        void Pick(int v)
        {
            if (v < 0 || v >= what.Length || v == value) return;
            Value = v;
            if (Picked != null) Picked(this, EventArgs.Empty);
        }

        int At(int x) { return Math.Max(0, Math.Min(what.Length - 1, x * what.Length / Math.Max(1, Width))); }
        protected override void OnMouseDown(MouseEventArgs e) { Focus(); Pick(At(e.X)); base.OnMouseDown(e); }
        protected override void OnMouseMove(MouseEventArgs e) { int o = At(e.X); if (o != over) { over = o; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { over = -1; base.OnMouseLeave(e); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left) Pick(value - 1);
            if (e.KeyCode == Keys.Right) Pick(value + 1);
            base.OnKeyDown(e);
        }

        protected override void Draw(Graphics g, RectangleF r)
        {
            Shape.Fill(g, r, r.Height / 2, P.Second);
            float w = r.Width / what.Length;
            for (int i = 0; i < what.Length; i++)
            {
                RectangleF cell = new RectangleF(r.X + w * i + F(2.5f), r.Y + F(2.5f), w - F(5), r.Height - F(5));
                if (i == value) Shape.Fill(g, cell, cell.Height / 2, P.Active);
                else if (i == over) Shape.Fill(g, cell, cell.Height / 2, P.Divider);
                Write(g, what[i], 13, true, i == value ? P.OnActive : P.Ink, cell, StringAlignment.Center);
            }
            FocusRing(g, Height / 2f);
        }
    }

    public class Range : Part
    {
        readonly int low, high, step;
        readonly Converter<int, string> words;
        public int Value;
        public event EventHandler Moved;

        public Range(int low, int high, int step, int now, Converter<int, string> words, float scale, string name) : base(scale, name)
        {
            this.low = low; this.high = high; this.step = step; this.words = words;
            Value = now;
            AccessibleRole = AccessibleRole.Slider;
        }

        float Track { get { return Width - F(62); } }
        void Go(int v)
        {
            v = Math.Max(low, Math.Min(high, low + (int)Math.Round((v - low) / (double)step) * step));
            if (v == Value) return;
            Value = v;
            Invalidate();
            if (Moved != null) Moved(this, EventArgs.Empty);
        }

        void At(int x) { Go(low + (int)((high - low) * Math.Max(0, Math.Min(1, (x - F(9)) / (Track - F(18)))))); }
        protected override void OnMouseDown(MouseEventArgs e) { Focus(); At(e.X); base.OnMouseDown(e); }
        protected override void OnMouseMove(MouseEventArgs e) { if (e.Button == MouseButtons.Left) At(e.X); base.OnMouseMove(e); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left) Go(Value - step);
            if (e.KeyCode == Keys.Right) Go(Value + step);
            base.OnKeyDown(e);
        }

        protected override void Draw(Graphics g, RectangleF r)
        {
            float cy = Height / 2f, x0 = F(9), x1 = Track - F(9), x = x0 + (x1 - x0) * (Value - low) / (high - low), t = F(4);
            Shape.Fill(g, new RectangleF(x0, cy - t / 2, x1 - x0, t), t / 2, P.Divider);
            Shape.Fill(g, new RectangleF(x0, cy - t / 2, Math.Max(t, x - x0), t), t / 2, P.Active);
            float d = F(16);
            Shape.Fill(g, new RectangleF(x - d / 2, cy - d / 2, d, d), d / 2, P.Active);
            Shape.Fill(g, new RectangleF(x - d / 6, cy - d / 6, d / 3, d / 3), d / 6, P.Accent);
            Write(g, words(Value), 13, true, P.Ink, new RectangleF(Track, 0, Width - Track - F(2), Height), StringAlignment.Far);
            FocusRing(g, F(10));
        }
    }

    public class PushButton : Part
    {
        public bool Main;                       // the one to press next
        public PushButton(string text, float scale) : base(scale, text) { Text = text; AccessibleRole = AccessibleRole.PushButton; }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnMouseDown(MouseEventArgs e) { Focus(); base.OnMouseDown(e); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) OnClick(EventArgs.Empty); base.OnKeyDown(e); }
        protected override void Draw(Graphics g, RectangleF r)
        {
            bool main = Main && Enabled;
            Shape.Fill(g, r, F(9), main ? Over ? Palette.Mix(P.Active, P.Ink, 0.15f) : P.Active : Over && Enabled ? P.Divider : P.Second);
            Write(g, Text, 13, true, !Enabled ? Palette.Mix(P.Quiet, P.Second, 0.4f) : main ? P.OnActive : P.Ink, r, StringAlignment.Center);
            FocusRing(g, F(10));
        }
    }

    public class KeyBox : Part
    {
        public string Value;
        bool taken;
        public event EventHandler Edited;

        public KeyBox(string value, float scale, string name) : base(scale, name) { Value = value; AccessibleRole = AccessibleRole.HotkeyField; }

        public void Set(string value, bool taken) { Value = value; this.taken = taken; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { Focus(); base.OnMouseDown(e); }
        protected override bool ProcessCmdKey(ref Message m, Keys k)
        {
            if ((k & Keys.KeyCode) == Keys.Tab || k == Keys.Escape) return base.ProcessCmdKey(ref m, k);
            string now = k == Keys.Back || k == Keys.Delete ? "" : HotKeys.Write(k);
            if (now.Length == 0 && k != Keys.Back && k != Keys.Delete) return true;
            Value = now;
            if (Edited != null) Edited(this, EventArgs.Empty);
            Invalidate();
            return true;
        }

        protected override void Draw(Graphics g, RectangleF r)
        {
            Shape.Fill(g, r, F(10), P.Second);
            string text = taken ? "In use elsewhere" : Value.Length > 0 ? Value : Focused ? "Press the keys" : "None";
            Write(g, text, 13, Value.Length > 0, taken ? P.Red : Value.Length > 0 ? P.Ink : P.Quiet, r, StringAlignment.Center);
            FocusRing(g, F(11));
        }
    }

    public class NameBox : Panel
    {
        readonly TextBox box = new TextBox();
        readonly float scale;
        Palette p = Palette.Light;
        public event EventHandler Edited;

        public NameBox(string stored, float scale, string name)
        {
            this.scale = scale;
            DoubleBuffered = true;
            box.BorderStyle = BorderStyle.None;
            box.Font = Typeface.Regular(14 * scale);
            box.MaxLength = 40;
            box.AccessibleName = name;
            // The stored name shows faintly while there is no name of your own.
            box.HandleCreated += delegate { if (Program.OnWindows) Native.Placeholder(box.Handle, stored); };
            box.TextChanged += delegate { if (Edited != null) Edited(this, EventArgs.Empty); };
            box.GotFocus += delegate { Invalidate(); };
            box.LostFocus += delegate { Invalidate(); };
            Controls.Add(box);
            Click += delegate { box.Focus(); };
        }

        public string Value { get { return box.Text; } set { box.Text = value; } }
        public void Edit() { box.Focus(); box.SelectAll(); }

        public void Use(Palette p)
        {
            this.p = p;
            BackColor = p.Back;
            box.BackColor = p.Second;
            box.ForeColor = p.Ink;
            Invalidate(true);
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int pad = (int)(12 * scale);
            box.SetBounds(pad, (Height - box.Height) / 2, Width - pad * 2, box.Height);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF r = new RectangleF(1, 1, Width - 3, Height - 3);
            Shape.Fill(e.Graphics, r, 10 * scale, p.Second);
            if (box.Focused) Shape.Outline(e.Graphics, r, 10 * scale, p.Accent, 1.5f * scale);
        }
    }

    // One of a few pictures: what kind of device a channel is.
    public class IconChoice : Part
    {
        string value;
        public event EventHandler Picked;

        public IconChoice(string value, float scale, string name) : base(scale, name) { this.value = value; AccessibleRole = AccessibleRole.PageTabList; }
        public string Value { get { return value; } }

        void Pick(int i)
        {
            i = Math.Max(0, Math.Min(Icons.Kinds.Length - 1, i));
            if (Icons.Kinds[i] == value) return;
            value = Icons.Kinds[i];
            AccessibleDescription = ProfileFile.IconWord(value);
            Invalidate();
            if (Picked != null) Picked(this, EventArgs.Empty);
        }

        protected override void OnMouseDown(MouseEventArgs e) { Focus(); Pick(e.X * Icons.Kinds.Length / Math.Max(1, Width)); base.OnMouseDown(e); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            int at = Array.IndexOf(Icons.Kinds, value);
            if (e.KeyCode == Keys.Left) Pick(at - 1);
            if (e.KeyCode == Keys.Right) Pick(at + 1);
            base.OnKeyDown(e);
        }

        protected override void Draw(Graphics g, RectangleF r)
        {
            Shape.Fill(g, r, F(10), P.Second);
            float w = r.Width / Icons.Kinds.Length, size = F(17);
            for (int i = 0; i < Icons.Kinds.Length; i++)
            {
                RectangleF cell = new RectangleF(r.X + w * i + F(2.5f), r.Y + F(2.5f), w - F(5), r.Height - F(5));
                bool on = Icons.Kinds[i] == value;
                if (on) Shape.Fill(g, cell, F(8), P.Active);
                Icons.Device(g, new RectangleF(cell.X + (cell.Width - size) / 2, cell.Y + (cell.Height - size) / 2, size, size), Icons.Kinds[i], on ? P.OnActive : P.Ink, 1.8f);
            }
            FocusRing(g, F(11));
        }
    }

    // One page of the Control Center in the list on the left.
    public class NavItem : Part
    {
        readonly int page;
        public bool On;

        public NavItem(string text, int page, float scale) : base(scale, text) { Text = text; this.page = page; AccessibleRole = AccessibleRole.PageTab; }
        protected override void OnMouseDown(MouseEventArgs e) { Focus(); base.OnMouseDown(e); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) OnClick(EventArgs.Empty); base.OnKeyDown(e); }

        protected override void Draw(Graphics g, RectangleF r)
        {
            if (On) Shape.Fill(g, r, F(10), Palette.Mix(P.Back, P.Active, 0.14f));
            else if (Over) Shape.Fill(g, r, F(10), P.Second);
            Color c = On ? P.AccentText : P.Quiet;
            Icons.Page(g, new RectangleF(F(14), Height / 2f - F(9.5f), F(19), F(19)), page, c);
            Write(g, Text, 14, On, On ? P.AccentText : P.Ink, new RectangleF(F(46), 0, Width - F(46), Height), StringAlignment.Near);
            FocusRing(g, F(10));
        }
    }

    // Drops down a short list.
    public class Drop : Part
    {
        readonly string[] what;
        int value;
        public event EventHandler Picked;
        public Action<Graphics> Behind;         // what shows around its round corners

        public Drop(string[] what, float scale, string name) : base(scale, name) { this.what = what; AccessibleRole = AccessibleRole.ComboBox; }
        public int Value { get { return value; } }

        void Pick(int v)
        {
            if (v < 0 || v >= what.Length || v == value) return;
            value = v;
            AccessibleDescription = what[v];
            Invalidate();
            if (Picked != null) Picked(this, EventArgs.Empty);
        }

        protected override void OnMouseDown(MouseEventArgs e) { Focus(); Open(); base.OnMouseDown(e); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Up || k == Keys.Down || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Up) Pick(value - 1);
            if (e.KeyCode == Keys.Down) Pick(value + 1);
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) Open();
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Behind == null) { base.OnPaint(e); return; }
            Behind(e.Graphics);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            Draw(e.Graphics, new RectangleF(F(1.5f), F(1.5f), Width - F(3), Height - F(3)));
        }

        void Open()
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Renderer = new StudioMenu(P);
            menu.Font = Typeface.Regular(F(13));
            menu.BackColor = P.Back;
            for (int i = 0; i < what.Length; i++)
            {
                int v = i;
                ToolStripMenuItem item = new ToolStripMenuItem(what[i], null, delegate { Pick(v); });
                item.Checked = i == value;
                item.ForeColor = P.Ink;
                menu.Items.Add(item);
            }
            menu.Show(this, new Point(0, Height));
        }

        protected override void Draw(Graphics g, RectangleF r)
        {
            Shape.Fill(g, r, F(9), Over ? P.Divider : P.Second);
            Write(g, what[value], 13, true, P.Ink, new RectangleF(F(12), 0, Width - F(34), Height), StringAlignment.Near);
            using (Pen p = new Pen(P.Quiet, F(1.8f)))
            {
                float x = Width - F(18), y = Height / 2f;
                p.StartCap = p.EndCap = LineCap.Round;
                g.DrawLines(p, new[] { new PointF(x - F(4), y - F(2)), new PointF(x, y + F(2)), new PointF(x + F(4), y - F(2)) });
            }
            FocusRing(g, F(10));
        }
    }

    // A white card behind a group of rows.
    public class Card : Part
    {
        readonly Color behind;
        public Card(float scale, Color behind) : base(scale, "") { this.behind = behind; TabStop = false; SetStyle(ControlStyles.Selectable, false); Cursor = Cursors.Default; }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(behind);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            Shape.Fill(e.Graphics, r, F(14), P.Back);
            Shape.Outline(e.Graphics, r, F(14), P.Divider, Math.Max(1, F(1)));
        }
        protected override void Draw(Graphics g, RectangleF r) { }
    }

    // The backdrop of the previews: the theme's own sky with two soft waves.
    public static class Sky
    {
        public static void Draw(Graphics g, RectangleF r, Skin s, float radius)
        {
            using (GraphicsPath edge = Shape.Round(r, radius))
            using (LinearGradientBrush b = new LinearGradientBrush(r, s.SkyA, s.SkyC, 25f))
            {
                ColorBlend c = new ColorBlend();
                c.Colors = new[] { s.SkyA, Palette.Mix(s.SkyA, s.SkyB, 0.55f), s.SkyB, s.SkyC };
                c.Positions = new[] { 0f, 0.35f, 0.72f, 1f };
                b.InterpolationColors = c;
                g.FillPath(b, edge);
                Region before = g.Clip;
                g.SetClip(edge, CombineMode.Intersect);
                using (GraphicsPath w = new GraphicsPath())
                using (GraphicsPath v = new GraphicsPath())
                using (SolidBrush light = new SolidBrush(Color.FromArgb(22, 255, 255, 255)))
                {
                    w.AddBezier(r.X, r.Bottom, r.X + r.Width * 0.42f, r.Bottom + r.Height * 0.3f, r.X + r.Width * 0.5f, r.Y - r.Height * 0.3f, r.Right, r.Y);
                    w.AddLine(r.Right, r.Y, r.Right, r.Bottom);
                    w.CloseFigure();
                    g.FillPath(light, w);
                    v.AddBezier(r.X, r.Y + r.Height * 0.5f, r.X + r.Width * 0.25f, r.Y, r.X + r.Width * 0.45f, r.Y + r.Height * 0.4f, r.Right, r.Y + r.Height * 0.12f);
                    v.AddLine(r.Right, r.Y, r.X, r.Y);
                    v.CloseFigure();
                    g.FillPath(light, v);
                }
                g.Clip = before;
            }
        }
    }

    // One of the six themes to choose from, drawn by the same code that draws the bar.
    public class ThemeCard : Part
    {
        public readonly Skin Skin;
        public bool On;
        Color behind;

        public ThemeCard(Skin skin, float scale) : base(scale, skin.Name + " theme") { Skin = skin; AccessibleRole = AccessibleRole.RadioButton; }
        public void Behind(Color c) { behind = c; }
        protected override void OnMouseDown(MouseEventArgs e) { Focus(); base.OnMouseDown(e); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) OnClick(EventArgs.Empty); base.OnKeyDown(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(behind);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            RectangleF r = new RectangleF(F(1), F(1), Width - F(2), Height - F(2));
            Shape.Fill(g, r, F(13), P.Back);
            Shape.Outline(g, r, F(13), On ? P.Active : Over ? P.Quiet : P.Divider, F(On ? 2 : 1));
            RectangleF sky = new RectangleF(F(6), F(6), Width - F(12), Height - F(40));
            Sky.Draw(g, sky, Skin, F(9));
            using (Bitmap b = Sample(sky.Width - F(8))) g.DrawImageUnscaled(b, (int)(sky.X + (sky.Width - b.Width) / 2), (int)(sky.Y + (sky.Height - b.Height) / 2 - F(2)));
            Palette own = Skin.OriginalIsDark ? Skin.Dark : Skin.Light;
            float y = Height - F(29);
            Write(g, Skin.Name, 13, true, P.Ink, new RectangleF(F(12), y, Width, F(24)), StringAlignment.Near);
            Color[] dots = { own.Back, own.Active, own.Accent };
            for (int i = 0; i < 3; i++)
            {
                RectangleF d = new RectangleF(Width - F(76) + F(13) * i, y + F(7), F(10), F(10));
                Shape.Fill(g, d, F(5), dots[i]);
                Shape.Outline(g, d, F(5), Color.FromArgb(40, 0, 0, 0), 1);
            }
            RectangleF ring = new RectangleF(Width - F(30), y + F(3), F(18), F(18));
            if (On) { Shape.Fill(g, ring, F(9), P.Active); ring.Inflate(-F(3), -F(3)); Icons.Check(g, ring, P.OnActive, 3.4f, 1); }
            else Shape.Outline(g, ring, F(9), P.Divider, F(1.4f));
            FocusRing(g, F(13));
        }
        protected override void Draw(Graphics g, RectangleF r) { }

        Bitmap Sample(float room)
        {
            WidgetModel m = new WidgetModel();
            m.Percent = "82%";
            m.Level = 0.82f;
            m.Charge = Charge.Discharging;
            string[] kinds = { "usb", "tab", "pc" };
            for (int i = 0; i < 3; i++)
            {
                DeviceButton b = new DeviceButton();
                b.Host = i;
                b.Icon = kinds[i];
                b.Name = Skin.DeviceIcons ? "" : new[] { "Bolt", "Tablet", "PC" }[i];
                b.Link = i == 2 ? Link.Connected : Link.None;
                b.On.Go(i == 2 ? 1 : 0, 0);
                m.Buttons.Add(b);
            }
            return Preview.Draw(m, Skin, Skin.OriginalIsDark ? Skin.Dark : Skin.Light, false, scale * 0.62f, room, 1);
        }
    }

    // Draws the bar as a picture, no wider than there is room for.
    public static class Preview
    {
        public static Bitmap Draw(WidgetModel m, Skin skin, Palette p, bool solid, float scale, float room, float opacity)
        {
            using (Bitmap one = new Bitmap(1, 1))
            using (Graphics s = Graphics.FromImage(one))
            {
                s.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                WidgetView v = new WidgetView(scale, skin, solid);
                v.Arrange(s, m);
                if (v.Canvas.Width > room)
                {
                    scale *= room / v.Canvas.Width * 0.98f;
                    v.Dispose();
                    v = new WidgetView(scale, skin, solid);
                    v.Arrange(s, m);
                }
                Bitmap b = new Bitmap(v.Canvas.Width, v.Canvas.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                using (Graphics g = Graphics.FromImage(b)) v.Draw(g, m, p);
                v.Dispose();
                if (opacity >= 1) return b;
                Bitmap faint = new Bitmap(b.Width, b.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                System.Drawing.Imaging.ColorMatrix c = new System.Drawing.Imaging.ColorMatrix();
                c.Matrix33 = opacity;
                using (Graphics g = Graphics.FromImage(faint))
                using (System.Drawing.Imaging.ImageAttributes a = new System.Drawing.Imaging.ImageAttributes())
                {
                    a.SetColorMatrix(c);
                    g.DrawImage(b, new Rectangle(0, 0, b.Width, b.Height), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel, a);
                }
                b.Dispose();
                return faint;
            }
        }
    }
}
