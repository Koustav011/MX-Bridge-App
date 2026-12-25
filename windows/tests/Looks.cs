// Draws the bar and the settings for the previews. Values here are samples.
using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Imaging; using System.IO; using System.Windows.Forms;
using MouseSwitcher; using Link = MouseSwitcher.Link;
static class Looks {
    static WidgetModel M(int chosen, Link link, int percent, Charge c) {
        WidgetModel m = new WidgetModel { Percent = percent < 0 ? "--%" : percent + "%", Level = percent / 100f, Charge = c }; string[] n = { "Bolt receiver", "My Tablet", "Desktop" };
        for (int i = 0; i < 3; i++) { DeviceButton b = new DeviceButton { Host = i, Name = n[i], Link = i == chosen ? link : Link.None }; b.On.Go(i == chosen ? 1 : 0, 0); m.Buttons.Add(b); }
        if (chosen >= 0) { m.Summary = n[chosen]; m.SummaryLink = link; } else m.Summary = "Not connected"; return m; }
    static void Save(string file, WidgetModel m, Palette p, float scale) {
        using (WidgetView v = new WidgetView(scale)) using (Bitmap t = new Bitmap(1, 1)) using (Graphics tg = Graphics.FromImage(t)) { v.Arrange(tg, m);
            using (Bitmap b = new Bitmap(v.Canvas.Width, v.Canvas.Height, PixelFormat.Format32bppPArgb)) { using (Graphics g = Graphics.FromImage(b)) v.Draw(g, m, p); b.Save(file, ImageFormat.Png); } } }
    static void Grab(Form f, string file) { f.TopMost = true; f.BringToFront(); DateTime until = DateTime.UtcNow.AddMilliseconds(350); T.Pump(() => DateTime.UtcNow > until); using (Bitmap b = new Bitmap(f.ClientSize.Width, f.ClientSize.Height)) { using (Graphics g = Graphics.FromImage(b)) g.CopyFromScreen(f.PointToScreen(Point.Empty), Point.Empty, b.Size); b.Save(file); } }
    public static void All(string dir) {
        foreach (Palette p in new[] { Palette.Light, Palette.Dark }) { string t = dir + "/" + (p.IsDark ? "dark-" : "light-"); float s = 2;
            Save(t + "1-connected.png", M(1, Link.Connected, 54, Charge.Charging), p, s);
            WidgetModel m = M(2, Link.Connected, 82, Charge.Discharging); m.Buttons[0].Hover.Go(1, 0); Save(t + "2-hover.png", m, p, s);
            Save(t + "3-switching.png", M(1, Link.Switching, 82, Charge.Discharging), p, s);
            m = M(1, Link.Sent, 82, Charge.Discharging); m.Stale = true; Save(t + "4-sent.png", m, p, s);
            m = M(1, Link.Failed, 38, Charge.Discharging); m.Buttons[2].Link = Link.Connected; m.Buttons[2].On.Go(1, 0); m.Line = "The mouse is back. Is My Tablet asleep, or its Bluetooth off?"; Save(t + "5-failed.png", m, p, s);
            Save(t + "6-low.png", M(2, Link.Connected, 17, Charge.Discharging), p, s); Save(t + "7-critical.png", M(2, Link.Connected, 8, Charge.Discharging), p, s); Save(t + "8-full.png", M(2, Link.Connected, 100, Charge.Full), p, s);
            m = M(-1, Link.None, -1, Charge.Unknown); m.MouseFaint = true; Save(t + "9-unknown.png", m, p, s);
            m = M(2, Link.Connected, 82, Charge.Discharging); m.Open = 0; Save(t + "a-compact.png", m, p, s); m.Open = 0.55f; Save(t + "b-halfway.png", m, p, s);
            Save(t + "c-100.png", M(1, Link.Connected, 54, Charge.Charging), p, 1); Save(t + "d-150.png", M(1, Link.Connected, 54, Charge.Charging), p, 1.5f); }
        string f = Path.Combine(dir, "looks.txt"); File.Delete(f); Settings set = new Settings(f); set.SetName(2, "Desktop");
        WidgetForm w = new WidgetForm(new Ports(new FakePort { Mouse = new FakeMouse { Host = 0, Paired = new[] { true, true, true }, Names = new[] { "Bolt Receiver", "My Tablet", "DESKTOP-THREE" } } }), set, "Bolt receiver"); w.Show(); T.Pump(() => !w.busy); w.prefs.SetShortcut(1, "Ctrl+Alt+2");
        ControlCenter sf = new ControlCenter(w, 1.5f); sf.Show(); sf.Location = new Point(0, 0);
        for (int i = 0; i < 5; i++) { sf.Open(i, -1); Grab(sf, dir + "/center-" + (i + 1) + ".png"); }
        foreach (Skin k in Skin.All) { sf.Open(0, -1); sf.ChooseTheme(k); Grab(sf, dir + "/center-theme-" + k.Id + ".png"); }
        string file = Path.Combine(dir, "sample.json"); sf.ExportTo(file); File.WriteAllText(file, File.ReadAllText(file).Replace("signal", "iris").Replace("\"compact\": false", "\"compact\": true")); sf.Open(4, -1); sf.ImportFrom(file); Grab(sf, dir + "/center-import.png"); sf.Close();
        w.Close(); }
}
