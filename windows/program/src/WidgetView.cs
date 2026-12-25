// Draws the floating toolbar. It knows nothing of mice or windows: it gets a
// model, says how big it is, and paints it.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;

namespace MouseSwitcher
{
    public class DeviceButton
    {
        public int Host;
        public string Name = "", Icon = "pc";
        public Link Link;
        public readonly Glide On = new Glide(), Hover = new Glide(), Press = new Glide();
        public RectangleF Rect;                 // set by the view

        // The filled shape sits on the device that has, or was sent, the mouse.
        public bool Chosen { get { return Link == Link.Connected || Link == Link.Sent; } }
    }

    public class WidgetModel
    {
        public readonly List<DeviceButton> Buttons = new List<DeviceButton>();
        public string Percent = "--%";
        public float Level = -1;                // 0 to 1; below 0 when unknown
        public Charge Charge = Charge.Unknown;
        public bool Stale;                      // an older reading, not from now
        public bool ShowMouse = true, ShowBattery = true, MouseFaint;
        public string Summary = "";             // compact mode's one line
        public Link SummaryLink;
        public string Line = "";                // a message under the bar
        public bool LineAbove;
        public int Anchor;                      // compact mode shrinks to the left (-1), middle (0) or right (1)
        public float Open = 1;                  // 0 compact, 1 full
        public float Slide = 1;                 // the filled shape on its way from the old device to the new
        public int SlideFrom = -1;
        public float Glow = 1, Turn;            // charging bolt, waiting ring
    }

    public class WidgetView : IDisposable
    {
        // Sizes in logical pixels
        const float Height = 52, Margin = 18, ButtonHeight = 34, ButtonPad = 14, MousePicture = 76, IconSize = 17, LineHeight = 28;
        const float DrawnMouse = 26, Key = 21, KindIcon = 19;                // the other themes' mouse, number key and device icon
        const float NotchHeight = 16, NotchTop = 50, NotchRun = 24;          // the handle on the top edge

        static readonly StringFormat Flat = MakeFlat();
        readonly float scale;
        readonly Skin skin;
        readonly bool glass;
        readonly Font strong, percent, small, tiny;
        readonly Dictionary<string, float> widths = new Dictionary<string, float>();
        Bitmap mouse;
        bool mouseDark;

        public RectangleF Full, Pill, MouseArea, BatteryArea;
        public RectangleF Notch, Grip;          // the notch's flat top, and the larger area that takes hold of the bar
        public Size Canvas;

        public WidgetView(float scale) : this(scale, Skin.Studio, false) { }

        // `solid`: no see-through surfaces, for people who switched transparency off or use high contrast.
        public WidgetView(float scale, Skin skin, bool solid)
        {
            this.scale = scale;
            this.skin = skin;
            glass = skin.Glass < 1 && !solid;
            strong = Typeface.Semibold(14 * scale);
            percent = Typeface.Semibold(17 * scale);
            small = Typeface.Regular(12.5f * scale);
            tiny = Typeface.Semibold(12 * scale);
        }

        public float Scale { get { return scale; } }
        public Skin Skin { get { return skin; } }
        public bool Glass { get { return glass; } }
        public int Above { get { return (int)Math.Ceiling(S(NotchHeight)); } }      // how far the notch rises over the bar

        public void Dispose()
        {
            strong.Dispose(); percent.Dispose(); small.Dispose(); tiny.Dispose();
            if (mouse != null) mouse.Dispose();
        }

        static StringFormat MakeFlat()
        {
            StringFormat f = new StringFormat(StringFormat.GenericTypographic);
            f.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces;
            f.LineAlignment = StringAlignment.Center;
            f.Trimming = StringTrimming.EllipsisCharacter;
            return f;
        }

        float S(float v) { return v * scale; }

        float Width(Graphics g, string text, Font f)
        {
            string key = f.Size.ToString(CultureInfo.InvariantCulture) + text;
            float w;
            if (widths.TryGetValue(key, out w)) return w;
            if (widths.Count > 200) widths.Clear();
            return widths[key] = (float)Math.Ceiling(g.MeasureString(text, f, 4000, Flat).Width) + 1;
        }

