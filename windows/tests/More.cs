// What version 2 added: battery, switch states, compact mode, settings.
using System; using System.Collections.Generic; using System.Drawing; using System.IO; using System.Threading; using System.Windows.Forms;
using MouseSwitcher; using Link = MouseSwitcher.Link;

static class More {
    static BatteryReading B(int p, Charge c) { return new BatteryReading { Percent = p, Charge = c }; }
    public static void Core(string dir) {
        // the bytes, as an MX Master 3S gives them (0x1004) and as older mice do (0x1000)
        BatteryReading b = BatteryCodec.Read(0x1004, new byte[] { 54, 4, 0, 0, 0 }); T.Eq(b.Percent, 54, "percent"); T.Eq(b.Charge, Charge.Discharging, "in use");
        T.Eq(BatteryCodec.Read(0x1004, new byte[] { 54, 4, 1, 1 }).Charge, Charge.Charging, "charging"); T.Eq(BatteryCodec.Read(0x1004, new byte[] { 54, 4, 2, 1 }).Charge, Charge.Charging, "slow charging");
        T.Eq(BatteryCodec.Read(0x1004, new byte[] { 0, 8, 3, 1 }).Percent, 100, "complete without a figure is 100"); T.Eq(BatteryCodec.Read(0x1004, new byte[] { 97, 8, 3, 1 }).Percent, 97, "a figure is never replaced");
        T.Eq(BatteryCodec.Read(0x1004, new byte[] { 50, 4, 4, 1 }).Charge, Charge.Problem, "charging error"); b = BatteryCodec.Read(0x1004, new byte[] { 0, 2, 0, 0 }); T.Eq(b.Percent, -1, "no figure"); T.Eq(b.Level, "Low", "its own word instead");
        T.Ok(BatteryCodec.Read(0x1004, null) == null && BatteryCodec.Read(0x1004, new byte[] { 200, 0, 9 }) == null && BatteryCodec.Read(0x9999, new byte[20]) == null, "nonsense is no reading");
        T.Eq(BatteryCodec.Read(0x1000, new byte[] { 60, 50, 4 }).Charge, Charge.Charging, "older mice"); T.Eq(BatteryCodec.Read(0x1000, new byte[] { 0, 50, 0 }).Percent, -1, "older mice, no figure");
        byte[] n = new FakeMouse { Percent = 33, State = 1 }.News(0xFF); b = BatteryCodec.News(n, 0xFF, 0x1004, 8); T.Eq(b.Percent, 33, "news"); T.Eq(b.Charge, Charge.Charging, "news: cable in");
        T.Ok(BatteryCodec.News(n, 0xFF, 0x1004, 9) == null && BatteryCodec.News(n, 3, 0x1004, 8) == null, "other news is not ours"); n[3] = 0x19; T.Ok(BatteryCodec.News(n, 0xFF, 0x1004, 8) == null, "another program's reply is not news");

        foreach (int kind in new[] { 0, 1, 2 }) {
            FakeMouse m = new FakeMouse(); FakePort p = new FakePort { Mouse = m, Noise = true }; if (kind > 0) { p.Pid = 0xC548; p.Slot = 2; } if (kind == 2) p.ShortOnly = true;
            MouseFinder f = new MouseFinder(new Ports(p)); MouseInfo i = f.Read(); T.Eq(i.Battery.Percent, 54, "read with the mouse, kind " + kind); m.Percent = 53; m.State = 1; b = f.ReadBattery(); T.Eq(b.Percent, 53, "read again, kind " + kind); T.Eq(b.Charge, Charge.Charging, "charging, kind " + kind);
            m.Host = 1; T.Ok(f.ReadBattery() == null, "gone: no reading, kind " + kind); T.Eq(m.Switches.Count, 0, "never switches, kind " + kind); T.Eq(p.Opens, p.Closed, "every connection closed, kind " + kind); }
        FakeMouse old = new FakeMouse { Unified = false, OldBattery = true }; T.Eq(new MouseFinder(new Ports(new FakePort { Mouse = old })).Read().Battery.Percent, 60, "older battery report");
        FakeMouse none = new FakeMouse { Unified = false }; MouseInfo q = new MouseFinder(new Ports(new FakePort { Mouse = none })).Read(); T.Ok(q != null && q.Battery == null, "no battery report: still switches, no figure");

        // news arrives while nothing is asked, and stopping is quick
        FakeMouse lm = new FakeMouse(); FakePort lp = new FakePort { Mouse = lm }; MouseFinder lf = new MouseFinder(new Ports(lp)); lf.Read(); int sends = lp.Sends; List<int> heard = new List<int>();
        BatteryListener l = lf.ListenForBattery(x => { lock (heard) heard.Add(x.Percent); }); Thread.Sleep(100); lm.Percent = 41; lm.State = 1; lp.Tell(lm.News(0xFF)); lp.Tell(new byte[20]); Thread.Sleep(150); T.Eq(heard.Count, 1, "heard once"); T.Eq(heard[0], 41, "heard the figure"); T.Eq(lp.Sends, sends, "listening writes nothing");
        T.Eq(lf.SwitchTo(1), SwitchResult.Sent, "switches while listening"); l.Stop(); Thread.Sleep(150); T.Eq(lp.Opens, lp.Closed, "listener lets go"); lp.Tell(lm.News(0xFF)); T.Eq(heard.Count, 1, "silent after stop");

        string rep = CheckReport.Write(new Ports(new FakePort { Mouse = new FakeMouse { State = 1 } }), new List<HidInterface>(), "ME"); T.Ok(rep.Contains("Battery:     54%, charging") && rep.Contains("battery feature 1004 at index 8"), "battery in the check report");

        // one warning per step
        AlertGate g = new AlertGate(); List<string> told = new List<string>(); foreach (int p in new[] { 60, 25, 21, 20, 19, 20, 15, 11, 10, 9, 10, 5 }) { BatteryAlert a = g.Next(B(p, Charge.Discharging)); if (a != BatteryAlert.None) told.Add(a + "@" + p); }
        T.Eq(string.Join(" ", told.ToArray()), "Low@20 Critical@10", "one warning each"); T.Eq(g.Next(B(12, Charge.Charging)), BatteryAlert.None, "quiet while charging"); T.Eq(g.Next(B(100, Charge.Full)), BatteryAlert.Full, "full"); T.Eq(g.Next(B(100, Charge.Full)), BatteryAlert.None, "full once"); T.Eq(g.Next(B(99, Charge.Discharging)), BatteryAlert.None, "off the cable"); T.Eq(g.Next(B(18, Charge.Discharging)), BatteryAlert.Low, "low again after a charge");
        T.Eq(new AlertGate().Next(B(100, Charge.Full)), BatteryAlert.None, "full without a charge seen is not news"); T.Eq(new AlertGate().Next(B(6, Charge.Discharging)), BatteryAlert.Critical, "straight to very low"); T.Eq(new AlertGate().Next(B(-1, Charge.Discharging)), BatteryAlert.None, "no figure, no warning");

        // saved readings
        b = B(54, Charge.Charging); b.At = DateTime.UtcNow.AddHours(-3); BatteryReading back = BatteryReading.Load(b.Save()); T.Eq(back.Percent, 54, "kept"); T.Ok(Math.Abs((back.At - b.At).TotalSeconds) < 1, "kept with its time"); b.At = DateTime.UtcNow.AddDays(-20); T.Ok(BatteryReading.Load(b.Save()) == null, "too old"); foreach (string junk in new[] { null, "", "x", "54", "54|9|now", "154|1|2026-12-24T00:00:00Z", "a|b|c" }) T.Ok(BatteryReading.Load(junk) == null, "junk " + junk);

        // states: only "here" is confirmed
        Status s = new Status(); for (int i = 0; i < 3; i++) s.Hosts.Add(new HostSlot { Paired = true }); s.Seen(0); T.Eq(s.LinkOf(0, -1, -1), Link.Connected, "connected"); T.Eq(s.LinkOf(1, 1, -1), Link.Switching, "switching"); s.SentAway(1); T.Eq(s.LinkOf(1, -1, -1), Link.Sent, "sent is not connected"); T.Eq(s.LinkOf(0, -1, -1), Link.None, "no longer here"); T.Eq(s.LastHost, 0, "last confirmed");
        T.Ok(s.CameBackEarly(DateTime.UtcNow.AddSeconds(5)), "back in 5 s: failed"); T.Ok(!s.CameBackEarly(DateTime.UtcNow.AddSeconds(30)), "back later: normal");

        // settings: version 1's file still works, reset keeps names
        string one = Path.Combine(dir, "v1"), two = Path.Combine(dir, "v2"); if (Directory.Exists(one)) Directory.Delete(one, true); if (Directory.Exists(two)) Directory.Delete(two, true); Directory.CreateDirectory(one); Directory.CreateDirectory(two);
        File.WriteAllText(Path.Combine(one, "settings-PC.txt"), "name2=My Tablet\nplace=own\nx=40\ny=60\nthis=0\nsent=-1\nhosts=3\npaired1=1\nstored1=A\npaired2=1\nstored2=B\npaired3=0\nstored3=\nproduct=45108\n");
        string nf = Path.Combine(two, "settings-PC.txt"); FirstStart.TakeOver(nf, "\"" + Path.Combine(one, "MouseSwitcher.exe") + "\""); Settings set = new Settings(nf); T.Eq(set.Name(1), "My Tablet", "names taken over"); T.Eq(set.Recall().Shown().Count, 2, "channels taken over"); T.Ok(File.Exists(Path.Combine(one, "settings-PC.txt")), "old file left alone");
        File.WriteAllText(Path.Combine(one, "settings-PC.txt"), "name2=Other\n"); FirstStart.TakeOver(nf, "\"" + Path.Combine(one, "MouseSwitcher.exe") + "\""); T.Eq(new Settings(nf).Name(1), "My Tablet", "only on the first start"); FirstStart.TakeOver(Path.Combine(dir, "nothing-here.txt"), "C:\\bad|path\"x"); T.Ok(true, "bad old path survived");
        string three = Path.Combine(dir, "three"); Directory.CreateDirectory(three); string uf = Path.Combine(three, "settings-PC.txt"); File.Delete(uf); FirstStart.TakeOver(uf, Path.Combine(two, "MouseSwitcher2.exe"), "\"" + Path.Combine(one, "MouseSwitcher.exe") + "\""); T.Eq(new Settings(uf).Name(1), "My Tablet", "an update takes over from the copy that was open, not from version 1"); File.Delete(uf); FirstStart.TakeOver(uf, null, "\"" + Path.Combine(two, "MouseSwitcher2.exe") + "\""); T.Eq(new Settings(uf).Name(1), "My Tablet", "or from the one Windows starts");
        T.Ok(Startup.Follows("\"C:\\A\\MouseSwitcher2.exe\"", "c:\\a\\MouseSwitcher2.exe"), "start entry follows the update"); T.Ok(!Startup.Follows("\"C:\\Old\\MouseSwitcher.exe\"", "C:\\A\\MouseSwitcher2.exe"), "another copy's entry stays"); T.Ok(!Startup.Follows(null, "C:\\A\\x.exe") && !Startup.Follows("x", null), "no entry, nothing to do");
        Prefs pr = new Prefs(set); int changed = 0; pr.Changed += () => changed++; T.Eq(pr.Theme, ThemeChoice.System, "default theme"); T.Eq(pr.Compact, false, "compact off by default"); pr.Theme = ThemeChoice.Dark; pr.Opacity = 70; pr.CollapseMs = 3000; pr.SetShortcut(1, "Ctrl+Alt+2"); T.Eq(changed, 4, "each change tells"); Prefs again = new Prefs(new Settings(nf)); T.Eq(again.Theme, ThemeChoice.Dark, "theme kept"); T.Eq(again.Opacity, 70, "opacity kept"); T.Eq(again.Shortcut(1), "Ctrl+Alt+2", "shortcut kept");
        again.Reset(); T.Eq(again.Theme, ThemeChoice.System, "reset"); T.Eq(again.Opacity, 100, "reset opacity"); T.Eq(new Settings(nf).Name(1), "My Tablet", "reset keeps names"); set = new Settings(nf); set.Set("opacity", "3"); set.Set("theme", "x"); T.Eq(new Prefs(set).Opacity, 100, "a bad value falls back"); T.Eq(new Prefs(set).Theme, ThemeChoice.System, "a bad theme falls back");

        uint mod, key; T.Ok(HotKeys.Read("Ctrl+Alt+1", out mod, out key) && mod == 3 && key == 0x31, "Ctrl+Alt+1"); T.Ok(HotKeys.Read("Ctrl+Shift+F8", out mod, out key) && mod == 6 && key == 0x77, "Ctrl+Shift+F8"); foreach (string bad in new[] { "", null, "1", "Shift+A", "Ctrl+", "Ctrl+Foo", "Ctrl+Alt" }) T.Ok(!HotKeys.Read(bad, out mod, out key), "not a shortcut: " + bad);
        T.Eq(HotKeys.Write(Keys.Control | Keys.Alt | Keys.D1), "Ctrl+Alt+1", "typed"); T.Eq(HotKeys.Write(Keys.A), "", "a letter alone is refused"); T.Eq(HotKeys.Write(Keys.Control | Keys.ControlKey), "", "only Ctrl so far"); foreach (Keys k in new[] { Keys.D7, Keys.F5, Keys.NumPad3, Keys.OemMinus, Keys.Left }) { string w = HotKeys.Write(Keys.Alt | k); T.Ok(HotKeys.Read(w, out mod, out key) && key == (uint)k, "there and back: " + w); }
    }

