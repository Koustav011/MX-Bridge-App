// The toolbar's window: what it does when the mouse moves, a button is clicked,
// or Windows has news. Drawing is in WidgetView, mouse talk in Mouse.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MouseSwitcher
{
    public class WidgetForm : Form
    {
        const int WmInput = 0x00FF, WmDeviceChange = 0x0219, WmHotKey = 0x0312, WmDpiChanged = 0x02E0;
        const int MoveMs = 230, HoverMs = 140, PressMs = 90;

        readonly MouseFinder finder;
        readonly Settings settings;
        internal readonly Prefs prefs;
        internal readonly Status status;
        internal readonly WidgetModel model = new WidgetModel();
        internal WidgetView view;
        internal Palette palette;
        internal BatteryReading battery;             // the newest reading, or the last known one
        readonly AlertGate gate = new AlertGate();
        readonly StillHereCheck stillHere = new StillHereCheck();
        readonly System.Windows.Forms.Timer clock = new System.Windows.Forms.Timer();
        readonly System.Windows.Forms.Timer frames = new System.Windows.Forms.Timer();
        readonly System.Windows.Forms.Timer collapse = new System.Windows.Forms.Timer();
        readonly ToolTip tip = new ToolTip();
        readonly Dictionary<IntPtr, int> productOf = new Dictionary<IntPtr, int>();
        readonly Glide open = new Glide(), slide = new Glide(), shownPercent = new Glide(), fade = new Glide();
        readonly string machine;

        BatteryListener listener;
        NotifyIcon tray;
        ControlCenter settingsForm;
        Bitmap frame;                                // what is on the screen now
        float dpi;
        Point pillAt;                                // top left of the full bar on the screen
        int mouseProduct = -1;
        internal bool busy;                          // one mouse conversation at a time
        internal int switchingTo = -1;
        int queued = -1;                             // clicked while the battery was being read
        internal int failedHost = -1;
        DateTime failedUntil = DateTime.MinValue;
        DateTime lastMoved = DateTime.MinValue, lastLook = DateTime.MinValue, ignoreMovesUntil = DateTime.MinValue, lookAt = DateTime.MaxValue;
        DateTime glowUntil = DateTime.MinValue, trayUntil = DateTime.MaxValue;
        internal string message = "";
        DateTime messageUntil = DateTime.MinValue;
        int hovered = -1, held = -1;
        Point pressedAt, pillAtPress;
        bool pressed, pulled;                        // on the bar; pulled away from where it was pressed
        bool moving, dragging, menuOpen;             // holding the notch; and the bar has moved with it
        string tipText = "";
        readonly bool[] taken = new bool[3];         // shortcuts another program already has

        public WidgetForm(IPortFinder ports, Settings settings, string machine)
        {
            finder = new MouseFinder(ports);
            this.settings = settings;
            this.machine = machine;
            prefs = new Prefs(settings);
            status = settings.Recall();
            battery = BatteryReading.Load(settings.Get("battery"));
            gate.Told = settings.GetInt("told", 0);
            gate.WasCharging = settings.GetInt("wascharging", 0) == 1;
            mouseProduct = settings.GetInt("product", -1);
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) dpi = g.DpiX;

            Text = "Mouse Switcher";                 // never shown. Version 2.1 looks for this title when you go back to it
            FormBorderStyle = FormBorderStyle.None;
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = prefs.OnTop;

            tip.ShowAlways = true;                   // the bar is never the active window
            tip.InitialDelay = 450;
            tip.AutoPopDelay = 12000;
            clock.Interval = 1000;
            clock.Tick += delegate { Tick(); };
            frames.Interval = 15;
            frames.Tick += delegate { if (!Moving()) frames.Stop(); Present(); };
            collapse.Tick += delegate { MaybeCollapse(); };
            prefs.Changed += Apply;
            open.Go(prefs.Compact ? 0 : 1, 0);
            slide.Go(1, 0);
            Apply();
        }

        // ---- the window itself ----

        // Never takes the keyboard away from the window you are working in.
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams p = base.CreateParams;
                p.ExStyle |= 0x08000000 | 0x00000080;               // no-activate, tool window
                if (Program.OnWindows) p.ExStyle |= 0x00080000;     // layered: soft edges and shadow
                return p;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (!Program.OnWindows) return;
            int d = Native.WindowDpi(Handle);
            if (d > 0 && d != (int)dpi) { dpi = d; Rescale(); }
            // Tells us when the Logitech mouse itself moves here, without asking it anything.
            Native.RawInputDevice[] raw = new Native.RawInputDevice[1];
            raw[0].UsagePage = 1;
            raw[0].Usage = 2;
            raw[0].Flags = 0x100;                                   // also while in the background
            raw[0].Window = Handle;
            Native.RegisterRawInputDevices(raw, 1, (uint)Marshal.SizeOf(typeof(Native.RawInputDevice)));
            Shortcuts();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            SystemEvents.DisplaySettingsChanged += ScreenChanged;
            SystemEvents.PowerModeChanged += PowerChanged;
            SystemEvents.UserPreferenceChanged += WindowsLookChanged;
            fade.Go(0, 0);
            fade.Go(1, Lively() ? 260 : 0);
            clock.Start();
            Animate();
            Look();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            SystemEvents.DisplaySettingsChanged -= ScreenChanged;
            SystemEvents.PowerModeChanged -= PowerChanged;
            SystemEvents.UserPreferenceChanged -= WindowsLookChanged;
            StopListening();
            clock.Dispose();
            frames.Dispose();
            collapse.Dispose();
            tip.Dispose();
            if (tray != null) { tray.Visible = false; tray.Dispose(); }
            if (settingsForm != null) settingsForm.Close();
            base.OnFormClosed(e);
        }

        void ScreenChanged(object sender, EventArgs e) { OnUi(Refit); }
        void WindowsLookChanged(object sender, UserPreferenceChangedEventArgs e) { OnUi(Apply); }

        // After sleep, Bluetooth needs a moment before it is worth asking.
        void PowerChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Suspend) OnUi(StopListening);
            if (e.Mode == PowerModes.Resume) OnUi(delegate { productOf.Clear(); lookAt = Clock.Now.AddSeconds(4); });
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WmInput) ReadRawInput(m.LParam);
            else if (m.Msg == WmDeviceChange && status.Place != Place.Here
                     && Clock.Now > ignoreMovesUntil && (Clock.Now - lastLook).TotalSeconds > 10) Look();
            else if (m.Msg == WmHotKey) SwitchTo((int)m.WParam - 1);
            else if (m.Msg == WmDpiChanged) { dpi = (int)m.WParam & 0xFFFF; Rescale(); Rebuild(); return; }
            base.WndProc(ref m);
        }

        // Settings changed, or Windows' own look did.
        void Apply()
        {
            palette = Palette.For(prefs.Skin, prefs.Theme);
            Solid = Program.OnWindows && (SystemInformation.HighContrast || !Native.SeeThroughOn());
            if (view == null || view.Skin != prefs.Skin || view.Glass != (prefs.Skin.Glass < 1 && !Solid) || Math.Abs(view.Scale - Factor) > 0.001f) Rescale();
            if (TopMost != prefs.OnTop) TopMost = prefs.OnTop;
            if (!prefs.Compact) open.Go(1, Lively() ? MoveMs : 0);
            else if (!CursorInside()) open.Go(0, Lively() ? MoveMs : 0);
            Tray(prefs.Tray);
            if (IsHandleCreated) Shortcuts();
            if (prefs.RefreshMinutes == 0) StopListening();
            Rebuild();
        }

        // No see-through surfaces: transparency effects are off in Windows, or it is in high contrast.
        internal bool Solid;

        float Factor { get { return dpi / 96f * prefs.Size / 100f; } }

        void Rescale()
        {
            if (view != null) view.Dispose();
            view = new WidgetView(Factor, prefs.Skin, Solid);
        }

        internal bool Lively()
        {
            if (prefs.Motion != Motion.System) return prefs.Motion == Motion.On;
            return !Program.OnWindows || Native.AnimationsOn();
        }

        // ---- talking to the mouse, always off the window's own thread ----

        void Work(ThreadStart job)
        {
            busy = true;
            Thread t = new Thread(delegate()
            {
                try { job(); }
                catch (Exception x) { OnUi(delegate { Say("Something went wrong: " + x.Message); }); }
                finally
                {
                    OnUi(delegate
                    {
                        busy = false;
                        switchingTo = -1;
                        int next = queued;
                        queued = -1;
                        if (next >= 0) SwitchTo(next); else Rebuild();
                    });
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        void OnUi(MethodInvoker action)
        {
            try { if (IsHandleCreated && !IsDisposed) BeginInvoke(action); }
            catch (InvalidOperationException) { }                   // the widget is closing
        }

        // Finds the mouse and reads its channels and battery.
        internal void Look()
        {
            if (busy) return;
            lastLook = Clock.Now;
            lookAt = DateTime.MaxValue;
            Work(delegate
            {
                MouseInfo m = finder.Read();
                if (m != null) Listen();
                OnUi(delegate
                {
                    if (m == null) { NoAnswer(); return; }
                    mouseProduct = m.ProductId;
                    settings.Set("product", mouseProduct);
                    Arrived();
                    status.Hosts = m.Hosts;
                    status.Seen(m.CurrentHost);
                    settings.Remember(status);
                    Take(m.Battery);
                });
            });
        }

        void AskIfStillHere()
        {
            if (busy) return;
            Work(delegate
            {
                int host = finder.CurrentHost();
                if (host < 0) host = finder.CurrentHost();          // one lost message proves nothing
                OnUi(delegate { if (host >= 0) status.Seen(host); else NoAnswer(); });
            });
        }

        // A mouse that is moving here is here, even if it missed a question.
        void NoAnswer()
        {
            if ((Clock.Now - lastMoved).TotalSeconds > 5) status.NoAnswer();
        }

        internal void SwitchTo(int host)
        {
            if (host < 0 || host >= status.Hosts.Count) return;
            if (switchingTo >= 0) return;                           // one switch at a time
            switchingTo = host;
            failedHost = -1;
            message = "";
            Rebuild();
            if (busy) { queued = host; return; }                    // goes out as soon as the reading ends
            string name = Label(host);
            StopListening();
            Work(delegate
            {
                SwitchResult r = finder.SwitchTo(host);
                bool stayed = false;
                if (r == SwitchResult.Sent)
                {
                    OnUi(delegate { ignoreMovesUntil = Clock.Now.AddSeconds(3); });
                    Clock.Wait(1200);
                    int now = finder.CurrentHost();
                    stayed = now >= 0 && now != host;
                }
                if (stayed || r == SwitchResult.AlreadyThere || r == SwitchResult.Refused) Listen();
                OnUi(delegate { Switched(r, stayed, host, name); });
            });
        }

        void Switched(SwitchResult r, bool stayed, int host, string name)
        {
            if (r == SwitchResult.Sent && !stayed)
            {
                status.SentAway(host);
                settings.Remember(status);
                if (prefs.Compact && CursorInside()) { parked = Cursor.Position; CollapseSoon(); }
                return;
            }
            ignoreMovesUntil = DateTime.MinValue;
            if (r == SwitchResult.AlreadyThere) { status.Seen(host); Say("The mouse is already on " + name + "."); return; }
            Failed(host);
            if (r == SwitchResult.NothingPaired) Say("Nothing is paired on channel " + (host + 1) + ".");
            else if (r == SwitchResult.MouseNotHere) { NoAnswer(); Say("The mouse isn't answering here. Move it, or use the widget on the other device."); }
            else Say("The mouse didn't switch. Please try again.");
        }

        void Failed(int host)
        {
            failedHost = host;
            failedUntil = Clock.Now.AddSeconds(8);
        }

        // It is back. Seconds after a send, that usually means nobody took it.
        void Arrived()
        {
            if (!status.CameBackEarly(Clock.Now)) return;
            Failed(status.SentTo);
            Say("The mouse is back. Is " + Label(status.SentTo) + " asleep, or its Bluetooth off?");
        }

        // The Logitech mouse moved on this PC.
        internal void MouseMoved(int product)
        {
            DateTime now = Clock.Now;
            if (now < ignoreMovesUntil) return;
            if (mouseProduct >= 0 && product != mouseProduct) return;   // another Logitech mouse
            lastMoved = now;
            stillHere.Moved();
            if (status.Place == Place.Here || busy) return;
            if (mouseProduct >= 0 && status.ThisHost >= 0)
            {
                Arrived();
                status.Seen(-1);                                    // show it at once; the details follow
                settings.Remember(status);
                Rebuild();
            }
            if ((now - lastLook).TotalSeconds >= 5) Look();
            else lookAt = lastLook.AddSeconds(5);
        }

        void Tick()
        {
            DateTime now = Clock.Now;
            bool redraw = false;
            if (message.Length > 0 && now > messageUntil) { message = ""; redraw = true; }
            if (failedHost >= 0 && now > failedUntil) { failedHost = -1; redraw = true; }
            if (IsStale() != model.Stale) redraw = true;
            if (redraw) Rebuild();
            if (now > trayUntil) { trayUntil = DateTime.MaxValue; Tray(prefs.Tray); }
            if (busy) return;
            if (now > lookAt) { Look(); return; }
            double still = (now - lastMoved).TotalSeconds;
            if (status.Place != Place.Here || lastMoved == DateTime.MinValue) return;
            if (stillHere.Due(still)) AskIfStillHere();
            else if (still < 120 && RefreshDue(now)) AskBattery();
        }

        // ---- battery ----

        // Only while the mouse is in use anyway, so reading never keeps it awake.
        bool RefreshDue(DateTime now)
        {
            if (prefs.RefreshMinutes == 0) return false;
            int minutes = battery != null && battery.Charge == Charge.Charging ? Math.Min(10, prefs.RefreshMinutes) : prefs.RefreshMinutes;
            if ((now - lastAsked).TotalMinutes < 2) return false;
            return battery == null || (now - battery.At).TotalMinutes >= minutes;
        }

        DateTime lastAsked = DateTime.MinValue;

        internal void AskBattery()
        {
            if (busy) return;
            lastAsked = Clock.Now;
            Work(delegate
            {
                BatteryReading b = finder.ReadBattery();
                OnUi(delegate { Take(b); });
            });
        }

        void Listen()
        {
            if (prefs.RefreshMinutes == 0) return;
            BatteryListener fresh = finder.ListenForBattery(delegate(BatteryReading b) { OnUi(delegate { Take(b); }); });
            OnUi(delegate { StopListening(); listener = fresh; });
        }

        void StopListening()
        {
            if (listener != null) listener.Stop();
            listener = null;
        }

        internal void Take(BatteryReading b)
        {
            if (b == null) return;
            bool plugged = b.Charge == Charge.Charging && (battery == null || battery.Charge != Charge.Charging);
            battery = b;
            settings.Set("battery", b.Save());
            BatteryAlert a = gate.Next(b);
            settings.Set("told", gate.Told);
            settings.Set("wascharging", gate.WasCharging ? 1 : 0);
            string left = b.Percent.ToString(CultureInfo.InvariantCulture) + "% left.";
            if (a == BatteryAlert.Critical && prefs.AlertCritical) Notify("Mouse battery is very low", left + " Plug it in soon, or it will stop.");
            else if ((a == BatteryAlert.Low || a == BatteryAlert.Critical) && prefs.AlertLow) Notify("Mouse battery is low", left + " Plug it in when you can.");
            else if (a == BatteryAlert.Full && prefs.AlertFull) Notify("Mouse battery is full", "You can unplug it.");
            if (plugged) Glow();
            Rebuild();
        }

        internal bool IsStale()
        {
            if (battery == null) return false;
            return status.Place != Place.Here || (Clock.Now - battery.At).TotalMinutes > Math.Max(180, prefs.RefreshMinutes * 3);
        }

        void Glow() { glowUntil = Lively() ? Clock.Now.AddSeconds(6) : DateTime.MinValue; }

        // Windows shows this as a normal notification. It needs a tray icon while it is up.
        void Notify(string title, string text)
        {
            notified = title + " " + text;
            if (!Program.OnWindows) return;
            Tray(true);
            if (!prefs.Tray) trayUntil = Clock.Now.AddSeconds(20);
            tray.ShowBalloonTip(8000, title, text, ToolTipIcon.None);
        }

        internal string notified = "";

        void Tray(bool on)
        {
            if (!Program.OnWindows) return;
            if (!on)
            {
                if (tray != null && trayUntil == DateTime.MaxValue) tray.Visible = false;    // else a notification still needs it
                return;
            }
            if (tray == null)
            {
                tray = new NotifyIcon();
                tray.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                tray.MouseClick += delegate(object s, MouseEventArgs e)
                {
                    if (e.Button == MouseButtons.Left) OpenSettings(0, -1);
                    else ShowMenu(Cursor.Position, -1);
                };
            }
            tray.Visible = true;
        }

        // ---- what the bar shows ----

        internal string Label(int host) { return status.Label(host, settings, machine); }
        internal string StoredLabel(int host) { return status.StoredLabel(host, machine); }

        void Say(string text)
        {
            message = text;
            messageUntil = Clock.Now.AddSeconds(6);
            Rebuild();
        }

        // Brings the model up to date with what is known, then redraws.
        internal void Rebuild()
        {
            if (IsDisposed || view == null) return;
            int before = ChosenHost();
            List<int> shown = status.Shown();
            model.Buttons.RemoveAll(delegate(DeviceButton b) { return !shown.Contains(b.Host); });
            int ms = Lively() ? MoveMs : 0;
            foreach (int host in shown)
            {
                DeviceButton b = model.Buttons.Find(delegate(DeviceButton x) { return x.Host == host; });
                if (b == null)
                {
                    b = new DeviceButton();
                    b.Host = host;
                    model.Buttons.Insert(shown.IndexOf(host), b);
                    b.Hover.Go(0, 0);
                    b.Press.Go(0, 0);
                }
                b.Name = Label(host);
                b.Icon = prefs.Icon(host, b.Name, host == status.ThisHost);
                b.Link = status.LinkOf(host, switchingTo, failedHost);
                b.On.Go(b.Link == Link.None ? 0 : 1, ms);
            }
            int after = ChosenHost();
            if (after != before && after >= 0 && before >= 0) { model.SlideFrom = before; slide.Go(0, 0); slide.Go(1, ms); }

            model.ShowMouse = prefs.ShowMouse;
            model.ShowBattery = prefs.ShowBattery;
            model.MouseFaint = status.Place == Place.Silent || status.Place == Place.Unknown;
            model.Stale = IsStale();
            model.Charge = battery == null ? Charge.Unknown : battery.Charge;
            if (battery != null && battery.Percent >= 0) shownPercent.Go(battery.Percent, Lively() ? 450 : 0);
            Summarise();
            Refit();
            Animate();
        }

        int ChosenHost()
        {
            DeviceButton b = model.Buttons.Find(delegate(DeviceButton x) { return x.Chosen; });
            return b == null ? -1 : b.Host;
        }

        // Compact mode's one line, and the text that stands in for missing buttons.
        void Summarise()
        {
            model.Line = message;
            if (status.Hosts.Count == 0)
            {
                model.Summary = busy ? "Looking for your mouse\u2026" : "No mouse yet";
                model.SummaryLink = busy ? Link.Switching : Link.None;
                if (!busy && message.Length == 0) model.Line = "Move your mouse to this PC once, using the button under it.";
                return;
            }
            if (status.Shown().Count < 2 && message.Length == 0) model.Line = "Pair the mouse with your other device first.";
            int host = switchingTo >= 0 ? switchingTo : failedHost >= 0 ? failedHost : status.ActiveHost;
            model.Summary = host >= 0 ? Label(host) : status.Place == Place.Silent ? "Not connected" : "Not known";
            model.SummaryLink = host >= 0 ? status.LinkOf(host, switchingTo, failedHost) : Link.None;
        }

        string PercentText()
        {
            if (battery == null) return "--%";
            if (battery.Percent < 0) return battery.Level.Length > 0 ? battery.Level : "--%";
            return ((int)Math.Round(shownPercent.Now)).ToString(CultureInfo.InvariantCulture) + "%";
        }

        // ---- motion ----

        bool Moving()
        {
            if (open.Moving || slide.Moving || fade.Moving || shownPercent.Moving) return true;
            foreach (DeviceButton b in model.Buttons) if (b.On.Moving || b.Hover.Moving || b.Press.Moving) return true;
            return switchingTo >= 0 || model.SummaryLink == Link.Switching && busy
                || Clock.Now < glowUntil && battery != null && battery.Charge == Charge.Charging;
        }

        void Animate()
        {
            if (Moving() && IsHandleCreated) frames.Start();
            Present();
        }

        void Present()
        {
            if (IsDisposed || !IsHandleCreated || !Visible) return;
            Bitmap next = Paint();
            int x = pillAt.X - (int)Math.Round(view.Full.X), y = pillAt.Y - (int)Math.Round(view.Full.Y);
            float seen = fade.Now * prefs.Opacity / 100f;
            if (Program.OnWindows)
            {
                Native.ShowPicture(Handle, next, x, y, (byte)Math.Round(255 * seen));
                next.Dispose();
                return;
            }
            Bitmap old = frame;                                     // the tests' screen has no layered windows
            frame = next;
            Bounds = new Rectangle(x, y, next.Width, next.Height);
            Invalidate();
            if (old != null) old.Dispose();
        }

        // One picture of the bar as it is now.
        internal new Bitmap Paint()
        {
            model.Open = open.Now;
            model.Slide = slide.Now;
            model.Percent = PercentText();
            model.Level = battery == null || battery.Percent < 0 ? -1 : shownPercent.Now / 100f;
            double beat = (glowUntil - Clock.Now).TotalSeconds;
            model.Glow = beat > 0 ? 0.72f + 0.28f * (float)Math.Cos(beat * Math.PI) : 1;
            model.Turn = Lively() ? unchecked((uint)Environment.TickCount % 1100) / 1100f : 0.1f;
            Measure();
            Bitmap b = new Bitmap(view.Canvas.Width, view.Canvas.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(b)) view.Draw(g, model, palette);
            return b;
        }

        void Measure()
        {
            if (scratch == null)
            {
                scratch = Graphics.FromImage(new Bitmap(1, 1));
                scratch.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;     // measured as it is drawn
            }
            view.Arrange(scratch, model);
        }
        Graphics scratch;

        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e) { if (!Program.OnWindows && frame != null) e.Graphics.DrawImageUnscaled(frame, 0, 0); }

        // ---- place on the screen ----

        // Works out the bar's place from the settings and keeps all of it on a screen.
        void Refit()
        {
            float now = model.Open;
            model.Open = open.Now;
            model.Percent = PercentText();
            Measure();
            model.Open = now;
            if (dragging) return;
            Size bar = Size.Ceiling(view.Full.Size);
            string where = settings.Get("place");
            int edge = (int)Math.Round(8 * Factor);
            Rectangle area;
            if (where == "own")
            {
                Point p = new Point(settings.GetInt("x", 0), settings.GetInt("y", 0));
                area = Screen.FromPoint(new Point(p.X + bar.Width / 2, p.Y + bar.Height / 2)).WorkingArea;
                // The notch stays on the screen too, or the bar could not be taken hold of again.
                pillAt = new Point(Clamp(p.X, area.Left, area.Right - bar.Width), Clamp(p.Y, area.Top + view.Above, area.Bottom - bar.Height));
                int side = settings.GetInt("anchor", 9);            // not there when version 2.0 saved the place
                model.Anchor = side >= -1 && side <= 1 ? side : AnchorFor(pillAt.X + bar.Width / 2, area);
            }
            else
            {
                area = Screen.PrimaryScreen.WorkingArea;
                model.Anchor = where == "left" ? -1 : where == "right" ? 1 : 0;
                pillAt = new Point(where == "left" ? area.Left + edge : where == "right" ? area.Right - bar.Width - edge : area.Left + (area.Width - bar.Width) / 2, area.Top + edge + view.Above);
            }
            model.LineAbove = pillAt.Y + bar.Height * 2 > area.Bottom;
        }

        // The side that stays still in compact mode.
        static int AnchorFor(int middle, Rectangle area) { return middle < area.Left + area.Width / 3 ? -1 : middle > area.Right - area.Width / 3 ? 1 : 0; }

        // Dropped: remembers the place so that the bar stays under the pointer, also when it is small.
        void Drop()
        {
            dragging = false;
            float x = pillAt.X + view.Pill.X - view.Full.X, wide = view.Pill.Width;
            int middle = (int)(x + wide / 2);
            int side = AnchorFor(middle, Screen.FromPoint(new Point(middle, pillAt.Y + (int)view.Full.Height / 2)).WorkingArea);
            settings.Set("place", "own");
            settings.Set("anchor", side);
            settings.Set("x", (int)Math.Round(side < 0 ? x : side > 0 ? x + wide - view.Full.Width : x + (wide - view.Full.Width) / 2));
            settings.Set("y", pillAt.Y);
            Rebuild();
        }

        static int Clamp(int v, int low, int high) { return Math.Max(low, Math.Min(v, high)); }

        void PutAt(string where) { settings.Set("place", where); Rebuild(); }

        // ---- compact mode ----

        bool CursorInside()
        {
            if (!IsHandleCreated) return false;
            Point c = Under();
            return view.Pill.Contains(c) || view.Grip.Contains(c);
        }

        // Where the pointer is now, in the bar's own measure.
        Point Under()
        {
            Point c = Cursor.Position;
            c.Offset((int)Math.Round(view.Full.X) - pillAt.X, (int)Math.Round(view.Full.Y) - pillAt.Y);
            return c;
        }

        // The pointer stays where it was when the mouse goes away, often on the bar. That isn't somebody pointing at it.
        Point? parked;
        bool Parked()
        {
            if (parked == null) return false;
            Point c = Cursor.Position;
            if (Math.Abs(c.X - parked.Value.X) + Math.Abs(c.Y - parked.Value.Y) > 3) parked = null;
            return parked != null;
        }

        internal void Expand()
        {
            collapse.Stop();
            if (open.Target == 1) return;
            open.Go(1, Lively() ? MoveMs : 0);
            Animate();
        }

        void CollapseSoon()
        {
            if (!prefs.Compact) return;
            collapse.Stop();
            collapse.Interval = prefs.CollapseMs;
            collapse.Start();
        }

        internal void MaybeCollapse()
        {
            if (!prefs.Compact) { collapse.Stop(); return; }
            if (menuOpen || pressed || moving || switchingTo >= 0 || CursorInside() && !Parked()) return;     // the timer asks again
            collapse.Stop();
            open.Go(0, Lively() ? MoveMs : 0);
            Animate();
        }

        // ---- the pointer ----

        DeviceButton ButtonAt(Point p)
        {
            if (model.Open < 0.9f) return null;
            return model.Buttons.Find(delegate(DeviceButton b) { return b.Rect.Contains(p); });
        }

        void Hover(DeviceButton over)
        {
            int host = over == null ? -1 : over.Host;
            if (host == hovered) return;
            hovered = host;
            foreach (DeviceButton b in model.Buttons) b.Hover.Go(b.Host == host ? 1 : 0, Lively() ? HoverMs : 0);
            Animate();
        }

        void Hold(int host)
        {
            held = host;
            foreach (DeviceButton b in model.Buttons) b.Press.Go(b.Host == host ? 1 : 0, Lively() ? PressMs : 0);
            Animate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            pressedAt = Cursor.Position;
            if (view.Grip.Contains(e.Location))
            {
                moving = true;
                dragging = false;
                pillAtPress = pillAt;
                Hover(null);
                return;
            }
            if (!view.Pill.Contains(e.Location)) return;
            pressed = true;
            pulled = false;
            DeviceButton b = ButtonAt(e.Location);
            Hold(b == null ? -1 : b.Host);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if ((moving || pressed) && (e.Button & MouseButtons.Left) == 0) LetGo();     // released where this window couldn't see it
            Point c = Cursor.Position;
            int far = Math.Abs(c.X - pressedAt.X) + Math.Abs(c.Y - pressedAt.Y);
            if (moving)
            {
                if (!dragging && far <= 2 * Factor) return;
                dragging = true;
                pillAt = new Point(pillAtPress.X + c.X - pressedAt.X, pillAtPress.Y + c.Y - pressedAt.Y);
                Present();
                return;
            }
            if (pressed)
            {
                // A press that wanders off was not meant as a click, so it won't switch. Only the notch moves the bar.
                if (!pulled && far > 10 * Factor) { pulled = true; Hold(-1); }
                return;
            }
            bool grip = view.Grip.Contains(e.Location);
            Cursor = grip ? Cursors.SizeAll : Cursors.Default;
            if (grip) { Hover(null); Hint("Drag to move the bar."); return; }
            if (Parked()) return;                                       // Windows reports the same place again when the bar changes
            if (view.Pill.Contains(e.Location) && view.Pill.Contains(Under())) Expand();        // not on news from before the bar moved
            DeviceButton over = ButtonAt(e.Location);
            Hover(over);
            Hint(over != null ? Hint(over.Host) : view.MouseArea.Contains(e.Location) || view.BatteryArea.Contains(e.Location) ? BatteryHint() : "Right-click for options. Drag the dots on top to move the bar.");
        }

        void Hint(string t)
        {
            if (t == tipText) return;
            tipText = t;
            tip.SetToolTip(this, t);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            Hover(null);
            CollapseSoon();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            DeviceButton at = ButtonAt(e.Location);
            if (e.Button == MouseButtons.Right) { ShowMenu(PointToScreen(e.Location), at == null ? -1 : at.Host); return; }
            if (e.Button != MouseButtons.Left) return;
            int host = pressed && !pulled && !view.Grip.Contains(e.Location) ? held : -1;
            LetGo();
            if (host >= 0 && at != null && at.Host == host) SwitchTo(host);
        }

        void LetGo()
        {
            pressed = moving = false;
            Hold(-1);
            if (dragging) Drop();
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && view.MouseArea.Contains(e.Location) && !view.Grip.Contains(e.Location)) OpenSettings(0, -1);
        }

        internal string Hint(int host)
        {
            string name = Label(host);
            Link l = status.LinkOf(host, switchingTo, failedHost);
            if (l == Link.Connected) return "Connected. The mouse is on " + name + ".";
            if (l == Link.Switching) return "Switching to " + name + "\u2026";
            if (l == Link.Failed) return "Connection failed. The mouse didn't go to " + name + ", or it came back.";
            if (l == Link.Sent) return "Sent to " + name + (status.SentAt > DateTime.MinValue ? " " + Ago(status.SentAt) : "") + ".\nThis PC can't see whether it arrived there.";
            if (status.Place == Place.Here) return "Move the mouse to " + name + ".";
            string last = status.LastHost >= 0 && status.LastAt > DateTime.MinValue ? "\nLast confirmed on " + Label(status.LastHost) + " " + Ago(status.LastAt) + "." : "";
            return (status.Place == Place.Sent ? "The mouse isn't on this PC now." : status.Place == Place.Silent
                ? "Disconnected. The mouse is asleep, off or on another device." : "Connection unknown. The mouse hasn't been seen here yet.") + last;
        }

        internal string BatteryHint()
        {
            string end = "\nDouble-click the mouse for the Control Center.";
            if (battery == null) return "Battery unavailable. The mouse hasn't reported it on this PC yet." + end;
            string figure = battery.Percent >= 0 ? battery.Percent.ToString(CultureInfo.InvariantCulture) + "%" : battery.Level;
            string state = battery.Charge == Charge.Charging ? ", charging" : battery.Charge == Charge.Full ? ", fully charged"
                : battery.Charge == Charge.Problem ? ", the mouse reports a charging problem" : "";
            if (IsStale()) return "Last known battery: " + figure + state + ", read " + Ago(battery.At) + "." + end;
            string warn = battery.Charge != Charge.Discharging || battery.Percent < 0 || battery.Percent > 20 ? "" : battery.Percent <= 10 ? "\nVery low. Plug it in soon." : "\nLow. Plug it in when you can.";
            return "Battery " + figure + state + ". Read " + Ago(battery.At) + "." + warn + end;
        }

        internal static string Ago(DateTime utc)
        {
            double minutes = (Clock.Now - utc).TotalMinutes;
            if (minutes < 1.5) return "just now";
            if (minutes < 60) return ((int)minutes).ToString(CultureInfo.InvariantCulture) + " minutes ago";
            DateTime t = utc.ToLocalTime();
            return t.Date == DateTime.Now.Date ? "at " + t.ToString("t") : "on " + t.ToString("d MMM", CultureInfo.InvariantCulture) + " at " + t.ToString("t");
        }

        // ---- shortcuts ----

        void Shortcuts()
        {
            if (!Program.OnWindows) return;
            for (int i = 0; i < 3; i++)
            {
                Native.UnregisterHotKey(Handle, i + 1);
                uint modifiers, key;
                taken[i] = HotKeys.Read(prefs.Shortcut(i), out modifiers, out key) && !Native.RegisterHotKey(Handle, i + 1, modifiers | 0x4000, key);
                if (typing) Native.UnregisterHotKey(Handle, i + 1);
            }
        }

        // While you type a new shortcut, the old ones must not switch the mouse.
        internal bool Typing { set { typing = value; if (IsHandleCreated && !IsDisposed) Shortcuts(); } }
        bool typing;

        internal bool ShortcutTaken(int host) { return host < 3 && taken[host]; }

        // ---- menu and settings ----

        internal void OpenSettings(int page, int renameHost)
        {
            if (settingsForm == null || settingsForm.IsDisposed) settingsForm = new ControlCenter(this, dpi / 96f);
            settingsForm.Show();
            settingsForm.Open(page, renameHost);
            settingsForm.Activate();
        }

        void ShowMenu(Point at, int host)
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Renderer = new StudioMenu(palette);
            menu.Font = Typeface.Regular(13 * dpi / 96f);
            menu.BackColor = palette.Back;
            menu.ForeColor = palette.Ink;
            Add(menu, "Control Center\u2026", false, delegate { OpenSettings(0, -1); });
            if (host >= 0) Add(menu, "Rename \"" + Label(host).Replace("&", "&&") + "\"\u2026", false, delegate { OpenSettings(1, host); });
            Add(menu, "Read the battery now", false, delegate { if (status.Place == Place.Here) AskBattery(); else Look(); });
            Add(menu, "Check the mouse (doesn't switch)\u2026", false, delegate { new CheckForm().Show(); });
            menu.Items.Add(new ToolStripSeparator());
            string where = settings.Get("place");
            Add(menu, "Top left", where == "left", delegate { PutAt("left"); });
            Add(menu, "Top middle", where == "" || where == "middle", delegate { PutAt("middle"); });
            Add(menu, "Top right", where == "right", delegate { PutAt("right"); });
            menu.Items.Add(new ToolStripSeparator());
            Add(menu, "Always on top", prefs.OnTop, delegate { prefs.OnTop = !prefs.OnTop; });
            Add(menu, "Compact mode", prefs.Compact, delegate { prefs.Compact = !prefs.Compact; });
            if (Program.OnWindows)
            {
                bool on = Startup.IsOn;
                Add(menu, "Start with Windows", on, delegate { string no = Startup.Set(!on); if (no != null) Say("Windows didn't allow that. " + no); });
                Native.SetForegroundWindow(Handle);                 // so a click elsewhere closes the menu
            }
            menu.Items.Add(new ToolStripSeparator());
            Add(menu, "Close the widget", false, delegate { Close(); });
            menuOpen = true;
            menu.Closed += delegate { menuOpen = false; CollapseSoon(); };
            menu.Show(at);
        }

        static void Add(ContextMenuStrip menu, string text, bool ticked, EventHandler click)
        {
            ToolStripMenuItem i = new ToolStripMenuItem(text, null, click);
            i.Checked = ticked;
            i.ForeColor = menu.ForeColor;
            menu.Items.Add(i);
        }

        void ReadRawInput(IntPtr input)
        {
            Native.RawInputHeader h;
            uint headerSize = (uint)Marshal.SizeOf(typeof(Native.RawInputHeader));
            uint size = headerSize;
            if (Native.GetRawInputData(input, 0x10000005, out h, ref size, headerSize) <= 0) return;
            int product;
            if (!productOf.TryGetValue(h.Device, out product))
            {
                StringBuilder path = new StringBuilder(1024);
                uint length = (uint)path.Capacity;
                product = Native.GetRawInputDeviceInfoW(h.Device, 0x20000007, path, ref length) > 0
                    ? DevicePath.LogitechProduct(path.ToString()) : -1;
                if (productOf.Count > 200) productOf.Clear();
                productOf[h.Device] = product;
            }
            if (product >= 0) MouseMoved(product);
        }
    }

    // "Ctrl+Alt+1" to and from what Windows wants.
    public static class HotKeys
    {
        public static bool Read(string text, out uint modifiers, out uint key)
        {
            modifiers = 0;
            key = 0;
            if (string.IsNullOrEmpty(text)) return false;
            foreach (string part in text.Split('+'))
            {
                if (part == "Ctrl") modifiers |= 2;
                else if (part == "Alt") modifiers |= 1;
                else if (part == "Shift") modifiers |= 4;
                else
                {
                    string name = part.Length == 1 && char.IsDigit(part[0]) ? "D" + part : part;
                    Keys k;
                    if (!Enum.TryParse(name, out k) || !Enum.IsDefined(typeof(Keys), k)) return false;
                    key = (uint)k;
                }
            }
            return key != 0 && (modifiers & 3) != 0;                // needs Ctrl or Alt, so typing never switches
        }

        // Empty until the keys make a usable shortcut.
        public static string Write(Keys pressed)
        {
            Keys k = pressed & Keys.KeyCode;
            if (k == Keys.ControlKey || k == Keys.Menu || k == Keys.ShiftKey || k == Keys.None || k == Keys.LWin || k == Keys.RWin) return "";
            if ((pressed & (Keys.Control | Keys.Alt)) == 0) return "";
            string name = k.ToString();
            if (name.Length == 2 && name[0] == 'D' && char.IsDigit(name[1])) name = name.Substring(1);
            return ((pressed & Keys.Control) != 0 ? "Ctrl+" : "") + ((pressed & Keys.Alt) != 0 ? "Alt+" : "") + ((pressed & Keys.Shift) != 0 ? "Shift+" : "") + name;
        }
    }

    public class StudioMenu : ToolStripProfessionalRenderer
    {
        readonly Palette p;
        public StudioMenu(Palette p) : base(new Table(p)) { this.p = p; RoundedEdges = false; }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            float s = e.ImageRectangle.Height * 0.95f;
            Icons.Check(e.Graphics, new RectangleF(e.ImageRectangle.X, e.ImageRectangle.Y, s, s), p.Accent, 3, 1);
        }

        class Table : ProfessionalColorTable
        {
            readonly Palette p;
            public Table(Palette p) { this.p = p; UseSystemColors = false; }
            public override Color ToolStripDropDownBackground { get { return p.Back; } }
            public override Color ImageMarginGradientBegin { get { return p.Back; } }
            public override Color ImageMarginGradientMiddle { get { return p.Back; } }
            public override Color ImageMarginGradientEnd { get { return p.Back; } }
            public override Color MenuBorder { get { return p.Divider; } }
            public override Color MenuItemBorder { get { return p.Second; } }
            public override Color MenuItemSelected { get { return p.Second; } }
            public override Color MenuItemSelectedGradientBegin { get { return p.Second; } }
            public override Color MenuItemSelectedGradientEnd { get { return p.Second; } }
            public override Color SeparatorDark { get { return p.Divider; } }
            public override Color SeparatorLight { get { return p.Back; } }
        }
    }
}