        // Works out where everything goes.
        public void Arrange(Graphics g, WidgetModel m)
        {
            bool photo = skin.Mouse == MousePart.Photo;
            float x = S(m.ShowMouse && photo ? 12 : m.ShowMouse || skin.Radius > 0 ? 14 : 20), left = x;
            MouseArea = BatteryArea = RectangleF.Empty;
            if (m.ShowMouse)
            {
                float w = photo ? MousePicture : DrawnMouse + (Dialled(m) ? 8 : 0);
                MouseArea = new RectangleF(x, 0, S(w), S(Height));
                x += S(w + (photo ? 8 : skin.PowerLast ? 0 : 7));
            }
            float power = m.ShowBattery ? PowerWidth(g, m) : 0, tail = 0;
            if (m.ShowBattery && skin.PowerLast) tail = S(13) + power + S(12);
            else if (m.ShowBattery)
            {
                BatteryArea = new RectangleF(x, 0, power, S(Height));
                x += power;
            }
            bool parts = x > left;
            if (parts) x += S(skin.PowerLast ? 12 : m.ShowBattery ? 16 : 6);
            divider = parts ? x : -1;
            float gap = photo ? 12 : 9, start = parts ? x + S(gap) : S(photo ? 12 : 10), at = start;
            foreach (DeviceButton b in m.Buttons)
            {
                float name = Math.Min(S(170), Width(g, b.Name, strong));
                if (skin.NamesWhenChosen) name = (name + S(8)) * b.On.Now;
                float w = S(ButtonPad * 2) + S(21) * b.On.Now + NumberWidth(g, b) + (skin.DeviceIcons ? S(9 + KindIcon) : 0) + (skin.NamesWhenChosen ? 0 : S(9)) + name;
                b.Rect = new RectangleF(at, S((Height - ButtonHeight) / 2), w, S(ButtonHeight));
                at += w + S(4);
            }
            float full = m.Buttons.Count > 0 ? at + S(tail > 0 ? 0 : skin.Radius > 0 ? 5 : 8) + tail : start + S(8) + Width(g, m.Summary, strong) + S(20) + tail;
            float compact = start + S(8) + S(m.SummaryLink == Link.None ? 0 : 22) + Math.Min(S(190), Width(g, m.Summary, strong)) + (tail > 0 ? S(8) + tail : S(22));
            float least = S(Height + NotchTop + NotchRun * 2);              // room for the notch between the round ends
            full = Math.Max(full, least);
            compact = Math.Max(least, Math.Min(compact, full));

            float now = compact + (full - compact) * m.Open;
            float line = m.Line.Length == 0 ? 0 : Width(g, m.Line, small) + S(30);
            float canvas = Math.Max(full, line) + S(Margin) * 2, extra = line > 0 ? S(LineHeight + 7) : 0;
            Canvas = new Size((int)Math.Ceiling(canvas), (int)Math.Ceiling(S(Height + NotchHeight + Margin * 2) + extra));
            float ox = (canvas - full) / 2, oy = S(Margin + NotchHeight) + (m.LineAbove ? extra : 0);
            Full = new RectangleF(ox, oy, full, S(Height));
            Pill = new RectangleF(m.Anchor < 0 ? ox : m.Anchor > 0 ? ox + full - now : ox + (full - now) / 2, oy, now, S(Height));
            Notch = new RectangleF(Pill.X + (Pill.Width - S(NotchTop)) / 2, oy - S(NotchHeight), S(NotchTop), S(NotchHeight));
            Grip = new RectangleF(Notch.X - S(NotchRun), Notch.Y - S(6), Notch.Width + S(NotchRun * 2), Notch.Height + S(11));
            lineAt = line > 0 ? new RectangleF((canvas - line) / 2, m.LineAbove ? S(Margin) : oy + S(Height + 7), line, S(LineHeight)) : RectangleF.Empty;

            if (tail > 0) BatteryArea = new RectangleF(now - S(12) - power, 0, power, S(Height));
            tailAt = tail > 0 ? Pill.Right - tail : -1;
            MouseArea.Offset(Pill.X, Pill.Y);
            BatteryArea.Offset(Pill.X, Pill.Y);
            foreach (DeviceButton b in m.Buttons) { RectangleF r = b.Rect; r.Offset(Pill.X, Pill.Y); b.Rect = r; }
            summaryX = Pill.X + start + S(8);
        }

        float divider, summaryX, tailAt;
        RectangleF lineAt;

        // The ring around the mouse needs a figure to show.
        bool Dialled(WidgetModel m) { return skin.Mouse == MousePart.Ring && m.ShowBattery && m.Level >= 0; }

