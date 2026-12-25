// Studio: colours, sizes, type and icons. Everything the design is made of is here.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using Microsoft.Win32;

namespace MouseSwitcher
{
    public class Palette
    {
        public bool IsDark;
        public Color Back, Second, Active, Ink, Quiet, Accent, AccentText, Divider, OnActive, Shadow, Edge;
        public Color Green, Amber, Orange, Red;

        public static readonly Palette Light = Make(false, 0xFFF8F0, 0xF5EBE0, 0x452619, 0x321C14, 0x856B5C, 0xD97742, 0xA84B1C, 0xDFCBBB, 0xFFFFFF, 0x5A3420, 0xEFE0D2,
            0x5F7F4C, 0xB07A1E, 0xD2622A, 0xBF3B2B);
        public static readonly Palette Dark = Make(true, 0x1C1917, 0x292524, 0xE7B89B, 0xFAF5EF, 0xBDA99D, 0xF28C52, 0xF28C52, 0x443B36, 0x211A16, 0x000000, 0x332D29,
            0x9DBB86, 0xE3B35C, 0xF28C52, 0xF0776A);

        static Palette Make(bool dark, params int[] c)
        {
            Palette p = new Palette();
            p.IsDark = dark;
            p.Back = Rgb(c[0]); p.Second = Rgb(c[1]); p.Active = Rgb(c[2]); p.Ink = Rgb(c[3]); p.Quiet = Rgb(c[4]);
            p.Accent = Rgb(c[5]); p.AccentText = Rgb(c[6]); p.Divider = Rgb(c[7]); p.OnActive = Rgb(c[8]); p.Shadow = Rgb(c[9]); p.Edge = Rgb(c[10]);
            p.Green = Rgb(c[11]); p.Amber = Rgb(c[12]); p.Orange = Rgb(c[13]); p.Red = Rgb(c[14]);
            return p;
        }

        // The other themes give fewer colours; the rest follows from them, kept readable on their background.
        public static Palette From(bool dark, int back, int ink, int active, int onActive, int chip, int accent, int line)
        {
            Palette p = Make(dark, back, chip, active, ink, 0, accent, 0, line, onActive, dark ? 0x000000 : 0x1B2430, 0,
                dark ? 0x9DBB86 : 0x5F7F4C, dark ? 0xE3B35C : 0xB07A1E, dark ? 0xF28C52 : 0xD2622A, dark ? 0xF0776A : 0xBF3B2B);
            p.Quiet = Readable(Mix(p.Ink, p.Back, 0.32f), p.Back, 4.5);
            p.AccentText = Readable(p.Accent, p.Back, 4.5);
            p.Edge = Mix(p.Back, p.Divider, 0.8f);
            p.Green = Readable(p.Green, p.Back, 3); p.Amber = Readable(p.Amber, p.Back, 4.5);
            p.Orange = Readable(p.Orange, p.Back, 4.5); p.Red = Readable(p.Red, p.Back, 4.5);
            return p;
        }

        // How far apart two colours are to the eye: 1 (the same) to 21 (black on white).
        public static double Contrast(Color a, Color b)
        {
            double x = Light01(a), y = Light01(b);
            return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
        }

        static double Light01(Color c) { return 0.2126 * Part(c.R) + 0.7152 * Part(c.G) + 0.0722 * Part(c.B); }
        static double Part(int v) { double d = v / 255.0; return d <= 0.03928 ? d / 12.92 : Math.Pow((d + 0.055) / 1.055, 2.4); }

        // The same colour, moved towards black or white until it can be read on `back`.
        public static Color Readable(Color c, Color back, double wanted)
        {
            Color to = Light01(back) > 0.4 ? Color.Black : Color.White;
            for (int i = 0; i <= 20; i++)
            {
                Color t = Mix(c, to, i / 20f);
                if (Contrast(t, back) >= wanted) return t;
            }
            return to;
        }

        static Color Rgb(int v) { return Color.FromArgb(v >> 16 & 255, v >> 8 & 255, v & 255); }

        public static Palette For(ThemeChoice choice)
        {
            return For(Skin.Studio, choice);
        }