    // Where the window really is. Windows moves a see-through window without telling the form.
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr w, int[] r);
    public static Point At(WidgetForm w) { if (!Program.OnWindows) return w.Location; int[] r = new int[4]; GetWindowRect(w.Handle, r); return new Point(r[0], r[1]); }
    static void Send(WidgetForm w, string what, Point screen, MouseButtons b) { Cursor.Position = screen; typeof(WidgetForm).GetMethod(what, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(w, new object[] { new MouseEventArgs(b, 1, screen.X - At(w).X, screen.Y - At(w).Y, 0) }); }
    static Point Mid(WidgetForm w, RectangleF r) { return new Point(At(w).X + (int)(r.X + r.Width / 2), At(w).Y + (int)(r.Y + r.Height / 2)); }
    static void Pull(WidgetForm w, Point from, Point to) { Send(w, "OnMouseMove", from, MouseButtons.None); Send(w, "OnMouseDown", from, MouseButtons.Left); Send(w, "OnMouseMove", new Point((from.X + to.X) / 2, (from.Y + to.Y) / 2), MouseButtons.Left); Send(w, "OnMouseMove", to, MouseButtons.Left); Send(w, "OnMouseUp", to, MouseButtons.Left); Application.DoEvents(); }
    static Rectangle PillOnScreen(WidgetForm w) { Rectangle r = Rectangle.Round(w.view.Pill); r.Offset(At(w)); return r; }
    static bool Near(Rectangle a, Rectangle b) { return Math.Abs(a.X - b.X) <= 2 && Math.Abs(a.Y - b.Y) <= 2 && Math.Abs(a.Width - b.Width) <= 2; }

    // The notch moves the bar; nothing else does, and nothing pulled ever switches.
    static void Notch(WidgetForm w, Settings set, FakeMouse m) {
        T.Pump(() => !w.busy); Cursor.Position = new Point(5, 890); set.Set("anchor", 9); set.Set("x", 500); set.Set("y", 300); w.Rebuild(); int n = m.Switches.Count; Rectangle a = PillOnScreen(w), area = Screen.PrimaryScreen.WorkingArea; Point grip = Mid(w, w.view.Notch);
        T.Ok(w.view.Notch.Bottom <= w.view.Pill.Top + 0.5f && Math.Abs(w.view.Notch.X + w.view.Notch.Width / 2 - w.view.Pill.X - w.view.Pill.Width / 2) < 1, "notch in the middle of the top edge"); T.Eq(a.Y, 300, "a saved place still means the bar itself");
        Pull(w, grip, grip); T.Ok(Near(PillOnScreen(w), a), "a click on the notch does nothing"); T.Eq(set.GetInt("x", 0), 500, "and saves nothing");
        Pull(w, grip, new Point(grip.X + 60, grip.Y + 45)); a.Offset(60, 45); T.Ok(Near(PillOnScreen(w), a), "the notch moves the bar: " + PillOnScreen(w) + " " + a); T.Eq(set.GetInt("y", 0), 345, "place saved");
        foreach (DeviceButton b in new List<DeviceButton>(w.model.Buttons)) { Point at = Mid(w, b.Rect); Pull(w, at, new Point(at.X + 22, at.Y)); Pull(w, at, new Point(at.X, at.Y + 200)); Pull(w, at, Mid(w, w.view.Notch)); } Point mouse = Mid(w, w.view.MouseArea); Pull(w, mouse, new Point(mouse.X + 90, mouse.Y + 70));
        T.Pump(() => !w.busy); T.Eq(m.Switches.Count, n, "a press that is pulled away never switches"); T.Ok(Near(PillOnScreen(w), a), "and doesn't move the bar"); Point there = Mid(w, w.model.Buttons[1].Rect); Pull(w, new Point(there.X, there.Y), Mid(w, w.view.Notch)); T.Eq(w.switchingTo, -1, "not even when let go on the notch");
        Send(w, "OnMouseMove", Mid(w, w.view.Notch), MouseButtons.None); T.Eq(w.Cursor, Cursors.SizeAll, "move pointer on the notch"); Send(w, "OnMouseMove", there, MouseButtons.None); T.Eq(w.Cursor, Cursors.Default, "normal pointer on a device");
        // let go where the window couldn't see it
        grip = Mid(w, w.view.Notch); Send(w, "OnMouseDown", grip, MouseButtons.Left); Send(w, "OnMouseMove", new Point(grip.X + 30, grip.Y), MouseButtons.Left); Send(w, "OnMouseMove", new Point(grip.X + 200, grip.Y + 200), MouseButtons.None); a.Offset(30, 0); T.Ok(Near(PillOnScreen(w), a), "stops following when the button is up");
        // the top of the screen
        grip = Mid(w, w.view.Notch); Pull(w, grip, new Point(grip.X, 0)); T.Ok(PillOnScreen(w).Y - w.view.Above >= area.Top, "the notch stays on the screen at the top"); foreach (string p in new[] { "left", "middle", "right" }) { set.Set("place", p); w.Rebuild(); T.Ok(More.At(w).Y + w.view.Notch.Top >= area.Top, "and at the " + p); }
        // compact: takes hold without opening, and stays where it is dropped
        w.prefs.Motion = MouseSwitcher.Motion.Off; foreach (int size in new[] { 125, 85, 100 }) { w.prefs.Size = size; set.Set("place", "own"); set.Set("anchor", 9); set.Set("x", 400); set.Set("y", 300); w.prefs.Compact = false; w.prefs.Compact = true; Cursor.Position = new Point(5, 890); w.MaybeCollapse(); w.Rebuild(); T.Ok(w.model.Open == 0, "small at " + size);
            foreach (int x in new[] { area.Left + 200, area.Width / 2, area.Right - 220 }) { a = PillOnScreen(w); grip = Mid(w, w.view.Notch); Point to = new Point(x, 420); Pull(w, grip, to); a.Offset(to.X - grip.X, to.Y - grip.Y); T.Ok(w.model.Open == 0, "still small"); T.Ok(Near(PillOnScreen(w), a), "dropped small at " + x + ", size " + size + ": " + PillOnScreen(w) + " " + a); Cursor.Position = new Point(5, 890); w.Rebuild(); T.Ok(Near(PillOnScreen(w), a), "and stays there"); } }
        w.prefs.Size = 100; T.Pump(() => !w.busy); T.Eq(m.Switches.Count, n, "no switch in all of this"); w.prefs.ShowMouse = false; w.prefs.ShowBattery = false; T.Ok(w.view.Pill.Width >= w.view.Grip.Width + w.view.Pill.Height - 1, "room for the notch on the smallest bar"); w.prefs.ShowMouse = true; w.prefs.ShowBattery = true;
        w.prefs.Compact = false; Cursor.Position = new Point(5, 890); there = Mid(w, w.model.Buttons[1].Rect); Pull(w, there, new Point(there.X + 3, there.Y + 2)); T.Eq(w.switchingTo, 1, "a real click still switches"); T.Pump(() => !w.busy && w.switchingTo < 0); T.Eq(m.Switches.Count, n + 1, "once");
        ignoreWait(); m.Host = 0; w.MouseMoved(0xB034); T.Pump(() => !w.busy); }
    static void ignoreWait() { Thread.Sleep(3100); }

    public static void Window(string dir) {
        FakeMouse m = new FakeMouse { Paired = new[] { true, true, true }, Names = new[] { "Bolt Receiver", "My Tablet", "DESKTOP-THREE" } }; FakePort p = new FakePort { Mouse = m }; string f = Path.Combine(dir, "more.txt"); File.Delete(f); Settings set = new Settings(f); set.SetName(2, "Desktop"); set.SetName(0, "Bolt receiver");
        WidgetForm w = new WidgetForm(new Ports(p), set, "MY-PC"); w.Show(); T.Pump(() => !w.busy); T.Eq(w.battery.Percent, 54, "battery read on arrival"); T.Eq(w.model.Charge, Charge.Discharging, "not charging"); T.Ok(!w.IsStale(), "fresh"); T.Ok(w.BatteryHint().StartsWith("Battery 54%. Read just now."), "hint: " + w.BatteryHint());
        m.State = 1; m.Percent = 55; Thread.Sleep(150); p.Tell(m.News(0xFF)); T.Pump(() => w.battery.Percent == 55); T.Eq(w.battery.Charge, Charge.Charging, "cable in is heard at once");
        m.State = 0; m.Percent = 19; p.Tell(m.News(0xFF)); T.Pump(() => w.battery.Percent == 19); T.Ok(w.notified.StartsWith("Mouse battery is low 19%"), "warned: " + w.notified); w.notified = ""; m.Percent = 18; p.Tell(m.News(0xFF)); T.Pump(() => w.battery.Percent == 18); T.Eq(w.notified, "", "not twice");
        // a click while the battery is being read goes out right after it, once
        p.DelayMs = 120; w.AskBattery(); T.Ok(w.busy, "reading"); w.SwitchTo(1); w.SwitchTo(2); w.SwitchTo(1); T.Eq(w.switchingTo, 1, "shown as switching at once"); p.DelayMs = 0; T.Pump(() => !w.busy && w.switchingTo < 0); T.Eq(string.Join(",", m.Switches.ConvertAll(x => x.ToString()).ToArray()), "1", "one switch, to the first click"); T.Eq(w.status.Place, Place.Sent, "sent"); T.Ok(w.IsStale(), "reading is now the last known one"); T.Ok(w.Hint(1).StartsWith("Sent to My Tablet just now.\nThis PC can't see"), "honest: " + w.Hint(1)); T.Ok(w.BatteryHint().StartsWith("Last known battery: 18%"), "marked: " + w.BatteryHint());
        Thread.Sleep(200); T.Eq(p.Opens, p.Closed, "nothing left open after a switch");
        // nobody took it: it comes back after 5 seconds
        Thread.Sleep(3200); m.Host = 0; w.MouseMoved(0xB034); T.Eq(w.failedHost, 1, "failed switch shown"); T.Ok(w.message.StartsWith("The mouse is back. Is My Tablet asleep"), w.message); T.Eq(w.status.Place, Place.Here, "here again"); Thread.Sleep(1500); T.Pump(() => !w.busy);
        w.AskBattery(); m.Asleep = true; T.Pump(() => !w.busy); T.Ok(w.battery != null, "a missed reading keeps the last one"); m.Asleep = false;
        // compact
        w.prefs.Motion = MouseSwitcher.Motion.Off; w.prefs.Compact = true; T.Pump(() => w.model.Open == 0); w.Paint().Dispose(); T.Ok(w.view.Pill.Width < w.view.Full.Width * 0.7f, "compact is smaller"); w.Expand(); w.Paint().Dispose(); T.Ok(Math.Abs(w.view.Pill.Width - w.view.Full.Width) < 1, "opens fully"); Cursor.Position = new Point(900, 700); w.MaybeCollapse(); w.Paint().Dispose(); T.Ok(w.view.Pill.Width < w.view.Full.Width * 0.7f, "closes again"); w.prefs.Compact = false; w.Paint().Dispose(); T.Ok(Math.Abs(w.view.Pill.Width - w.view.Full.Width) < 1, "stays open when compact is off");
        // place
        set.Set("place", "own"); set.Set("x", 5000); set.Set("y", -300); w.Rebuild(); Rectangle a = Screen.PrimaryScreen.WorkingArea; Rectangle pill = Rectangle.Round(w.view.Full); pill.Offset(More.At(w)); T.Ok(a.Contains(Rectangle.Inflate(pill, -2, -2)), "kept on the screen: " + pill + " in " + a);
        Notch(w, set, m); w.prefs.Compact = false; w.prefs.Motion = MouseSwitcher.Motion.Off;
        ControlCenter sf = new ControlCenter(w, 1); sf.Show(); for (int i = 0; i < 5; i++) sf.Open(i, -1); sf.Close();
        w.Close(); Thread.Sleep(200); T.Eq(p.Opens, p.Closed, "all closed at the end");
        WidgetForm again = new WidgetForm(new Ports(new FakePort { Mouse = m, PcHost = 2 }), new Settings(f), "MY-PC"); T.Ok(again.battery != null && again.IsStale(), "after a restart the old reading is marked as old"); again.Dispose();
    }
}