        // The small sign beside the percentage. These themes show the level elsewhere, so it is only there for news.
        static bool Sign(WidgetModel m) { return m.Stale && m.Level >= 0 || m.Charge == Charge.Charging || m.Charge == Charge.Full || m.Charge == Charge.Problem; }

        float PowerWidth(Graphics g, WidgetModel m)
        {
            float words = Math.Max(Width(g, "88%", percent), Width(g, m.Percent, percent));
            if (skin.Power == PowerPart.Cell) return S(IconSize + 7) + words;
            if (skin.Power == PowerPart.Badge) return S(IconSize + 7 + 20) + words;
            float sign = Sign(m) ? S(IconSize + 6) : 0;
            if (skin.Power == PowerPart.Dots && DotFont.Has(m.Percent)) words = Math.Max(DotFont.Width("88%", S(DotPitch)), DotFont.Width(m.Percent, S(DotPitch)));
            return sign + words;
        }
        const float DotPitch = 2.5f;

        float NumberWidth(Graphics g, DeviceButton b) { return skin.Number == NumberPart.Plain ? Width(g, Number(b), strong) : S(Key); }

        static string Number(DeviceButton b) { return (b.Host + 1).ToString(CultureInfo.InvariantCulture); }

        public void Draw(Graphics g, WidgetModel m, Palette p)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            Shape.Fill(g, Grip, S(6), Color.FromArgb(2, p.Back));           // Windows gives clicks on fully clear pixels to the window behind
            Shape.Shadow(g, delegate(float grow) { return Shape.Bar(Pill, Notch, S(NotchRun), grow, S(skin.Radius)); }, p.Shadow, S(15), S(3), p.IsDark ? 0.40f : 0.24f);
            float edge = Math.Max(1, S(1));
            using (GraphicsPath bar = Shape.Bar(Pill, Notch, S(NotchRun), 0, S(skin.Radius)))
            using (GraphicsPath inner = Shape.Bar(Pill, Notch, S(NotchRun), -edge / 2, S(skin.Radius)))
            using (SolidBrush back = new SolidBrush(glass ? Palette.Fade(p.Back, skin.Glass) : p.Back))
            using (Pen rim = new Pen(p.Edge, edge))
            {
                if (glass)
                {
                    // The shadow would show through, so the bar is cut out of it first.
                    g.CompositingMode = CompositingMode.SourceCopy;
                    g.FillPath(back, bar);
                    g.CompositingMode = CompositingMode.SourceOver;
                }
                else g.FillPath(back, bar);
                g.DrawPath(rim, inner);
            }
            using (SolidBrush dot = new SolidBrush(p.IsDark || skin != Skin.Studio ? p.Ink : p.Active))
                for (int i = -1; i <= 1; i++)
                {
                    float d = S(4.4f);
                    g.FillEllipse(dot, Notch.X + Notch.Width / 2 + i * S(12) - d / 2, Notch.Y + S(9.5f) - d / 2, d, d);
                }

            if (m.ShowMouse) DrawMouse(g, m, p);
            if (m.ShowBattery) DrawBattery(g, m, p);
            if (divider > 0)
                using (Pen line = new Pen(p.Divider, Math.Max(1, S(1.2f))))
                    g.DrawLine(line, Pill.X + divider, Pill.Y + S(12), Pill.X + divider, Pill.Bottom - S(12));

            if (tailAt > 0)
                using (Pen line = new Pen(p.Divider, Math.Max(1, S(1.2f))))
                    g.DrawLine(line, tailAt, Pill.Y + S(12), tailAt, Pill.Bottom - S(12));

            using (GraphicsPath inside = Shape.Round(tailAt > 0 ? new RectangleF(Pill.X, Pill.Y, tailAt - Pill.X, Pill.Height) : Pill, skin.Radius > 0 ? S(skin.Radius) : Pill.Height / 2))
            {
                Region before = g.Clip;
                if (m.Open < 1) g.SetClip(inside);
                float buttons = m.Buttons.Count == 0 ? 0 : Math.Max(0, (m.Open - 0.25f) / 0.75f), words = 1 - Math.Min(1, m.Open / 0.4f);
                if (m.Buttons.Count == 0) words = 1;
                if (buttons > 0) DrawButtons(g, m, p, buttons);
                if (words > 0) DrawSummary(g, m, p, words);
                g.Clip = before;
            }
            if (lineAt.Width > 0) DrawLine(g, m.Line, p);
        }