        public static Palette For(Skin skin, ThemeChoice choice)
        {
            bool dark = choice == ThemeChoice.Dark || choice == ThemeChoice.Original && skin.OriginalIsDark || choice == ThemeChoice.System && SystemIsDark();
            return dark ? skin.Dark : skin.Light;
        }

        public static bool SystemIsDark()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                    return k != null && k.GetValue("AppsUseLightTheme") is int && (int)k.GetValue("AppsUseLightTheme") == 0;
            }
            catch (Exception) { return false; }
        }

        // 51 to 100 calm, 21 to 50 amber, 11 to 20 orange, 0 to 10 red.
        public Color ForBattery(int percent)
        {
            return percent > 50 ? Green : percent > 20 ? Amber : percent > 10 ? Orange : Red;
        }

        public static Color Fade(Color c, float amount) { return Color.FromArgb((int)(c.A * Math.Max(0, Math.Min(1, amount))), c); }

        public static Color Mix(Color a, Color b, float t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }
    }

    public enum MousePart { Photo, Outline, Ring, Gauge }       // how the mouse is drawn; ring and gauge also show its charge
    public enum PowerPart { Cell, Badge, Words, Dots }          // how the percentage is drawn
    public enum NumberPart { Plain, Key, Dot }

    // One of the six themes: its colours and how the bar is put together.
    // A theme only draws. It never touches pairing and never sends anything to the mouse.
    public class Skin
    {
        public readonly string Id, Name;
        public readonly bool OriginalIsDark;
        public readonly Palette Light, Dark;
        public float Radius, ButtonRadius;          // 0: fully round ends
        public MousePart Mouse = MousePart.Outline;
        public PowerPart Power = PowerPart.Cell;
        public NumberPart Number = NumberPart.Plain;
        public bool Chips = true;                   // each device has its own shape, also when it isn't chosen
        public bool DeviceIcons, NamesWhenChosen, PowerLast, Raised;
        public float Glass = 1;                     // below 1: the desktop shines through the bar
        public Color SkyA, SkyB, SkyC;              // the backdrop in the settings preview

        Skin(string id, string name, bool originalIsDark, Palette light, Palette dark, int a, int b, int c)
        {
            Id = id; Name = name; OriginalIsDark = originalIsDark; Light = light; Dark = dark;
            SkyA = Rgb(a); SkyB = Rgb(b); SkyC = Rgb(c);
        }

        static Color Rgb(int v) { return Color.FromArgb(v >> 16 & 255, v >> 8 & 255, v & 255); }

        // A full battery in the theme's own green.
        static Palette Greener(Palette p) { p.Green = p.Accent; return p; }

        public static readonly Skin Graphite = new Skin("graphite", "Graphite", true,
            Greener(Palette.From(false, 0xF4F7FB, 0x192435, 0x125AE0, 0xFFFFFF, 0xE7ECF3, 0x007D62, 0xBBC4D0)),
            Greener(Palette.From(true, 0x161B23, 0xF1F5FF, 0x145BE9, 0xFFFFFF, 0x2A313C, 0x4CE7AE, 0x424E5C)), 0x0C1727, 0x375984, 0x0D1A2F)
            { Radius = 14, ButtonRadius = 8, Number = NumberPart.Key };
        public static readonly Skin Iris = new Skin("iris", "Iris", true,
            Palette.From(false, 0xF6F1FF, 0x332551, 0x5A3689, 0xFFFFFF, 0xEAE1F9, 0x8246B0, 0xD7C4EC),
            Palette.From(true, 0x271E30, 0xFBF6FF, 0xCCB4FF, 0x241639, 0x45374D, 0xC6AAFE, 0x594962), 0x2B193D, 0x9165BA, 0x432865)
            { Mouse = MousePart.Ring, Power = PowerPart.Words, Number = NumberPart.Dot };
        public static readonly Skin Porcelain = new Skin("porcelain", "Porcelain", false,
            Greener(Palette.From(false, 0xFFFEFA, 0x25352E, 0x075844, 0xFFFFFF, 0xF2F5F1, 0x08715D, 0xCFDCD6)),
            Greener(Palette.From(true, 0x152824, 0xEBFCF4, 0xA3E8CC, 0x153D32, 0x223F34, 0x99F3C9, 0x3B6053)), 0x183F33, 0x668E7E, 0x0E584D)
            { Radius = 14, ButtonRadius = 8, Power = PowerPart.Badge, PowerLast = true };
        public static readonly Skin Glacier = new Skin("glacier", "Glacier", false,
            Palette.From(false, 0xD4EEFF, 0x061D4C, 0x092D63, 0xFFFFFF, 0xBDDFFB, 0x169BE9, 0x82BCEA),
            Palette.From(true, 0x102E51, 0xE9FAFF, 0x90DDFF, 0x091F39, 0x1C416C, 0x4FCBFF, 0x336CA4), 0x0B3183, 0x218CB8, 0x083794)
            { Mouse = MousePart.Gauge, Power = PowerPart.Words, DeviceIcons = true, NamesWhenChosen = true, Glass = 0.88f };
        public static readonly Skin Studio = new Skin("studio", "Studio", false, Palette.Light, Palette.Dark, 0x45251B, 0xB16C43, 0x774431)
            { Mouse = MousePart.Photo, Chips = false };
        public static readonly Skin Signal = new Skin("signal", "Signal", true,
            Palette.From(false, 0xF7F4EF, 0x1D1D1F, 0xFF8B24, 0x1C150A, 0xE3DFD7, 0xB0420D, 0xC1BCB2),
            Palette.From(true, 0x161616, 0xF7F4EF, 0xFF8A1A, 0x171209, 0x343434, 0xFF8640, 0x515151), 0x121212, 0x794324, 0x090909)
            { Radius = 14, ButtonRadius = 9, Power = PowerPart.Dots, DeviceIcons = true, Raised = true };

        public static readonly Skin[] All = { Graphite, Iris, Porcelain, Glacier, Studio, Signal };

        // Studio when the name is unknown, so an old or damaged settings file still starts.
        public static Skin Find(string id)
        {
            foreach (Skin s in All) if (s.Id == id) return s;
            return Studio;
        }

        public static bool Known(string id) { foreach (Skin s in All) if (s.Id == id) return true; return false; }
    }

    public static class Typeface
    {
        // Windows 11's own typeface, then Windows 10's. The others are for a PC without either.
        static readonly string[] Strong = { "Segoe UI Variable Text Semibold", "Segoe UI Variable Text Semibo", "Segoe UI Semibold", "Inter SemiBold", "Inter Semi Bold" };
        static readonly string[] Plain = { "Segoe UI Variable Text", "Segoe UI", "Inter", "Inter Regular" };
        static FontFamily strong, plain;

        public static Font Semibold(float pixels) { return new Font(strong ?? (strong = First(Strong)), pixels, FontStyle.Regular, GraphicsUnit.Pixel); }
        public static Font Regular(float pixels) { return new Font(plain ?? (plain = First(Plain)), pixels, FontStyle.Regular, GraphicsUnit.Pixel); }

        static FontFamily First(string[] names)
        {
            foreach (string n in names)
            {
                try
                {
                    FontFamily f = new FontFamily(n);
                    if (f.Name.StartsWith(n.Substring(0, 5), StringComparison.OrdinalIgnoreCase) && f.IsStyleAvailable(FontStyle.Regular)) return f;
                }
                catch (ArgumentException) { }
            }
            return FontFamily.GenericSansSerif;
        }
    }

    // Line icons on a 24 by 24 grid, drawn at any size.
    public static class Icons
    {
        public static void Bolt(Graphics g, RectangleF r, Color c)
        {
            using (GraphicsPath p = new GraphicsPath())
            using (SolidBrush b = new SolidBrush(c))
            using (Pen soft = Line(c, r, 1.2f))
            {
                p.AddPolygon(new[] { P(r, 14.6f, 2.6f), P(r, 4.8f, 13.6f), P(r, 11.2f, 13.6f), P(r, 9.2f, 21.4f), P(r, 19.4f, 9.9f), P(r, 13f, 9.9f) });
                g.FillPath(b, p);
                g.DrawPath(soft, p);
            }
        }

        public static void Check(Graphics g, RectangleF r, Color c, float width, float drawn)
        {
            PointF a = P(r, 5, 12.6f), b = P(r, 10, 17.4f), d = P(r, 19.4f, 7.4f);
            if (drawn <= 0) return;
            using (Pen p = Line(c, r, width))
            {
                float first = Math.Min(1, drawn / 0.35f), second = Math.Max(0, (drawn - 0.35f) / 0.65f);
                if (second <= 0) g.DrawLine(p, a, Lerp(a, b, first));
                else g.DrawLines(p, new[] { a, b, Lerp(b, d, second) });
            }
        }

        public static void Arrow(Graphics g, RectangleF r, Color c, float width)
        {
            using (Pen p = Line(c, r, width))
            {
                g.DrawLine(p, P(r, 4.5f, 12), P(r, 19, 12));
                g.DrawLines(p, new[] { P(r, 13, 6), P(r, 19, 12), P(r, 13, 18) });
            }
        }

        public static void Warn(Graphics g, RectangleF r, Color c, float width)
        {
            using (Pen p = Line(c, r, width))
            {
                g.DrawEllipse(p, r.X + r.Width * 3 / 24, r.Y + r.Height * 3 / 24, r.Width * 18 / 24, r.Height * 18 / 24);
                g.DrawLine(p, P(r, 12, 7.6f), P(r, 12, 12.6f));
                g.DrawLine(p, P(r, 12, 16.3f), P(r, 12, 16.4f));
            }
        }

        public static void Clock(Graphics g, RectangleF r, Color c, float width)
        {
            using (Pen p = Line(c, r, width))
            {
                g.DrawEllipse(p, r.X + r.Width * 3 / 24, r.Y + r.Height * 3 / 24, r.Width * 18 / 24, r.Height * 18 / 24);
                g.DrawLines(p, new[] { P(r, 12, 7.4f), P(r, 12, 12.4f), P(r, 15.4f, 14.4f) });
            }
        }

        // Three quarters of a ring, turned by `turn` (0 to 1).
        public static void Ring(Graphics g, RectangleF r, Color c, float width, float turn)
        {
            using (Pen p = Line(c, r, width))
                g.DrawArc(p, r.X + r.Width * 4 / 24, r.Y + r.Height * 4 / 24, r.Width * 16 / 24, r.Height * 16 / 24, turn * 360 - 90, 260);
        }

        // An upright-lying cell filled to the level the mouse gave.
        public static void Battery(Graphics g, RectangleF r, Color line, Color fill, float level)
        {
            RectangleF body = new RectangleF(r.X + r.Width * 1.5f / 24, r.Y + r.Height * 6.5f / 24, r.Width * 18 / 24, r.Height * 11 / 24);
            using (Pen p = Line(line, r, 1.8f))
            {
                using (GraphicsPath shell = Shape.Round(body, r.Width * 3.2f / 24)) g.DrawPath(p, shell);
                g.DrawLine(p, P(r, 22.6f, 10.6f), P(r, 22.6f, 13.4f));
            }
            if (level <= 0) return;
            float gap = r.Width * 2.5f / 24, full = body.Width - gap * 2;
            RectangleF inside = new RectangleF(body.X + gap, body.Y + gap, Math.Max(r.Width * 1.8f / 24, full * Math.Min(1, level)), body.Height - gap * 2);
            using (SolidBrush b = new SolidBrush(fill))
            using (GraphicsPath cell = Shape.Round(inside, Math.Min(inside.Width, inside.Height) / 3.2f)) g.FillPath(b, cell);
        }

        // The mouse seen from above. `level` below 0: only its outline. Otherwise it fills up like a glass.
        public static void Mouse(Graphics g, RectangleF r, Color line, Color fill, float level, float width)
        {
            RectangleF body = new RectangleF(r.X + r.Width * 5.6f / 24, r.Y + r.Height * 2.4f / 24, r.Width * 12.8f / 24, r.Height * 19.2f / 24);
            using (GraphicsPath p = Shape.Round(body, body.Width / 2))
            using (Pen pen = Line(line, r, width))
            {
                if (level > 0)
                {
                    Region before = g.Clip;
                    g.SetClip(p, CombineMode.Intersect);
                    float h = body.Height * Math.Min(1, level);
                    using (SolidBrush b = new SolidBrush(fill)) g.FillRectangle(b, body.X, body.Bottom - h, body.Width, h);
                    g.Clip = before;
                }
                g.DrawPath(pen, p);
                g.DrawLine(pen, P(r, 12, 6.4f), P(r, 12, 9.6f));
            }
        }

        // A ring that is closed as far as the mouse is charged.
        public static void Dial(Graphics g, RectangleF r, Color track, Color c, float level, float width)
        {
            r.Inflate(-width / 2, -width / 2);
            using (Pen under = new Pen(track, width)) g.DrawEllipse(under, r);
            if (level <= 0) return;
            using (Pen p = new Pen(c, width))
            {
                p.StartCap = p.EndCap = LineCap.Round;
                g.DrawArc(p, r, -90, Math.Max(4, 360 * Math.Min(1, level)));
            }
        }

        public static readonly string[] Kinds = { "pc", "mac", "phone", "tab", "usb" };

        public static void Device(Graphics g, RectangleF r, string kind, Color c, float width)
        {
            using (Pen p = Line(c, r, width))
            {
                if (kind == "mac") { Box(g, p, r, 4.5f, 5, 15, 11, 1.6f); g.DrawLine(p, P(r, 2, 19.4f), P(r, 22, 19.4f)); }
                else if (kind == "phone") { Box(g, p, r, 6.6f, 2.4f, 10.8f, 19.2f, 2.2f); g.DrawLine(p, P(r, 11, 18.4f), P(r, 13, 18.4f)); }
                else if (kind == "tab") { Box(g, p, r, 2, 4.6f, 20, 14.8f, 1.8f); g.DrawLine(p, P(r, 18.8f, 11.9f), P(r, 18.8f, 12.1f)); }
                else if (kind == "usb")
                {
                    g.DrawLines(p, new[] { P(r, 6.6f, 12.2f), P(r, 6.6f, 3.2f), P(r, 17.4f, 3.2f), P(r, 17.4f, 12.2f) });
                    Box(g, p, r, 3.8f, 12.2f, 16.4f, 8.6f, 1.6f);
                    g.DrawLine(p, P(r, 10, 7.1f), P(r, 10, 7.9f));
                    g.DrawLine(p, P(r, 14, 7.1f), P(r, 14, 7.9f));
                }
                else { Box(g, p, r, 2, 3.6f, 20, 12.8f, 1.8f); g.DrawLine(p, P(r, 12, 16.4f), P(r, 12, 20.4f)); g.DrawLine(p, P(r, 8, 20.6f), P(r, 16, 20.6f)); }
            }
        }

        // The settings pages' own marks.
        public static void Page(Graphics g, RectangleF r, int page, Color c)
        {
            const float w = 1.8f;
            using (Pen p = Line(c, r, w))
            {
                if (page == 0)
                {
                    g.DrawEllipse(p, r.X + r.Width * 2.5f / 24, r.Y + r.Height * 2.5f / 24, r.Width * 19 / 24, r.Height * 19 / 24);
                    foreach (PointF d in new[] { P(r, 8, 9), P(r, 13, 7), P(r, 16.8f, 11) }) g.DrawLine(p, d, new PointF(d.X + 0.1f, d.Y));
                    g.DrawArc(p, r.X + r.Width * 9 / 24, r.Y + r.Height * 13 / 24, r.Width * 7 / 24, r.Height * 7 / 24, 150, 150);
                }
                else if (page == 1) { Box(g, p, r, 2, 4, 15, 11, 1.6f); g.DrawLine(p, P(r, 6, 19.5f), P(r, 11, 19.5f)); g.DrawLine(p, P(r, 9.4f, 15), P(r, 9.4f, 19.5f)); Box(g, p, r, 14.5f, 9.5f, 7.5f, 11, 1.6f); }
                else if (page == 2)
                    for (int i = 0; i < 3; i++)
                    {
                        float y = 6 + 6 * i, x = i == 1 ? 7 : 14;
                        g.DrawLine(p, P(r, 3, y), P(r, x, y));
                        g.DrawLine(p, P(r, x + 4, y), P(r, 21, y));
                        Box(g, p, r, x, y - 2, 4, 4, 1);
                    }
                else if (page == 3) Battery(g, r, c, c, 0.6f);
                else
                    for (int i = 0; i < 3; i++)
                    {
                        float y = 8 + 4.5f * i;
                        if (i == 0) g.DrawPolygon(p, new[] { P(r, 3, y), P(r, 12, y - 5), P(r, 21, y), P(r, 12, y + 5) });
                        else g.DrawLines(p, new[] { P(r, 3, y), P(r, 12, y + 5), P(r, 21, y) });
                    }
            }
        }

        static void Box(Graphics g, Pen p, RectangleF r, float x, float y, float w, float h, float round)
        {
            using (GraphicsPath b = Shape.Round(new RectangleF(r.X + r.Width * x / 24, r.Y + r.Height * y / 24, r.Width * w / 24, r.Height * h / 24), r.Width * round / 24)) g.DrawPath(p, b);
        }

        static Pen Line(Color c, RectangleF r, float width)
        {
            Pen p = new Pen(c, width * r.Width / 24);
            p.StartCap = p.EndCap = LineCap.Round;
            p.LineJoin = LineJoin.Round;
            return p;
        }

        static PointF P(RectangleF r, float x, float y) { return new PointF(r.X + r.Width * x / 24, r.Y + r.Height * y / 24); }
        static PointF Lerp(PointF a, PointF b, float t) { return new PointF(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t); }
    }

    public static class Shape
    {
        public static GraphicsPath Round(RectangleF r, float radius)
        {
            float d = Math.Max(0.1f, Math.Min(radius * 2, Math.Min(r.Width, r.Height)));
            GraphicsPath p = new GraphicsPath();
            p.AddArc(r.Left, r.Top, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        // The bar with its notch as one outline. `notch` is the notch's flat top, reaching down to the bar;
        // its sides run out over `run`. `grow` moves the whole outline outwards.
        public static GraphicsPath Bar(RectangleF bar, RectangleF notch, float run, float grow) { return Bar(bar, notch, run, grow, 0); }

        // `radius` 0: fully round ends.
        public static GraphicsPath Bar(RectangleF bar, RectangleF notch, float run, float grow, float radius)
        {
            bar.Inflate(grow, grow);
            float d = bar.Height, l = notch.Left - grow, r = notch.Right + grow, up = notch.Top - grow, bend = run * 0.6f;
            GraphicsPath p = new GraphicsPath();
            bool round = radius <= 0 || radius + grow >= d / 2;
            float c = round ? d : Math.Max(0.1f, (radius + grow) * 2);
            if (round) p.AddArc(bar.Left, bar.Top, d, d, 90, 180);
            else { p.AddArc(bar.Left, bar.Bottom - c, c, c, 90, 90); p.AddArc(bar.Left, bar.Top, c, c, 180, 90); }
            p.AddBezier(l - run, bar.Top, l - run + bend, bar.Top, l - bend, up, l, up);
            p.AddBezier(r, up, r + bend, up, r + run - bend, bar.Top, r + run, bar.Top);
            if (round) p.AddArc(bar.Right - d, bar.Top, d, d, 270, 180);
            else { p.AddArc(bar.Right - c, bar.Top, c, c, 270, 90); p.AddArc(bar.Right - c, bar.Bottom - c, c, c, 0, 90); }
            p.CloseFigure();
            return p;
        }

        public static void Fill(Graphics g, RectangleF r, float radius, Color c)
        {
            if (c.A == 0 || r.Width < 1 || r.Height < 1) return;
            using (GraphicsPath p = Round(r, radius))
            using (SolidBrush b = new SolidBrush(c)) g.FillPath(b, p);
        }

        public static void Outline(Graphics g, RectangleF r, float radius, Color c, float width)
        {
            if (c.A == 0) return;
            r.Inflate(-width / 2, -width / 2);
            using (GraphicsPath p = Round(r, radius - width / 2))
            using (Pen line = new Pen(c, width)) g.DrawPath(line, p);
        }

        // A soft shadow from many faint layers.
        public static void Shadow(Graphics g, RectangleF r, float radius, Color c, float size, float drop, float strength)
        {
            Shadow(g, delegate(float grow) { RectangleF s = r; s.Inflate(grow, grow); return Round(s, radius + grow); }, c, size, drop, strength);
        }

        public static void Shadow(Graphics g, Func<float, GraphicsPath> shape, Color c, float size, float drop, float strength)
        {
            int layers = Math.Max(6, (int)size);
            for (int i = layers; i >= 1; i--)
            {
                float out_ = size * i / layers, t = 1 - (float)i / (layers + 1);
                using (GraphicsPath p = shape(out_))
                using (Matrix down = new Matrix(1, 0, 0, 1, 0, drop))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(Math.Max(1, (int)Math.Round(255 * strength * t * 2 / layers)), c)))
                {
                    p.Transform(down);
                    g.FillPath(b, p);
                }
            }
        }
    }

    public static class Pictures
    {
        // Studio's mouse picture, with its own shadow. The dark one is a little lighter, so it shows on the dark bar.
        static Bitmap Mouse(bool dark)
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(dark ? "mouse-dark.png" : "mouse.png"))
            using (Bitmap b = new Bitmap(s)) return new Bitmap(b);
        }

        // A clean smaller copy: shrunk in halves first, so fine lines don't break up.
        public static Bitmap MouseAt(int width, bool dark)
        {
            Bitmap from = Mouse(dark);
            int height = (int)Math.Round((double)width * from.Height / from.Width);
            while (from.Width > width * 2)
            {
                Bitmap half = Resize(from, from.Width / 2, from.Height / 2);
                from.Dispose();
                from = half;
            }
            Bitmap done = Resize(from, width, height);
            from.Dispose();
            return done;
        }

        static Bitmap Resize(Bitmap b, int w, int h)
        {
            Bitmap r = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(r))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(b, new Rectangle(0, 0, w, h), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel);
            }
            return r;
        }
    }

    // Digits made of dots, for the Signal theme. Seven rows of five.
    public static class DotFont
    {
        const string Order = "0123456789%-";
        static readonly string[] Rows = {
            "01110 10001 10011 10101 11001 10001 01110", "00100 01100 00100 00100 00100 00100 01110", "01110 10001 00001 00010 00100 01000 11111",
            "11111 00010 00100 00010 00001 10001 01110", "00010 00110 01010 10010 11111 00010 00010", "11111 10000 11110 00001 00001 10001 01110",
            "00110 01000 10000 11110 10001 10001 01110", "11111 00001 00010 00100 01000 01000 01000", "01110 10001 10001 01110 10001 10001 01110",
            "01110 10001 10001 01111 00001 00010 01100", "11000 11001 00010 00100 01000 10011 00011", "00000 00000 00000 11111 00000 00000 00000" };

        // False for text it has no dots for, such as "Low".
        public static bool Has(string text) { foreach (char c in text) if (Order.IndexOf(c) < 0) return false; return text.Length > 0; }

        public static float Width(string text, float pitch) { return (text.Length * 6 - 1) * pitch; }

        public static void Draw(Graphics g, string text, float x, float y, float pitch, Color c)
        {
            float d = pitch * 0.92f;
            using (SolidBrush b = new SolidBrush(c))
                foreach (char ch in text)
                {
                    string[] rows = Rows[Order.IndexOf(ch)].Split(' ');
                    for (int j = 0; j < 7; j++)
                        for (int i = 0; i < 5; i++)
                            if (rows[j][i] == '1') g.FillEllipse(b, x + i * pitch, y + j * pitch, d, d);
                    x += 6 * pitch;
                }
        }
    }

    // One number that moves smoothly to where it should be.
    public class Glide
    {
        float from, to;
        int start, length;
        bool set;

        public float Target { get { return to; } }
        public bool Moving { get { return length > 0 && unchecked(Environment.TickCount - start) < length; } }

        public float Now
        {
            get
            {
                if (length <= 0) return to;
                float t = unchecked(Environment.TickCount - start) / (float)length;
                if (t >= 1) return to;
                t = 1 - (1 - t) * (1 - t) * (1 - t);                // quick to answer, gentle to stop
                return from + (to - from) * t;
            }
        }

        public void Go(float target, int ms)
        {
            if (set && target == to) return;
            from = set ? Now : target;
            to = target;
            length = set ? ms : 0;
            start = Environment.TickCount;
            set = true;
        }
    }
}