        void DrawMouse(Graphics g, WidgetModel m, Palette p)
        {
            if (skin.Mouse != MousePart.Photo)
            {
                float cy = Pill.Y + Pill.Height / 2;
                Color line = Palette.Fade(p.Ink, m.MouseFaint ? 0.5f : 1);
                bool ring = Dialled(m);
                float size = S(ring ? 19 : DrawnMouse);
                RectangleF at = new RectangleF(MouseArea.X + (MouseArea.Width - size) / 2, cy - size / 2, size, size);
                Color level = m.Level < 0 ? p.Quiet : m.Level <= 0.20f && m.Charge == Charge.Discharging ? p.ForBattery((int)Math.Round(m.Level * 100)) : p.Accent;
                if (ring)
                {
                    RectangleF dial = new RectangleF(MouseArea.X, cy - MouseArea.Width / 2, MouseArea.Width, MouseArea.Width);
                    Icons.Dial(g, dial, p.Divider, Palette.Fade(level, m.Stale ? 0.55f : 1), m.Level, S(3));
                }
                bool gauge = skin.Mouse == MousePart.Gauge && m.ShowBattery && m.Level >= 0;
                Icons.Mouse(g, at, line, Palette.Fade(level, m.Stale ? 0.55f : 1), gauge ? m.Level : -1, 1.8f);
                return;
            }
            int w = (int)Math.Round(S(MousePicture));
            if (mouse == null || mouseDark != p.IsDark)
            {
                if (mouse != null) mouse.Dispose();
                mouse = Pictures.MouseAt(w, p.IsDark);
                mouseDark = p.IsDark;
            }
            float y = Pill.Y + (Pill.Height - mouse.Height) / 2 + S(0.5f);
            ColorMatrix c = new ColorMatrix();
            c.Matrix33 = m.MouseFaint ? 0.5f : 1;
            using (ImageAttributes a = new ImageAttributes())
            {
                a.SetColorMatrix(c);
                g.DrawImage(mouse, new Rectangle((int)Math.Round(MouseArea.X), (int)Math.Round(y), mouse.Width, mouse.Height), 0, 0, mouse.Width, mouse.Height, GraphicsUnit.Pixel, a);
            }
        }

        void DrawBattery(Graphics g, WidgetModel m, Palette p)
        {
            float size = S(IconSize), cy = Pill.Y + Pill.Height / 2;
            RectangleF icon = new RectangleF(BatteryArea.X, cy - size / 2, size, size);
            Color text = p.Ink, line = p.Quiet;
            float gap = S(IconSize + 7);
            if (skin.Power == PowerPart.Badge)
            {
                RectangleF badge = new RectangleF(BatteryArea.X, cy - S(14), BatteryArea.Width, S(28));
                Shape.Fill(g, badge, badge.Height / 2, Palette.Mix(p.Back, p.Accent, p.IsDark ? 0.22f : 0.15f));
                icon.X += S(10);
                gap += S(10);
                line = Palette.Mix(p.Quiet, p.Ink, 0.5f);
            }
            if (m.Level < 0) text = p.Quiet;
            else if (m.Stale) text = p.Quiet;
            else if (m.Charge != Charge.Charging && m.Charge != Charge.Full && m.Level <= 0.20f) text = p.ForBattery((int)Math.Round(m.Level * 100));

            bool small = skin.Power == PowerPart.Words || skin.Power == PowerPart.Dots;
            if (small && !Sign(m)) gap = 0;
            else if (m.Stale && m.Level >= 0) Icons.Clock(g, icon, p.Quiet, 1.9f);
            else if (m.Charge == Charge.Charging) { icon.Inflate(S(1.5f), S(1.5f)); Icons.Bolt(g, icon, Palette.Fade(p.Accent, m.Glow)); }
            else if (m.Charge == Charge.Full) Icons.Check(g, icon, p.Green, 2.8f, 1);
            else if (m.Charge == Charge.Problem) Icons.Warn(g, icon, p.Orange, 2);
            else Icons.Battery(g, icon, m.Level >= 0 && m.Level <= 0.20f ? text : line, m.Level < 0 ? p.Quiet : p.ForBattery((int)Math.Round(m.Level * 100)), m.Level);
            if (skin.Power == PowerPart.Dots && DotFont.Has(m.Percent)) { DrawDots(g, m, p, BatteryArea.X + gap, cy, text == p.Ink ? p.AccentText : text); return; }
            Text(g, m.Percent, percent, text, new RectangleF(BatteryArea.X + gap, Pill.Y, BatteryArea.Width, Pill.Height));
        }

        // Ten small lamps under digits made of dots.
        void DrawDots(Graphics g, WidgetModel m, Palette p, float x, float cy, Color c)
        {
            float pitch = S(DotPitch), top = cy - S(13), cell = DotFont.Width("88%", pitch) / 10;
            DotFont.Draw(g, m.Percent, x, top, pitch, c);
            int lit = m.Level <= 0 ? 0 : Math.Max(1, (int)Math.Round(m.Level * 10));
            for (int i = 0; i < 10; i++)
                Shape.Fill(g, new RectangleF(x + i * cell, top + pitch * 7 + S(3.5f), cell * 0.72f, S(3.6f)), S(1), i < lit ? c : p.Divider);
        }

        float Corner(RectangleF r) { return skin.ButtonRadius > 0 ? S(skin.ButtonRadius) : r.Height / 2; }

        // A key that stands up from the bar.
        void Cap(Graphics g, RectangleF r, Color c, float seen)
        {
            if (skin.Raised) Shape.Fill(g, new RectangleF(r.X, r.Y + S(1.8f), r.Width, r.Height), Corner(r), Color.FromArgb((int)(130 * seen), 0, 0, 0));
            Shape.Fill(g, r, Corner(r), Palette.Fade(c, seen));
            if (!skin.Raised) return;
            using (Pen top = new Pen(Color.FromArgb((int)(46 * seen), 255, 255, 255), Math.Max(1, S(1))))
                g.DrawLine(top, r.X + Corner(r), r.Y + S(1), r.Right - Corner(r), r.Y + S(1));
        }

        void DrawButtons(Graphics g, WidgetModel m, Palette p, float seen)
        {
            if (skin.Chips)
                foreach (DeviceButton b in m.Buttons) Cap(g, Pressed(b), Palette.Mix(p.Second, p.Ink, 0.10f * b.Hover.Now), glass ? 0.8f * seen : seen);
            else foreach (DeviceButton b in m.Buttons)
                if (!b.Chosen && b.Hover.Now > 0) Shape.Fill(g, Pressed(b), b.Rect.Height / 2, Palette.Fade(p.Second, b.Hover.Now * seen));

            DeviceButton to = m.Buttons.Find(delegate(DeviceButton b) { return b.Chosen; });
            RectangleF solidAt = RectangleF.Empty;
            if (to != null)
            {
                DeviceButton from = m.Buttons.Find(delegate(DeviceButton b) { return b.Host == m.SlideFrom; });
                RectangleF r = Pressed(to);
                if (from != null && m.Slide < 1)
                {
                    RectangleF f = from.Rect;
                    r = new RectangleF(f.X + (r.X - f.X) * m.Slide, r.Y, f.Width + (r.Width - f.Width) * m.Slide, r.Height);
                }
                if (to.Link == Link.Connected) { solidAt = r; if (skin.Chips) Cap(g, r, p.Active, seen); else Shape.Fill(g, r, r.Height / 2, Palette.Fade(p.Active, seen)); }
                else if (skin.Chips)
                {
                    Shape.Fill(g, r, Corner(r), Palette.Fade(p.Back, seen));
                    Shape.Outline(g, r, Corner(r), Palette.Fade(p.Ink, 0.85f * seen), S(1.5f));
                }
                else
                {
                    // Sent, not confirmed: an outline instead of the full colour.
                    Shape.Fill(g, r, r.Height / 2, Palette.Fade(p.Active, 0.13f * seen));
                    Shape.Outline(g, r, r.Height / 2, Palette.Fade(p.Active, 0.75f * seen), S(1.4f));
                }
            }

            foreach (DeviceButton b in m.Buttons)
            {
                RectangleF r = Pressed(b);
                float on = b.On.Now, x = r.X + S(ButtonPad), size = S(16), cy = r.Y + r.Height / 2;
                // Words turn light only as far as the dark shape has reached them.
                float covered = Math.Max(0, Math.Min(r.Right, solidAt.Right) - Math.Max(r.X, solidAt.X)) / r.Width;
                Color ink = Palette.Mix(p.Ink, p.OnActive, covered);
                RectangleF icon = new RectangleF(x - S(1), cy - size / 2, size, size);
                if (on > 0.05f)
                {
                    if (b.Link == Link.Connected) Icons.Check(g, icon, Palette.Fade(p.OnActive, seen), 2.9f, on);
                    else if (b.Link == Link.Sent) Icons.Arrow(g, icon, Palette.Fade(p.Ink, on * seen), 2.3f);
                    else if (b.Link == Link.Switching) Icons.Ring(g, icon, Palette.Fade(p.Accent, on * seen), 2.6f, m.Turn);
                    else if (b.Link == Link.Failed) Icons.Warn(g, icon, Palette.Fade(p.Red, on * seen), 2.2f);
                }
                x += S(21) * on;
                if (skin.Number == NumberPart.Plain) Text(g, Number(b), strong, Palette.Fade(ink, seen), new RectangleF(x, r.Y, r.Width, r.Height));
                else
                {
                    RectangleF key = new RectangleF(x, cy - S(Key) / 2, S(Key), S(Key));
                    if (skin.Number == NumberPart.Key) Shape.Outline(g, key, S(6), Palette.Fade(ink, 0.8f * seen), Math.Max(1, S(1.2f)));
                    else Shape.Fill(g, key, key.Height / 2, Palette.Fade(ink, 0.16f * seen));
                    Text(g, Number(b), tiny, Palette.Fade(ink, seen), new RectangleF(x + (key.Width - Width(g, Number(b), tiny)) / 2 + S(0.5f), r.Y, r.Width, r.Height));
                }
                x += NumberWidth(g, b) + S(9);
                if (skin.DeviceIcons)
                {
                    Icons.Device(g, new RectangleF(x, cy - S(KindIcon) / 2, S(KindIcon), S(KindIcon)), b.Icon, Palette.Fade(ink, seen), 1.8f);
                    x += S(KindIcon) + S(skin.NamesWhenChosen ? 8 : 9);
                }
                if (skin.NamesWhenChosen) { if (on > 0.3f) Text(g, b.Name, strong, Palette.Fade(ink, seen * (on - 0.3f) / 0.7f), new RectangleF(x, r.Y, Math.Max(1, r.Right - S(ButtonPad) - x + S(3)), r.Height)); }
                else Text(g, b.Name, strong, Palette.Fade(ink, seen), new RectangleF(x, r.Y, r.Right - S(ButtonPad) - x + S(3), r.Height));
            }
        }

        // A pressed button gives way a little.
        RectangleF Pressed(DeviceButton b)
        {
            RectangleF r = b.Rect;
            float d = b.Press.Now * S(1.6f);
            r.Inflate(-d, -d);
            return r;
        }

        void DrawSummary(Graphics g, WidgetModel m, Palette p, float seen)
        {
            float x = summaryX, size = S(16), cy = Pill.Y + Pill.Height / 2;
            RectangleF icon = new RectangleF(x - S(1), cy - size / 2, size, size);
            if (m.SummaryLink == Link.Connected) Icons.Check(g, icon, Palette.Fade(p.Accent, seen), 2.9f, 1);
            else if (m.SummaryLink == Link.Sent) Icons.Arrow(g, icon, Palette.Fade(p.Quiet, seen), 2.3f);
            else if (m.SummaryLink == Link.Switching) Icons.Ring(g, icon, Palette.Fade(p.Accent, seen), 2.6f, m.Turn);
            else if (m.SummaryLink == Link.Failed) Icons.Warn(g, icon, Palette.Fade(p.Red, seen), 2.2f);
            if (m.SummaryLink != Link.None) x += S(22);
            Text(g, m.Summary, strong, Palette.Fade(m.SummaryLink == Link.Connected ? p.Ink : p.Quiet, seen), new RectangleF(x, Pill.Y, Math.Max(1, (tailAt > 0 ? tailAt + S(12) : Pill.Right) - S(18) - x), Pill.Height));
        }

        void DrawLine(Graphics g, string line, Palette p)
        {
            Shape.Shadow(g, lineAt, lineAt.Height / 2, p.Shadow, S(9), S(2), 0.18f);
            Shape.Fill(g, lineAt, lineAt.Height / 2, p.Second);
            Shape.Outline(g, lineAt, lineAt.Height / 2, p.Divider, Math.Max(1, S(1)));
            Text(g, line, small, p.Ink, new RectangleF(lineAt.X + S(15), lineAt.Y, lineAt.Width, lineAt.Height));
        }

        void Text(Graphics g, string text, Font f, Color c, RectangleF r)
        {
            using (SolidBrush b = new SolidBrush(c)) g.DrawString(text, f, b, r, Flat);
        }
    }
}
