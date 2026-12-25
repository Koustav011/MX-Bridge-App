// Simulated MX Master 3S shared by two PCs. Not shipped to the PCs' program folder.
using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Imaging;
using System.IO; using System.Runtime.InteropServices; using System.Text; using System.Threading; using System.Windows.Forms;
using MouseSwitcher;

class FakeMouse {
    public string Name = "MX Master 3S"; public int Type = 3; public int Host = 0;
    public bool[] Paired = { true, true, false }; public string[] Names = { "DESKTOP-ONE", "HOME-PC-SECOND-ROOM", "" };
    public bool HasHostsInfo = true, Asleep, Refuse; public int Busy; public List<int> Switches = new List<int>();
    public byte ChangeIdx = 0x0A; public int Percent = 54, State = 0, LevelBits = 4, OldPercent = 60; public bool Unified = true, OldBattery;
    byte Idx(int id) { return id == 0x0005 ? (byte)3 : id == 0x1814 ? ChangeIdx : id == 0x1815 && HasHostsInfo ? (byte)0x0B : id == 0x1004 && Unified ? (byte)8 : id == 0x1000 && OldBattery ? (byte)9 : (byte)0; }
    // Returns reply frame, or null for silence.
    public byte[] Handle(byte[] q) {
        byte[] r = new byte[20]; r[0] = 0x11; r[1] = q[1]; r[2] = q[2]; r[3] = q[3]; int fn = q[3] >> 4;
        if (Busy > 0) { Busy--; return Err(q, 8); }
        if (q[2] == 0 && fn == 0) { r[4] = Idx(q[4] << 8 | q[5]); return r; }
        if (q[2] == 3) {
            byte[] n = Encoding.UTF8.GetBytes(Name);
            if (fn == 0) r[4] = (byte)n.Length; else if (fn == 1) Array.Copy(n, q[4], r, 4, Math.Min(16, n.Length - q[4])); else r[4] = (byte)Type;
            return r; }
        if (q[2] == ChangeIdx) {
            if (fn == 0) { r[4] = 3; r[5] = (byte)Host; return r; }
            if (Refuse) return Err(q, 2);
            Switches.Add(q[4]); Host = q[4]; return null; }
        if (q[2] == 0x0B) {
            if (fn == 0) { r[4] = 3; r[6] = 3; r[7] = (byte)Host; return r; }
            byte[] n = Encoding.UTF8.GetBytes(Names[q[4]]);
            r[4] = q[4];
            if (fn == 1) { r[5] = (byte)(Paired[q[4]] ? 1 : 0); r[8] = (byte)n.Length; r[9] = 24; return r; }
            if (fn == 3) { r[5] = q[5]; Array.Copy(n, q[5], r, 6, Math.Min(14, n.Length - q[5])); return r; } }
        if (q[2] == 8) { if (fn == 0) { r[4] = 15; r[5] = 3; return r; } if (fn == 1) { r[4] = (byte)Percent; r[5] = (byte)LevelBits; r[6] = (byte)State; r[7] = (byte)(State == 0 ? 0 : 1); return r; } }
        if (q[2] == 9 && fn == 0) { r[4] = (byte)OldPercent; r[5] = 50; r[6] = (byte)State; return r; }
        return Err(q, 7);
    }
    public byte[] News(byte device) { byte[] r = new byte[20]; r[0] = 0x11; r[1] = device; r[2] = 8; r[4] = (byte)Percent; r[5] = 4; r[6] = (byte)State; return r; }
    public static byte[] Err(byte[] q, byte code) { byte[] r = new byte[20]; r[0] = 0x11; r[1] = q[1]; r[2] = 0xFF; r[3] = q[2]; r[4] = q[3]; r[5] = code; return r; }
}
class FakePort : IPort {
    public FakeMouse Mouse; public int PcHost; public byte Slot; public FakeMouse Keyboard; public bool ShortOnly, Noise, DeadSilent; public int Pid = 0xB034;
    public int Opens, Closed, Sends; public List<FakeLink> Links = new List<FakeLink>(); public int DelayMs;
    public string Key { get { return "p" + Pid; } } public int ProductId { get { return Pid; } }
    public bool IsReceiver { get { return Slot != 0; } }
    public ILink Open() { Opens++; FakeLink l = new FakeLink { Port = this }; lock (Links) Links.Add(l); return l; }
    public void Tell(byte[] news) { lock (Links) foreach (FakeLink l in Links) if (l.Alive) l.Put(news); }
    public bool Send(byte[] f, FakeLink q) {
        Sends++; if (DelayMs > 0) Thread.Sleep(DelayMs);
        if (ShortOnly && f[0] != 0x10) return false;
        if (Noise) { q.Enqueue(new byte[] { 0x11, f[1], 0x05, 0x00, 1, 2, 3, 4 }); byte[] other = new byte[20]; Array.Copy(f, other, Math.Min(20, f.Length)); other[0]=0x11; other[3] ^= 1; other[4] = 77; q.Enqueue(other); q.Enqueue(FakeMouse.Err(other, 5)); }
        if (Slot != 0 && f[1] == 2 && Keyboard != null) { q.Enqueue(Keyboard.Handle(f)); return true; }
        if (Slot != 0 && f[1] != Slot || Mouse.Host != PcHost || Mouse.Asleep) {
            if (Slot != 0 && !DeadSilent) q.Enqueue(new byte[] { 0x10, f[1], 0x8F, f[2], f[3], 0x09, 0 });
            return true; }
        byte[] r = Mouse.Handle(f); if (r != null) q.Enqueue(r); return true;
    }
}
class FakeLink : ILink {
    public FakePort Port; readonly Queue<byte[]> q = new Queue<byte[]>(); bool gone, woken;
    public bool Alive { get { return !gone; } } public void Enqueue(byte[] b) { Put(b); }
    public void Put(byte[] b) { lock (q) { q.Enqueue(b); Monitor.PulseAll(q); } }
    public void Wake() { lock (q) { woken = true; Monitor.PulseAll(q); } }
    public void Dispose() { gone = true; Port.Closed++; Wake(); }
    public bool Send(byte[] f) { return Port.Send(f, this); }
    public byte[] Receive(int ms) { lock (q) { if (q.Count == 0 && !woken) Monitor.Wait(q, Math.Min(ms, ms > 5000 ? ms : 60)); woken = false; return q.Count > 0 ? q.Dequeue() : null; } }
}
class Ports : IPortFinder { public List<IPort> L = new List<IPort>(); public Ports(params IPort[] p) { L.AddRange(p); } public List<IPort> Find() { return L; } }

static class T {
    static int bad, good;
    public static void Ok(bool c, string what) { if (c) good++; else { bad++; Console.WriteLine("FAIL " + what); } }
    public static void Eq(object a, object b, string what) { Ok(Equals(a, b), what + ": got " + a + ", want " + b); }
    static string Hex(byte[] b) { return BitConverter.ToString(b).Replace("-", " "); }

    static void Protocol() {
        // Bytes as documented: root lookup of 0x1814, then setCurrentHost(host 2 = index 1).
        Eq(Hex(Hidpp.Build(0x10, 1, 0, 0, 0xA, new byte[] { 0x18, 0x14 })), "10 01 00 0A 18 14 00", "short lookup");
        Eq(Hex(Hidpp.Build(0x11, 0xFF, 0x0A, 1, 0xA, new byte[] { 1 })), "11 FF 0A 1A 01 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00", "long switch");
        Eq(DevicePath.LogitechProduct(@"\\?\HID#{00001812-0000-1000-8000-00805f9b34fb}_Dev_VID&02046d_PID&b034_REV&0011_d4aabbccddee&Col01#9&1a&0&0000#{378}"), 0xB034, "BLE path");
        Eq(DevicePath.LogitechProduct(@"\\?\HID#VID_046D&PID_C548&MI_01&Col01#8&2a&0&0000#{378}"), 0xC548, "USB path");
        Eq(DevicePath.LogitechProduct(@"\\?\HID#VID_045E&PID_0040#7&1#{378}"), -1, "other maker"); Eq(DevicePath.LogitechProduct(null), -1, "no path");
        Eq(DevicePath.DeviceKey(@"\\?\HID#VID_046D&PID_C548&MI_02&Col01#8&2a&0&0000#{4d}"), DevicePath.DeviceKey(@"\\?\hid#vid_046d&pid_c548&mi_02&col02#8&2a&0&0001#{4d}"), "collections grouped");
        Ok(DevicePath.DeviceKey(@"\\?\HID#VID_046D&PID_C548&MI_02&Col01#8&2a&0&0000#{4d}") != DevicePath.DeviceKey(@"\\?\hid#vid_046d&pid_c548&mi_02&col02#8&2b&0&0001#{4d}"), "two receivers kept apart");
        if (IntPtr.Size == 8) {
            Eq(Marshal.SizeOf(typeof(Native.InterfaceData)), 32, "SP_DEVICE_INTERFACE_DATA"); Eq(Marshal.SizeOf(typeof(Native.HidCaps)), 64, "HIDP_CAPS");
            Eq(Marshal.SizeOf(typeof(Native.HidAttributes)), 12, "HIDD_ATTRIBUTES"); Eq(Marshal.SizeOf(typeof(Native.RawInputDevice)), 16, "RAWINPUTDEVICE");
            Eq(Marshal.SizeOf(typeof(Native.RawInputHeader)), 24, "RAWINPUTHEADER"); Eq((int)Marshal.OffsetOf(typeof(Native.InterfaceDetail), "Path"), 4, "detail path offset"); }
    }
    static void Mouse() {
        foreach (int kind in new[] { 0, 1, 2, 3 }) {
            string k = "kind " + kind + " ";
            FakeMouse m = new FakeMouse(); FakePort p = new FakePort { Mouse = m, PcHost = 0, Noise = true };
            if (kind > 0) { p.Pid = 0xC548; p.Slot = 3; p.Keyboard = new FakeMouse { Name = "MX Keys", Type = 0 }; }
            if (kind == 2) p.ShortOnly = true; if (kind == 3) p.DeadSilent = true;
            MouseFinder f = new MouseFinder(new Ports(p)); MouseInfo i = f.Read();
            Ok(i != null, k + "found"); if (i == null) continue;
            Eq(i.Name, "MX Master 3S", k + "name"); Eq(i.CurrentHost, 0, k + "host"); Eq(i.Hosts.Count, 3, k + "hosts"); Eq(i.Device, kind > 0 ? (byte)3 : (byte)0xFF, k + "slot");
            Eq(i.Hosts[1].Name, "HOME-PC-SECOND-ROOM", k + "long name in pieces"); Eq(i.Hosts[2].Paired, false, k + "empty slot");
            Eq(m.Switches.Count, 0, k + "reading never switches");
            Eq(f.SwitchTo(2), SwitchResult.NothingPaired, k + "empty channel refused"); Eq(f.SwitchTo(7), SwitchResult.NothingPaired, k + "bad channel"); Eq(f.SwitchTo(0), SwitchResult.AlreadyThere, k + "same channel");
            Eq(m.Switches.Count, 0, k + "nothing sent so far");
            m.ChangeIdx = 0x0D;                      // firmware moved the feature
            Eq(f.SwitchTo(1), SwitchResult.Sent, k + "sent"); Eq(m.Host, 1, k + "moved"); Eq(m.Switches.Count, 1, k + "sent once");
            Eq(f.CurrentHost(), -1, k + "gone from here"); Eq(f.SwitchTo(0), SwitchResult.MouseNotHere, k + "cannot pull back"); Eq(m.Switches.Count, 1, k + "still once");
            m.Host = 0; Eq(f.CurrentHost(), 0, k + "back");
            m.Refuse = true; Eq(f.SwitchTo(1), SwitchResult.Refused, k + "refusal reported"); m.Refuse = false;
            if (kind == 0) { m.Busy = 2; Eq(f.CurrentHost(), 0, k + "busy retried"); }
            if (kind > 0) Eq(p.Keyboard.Switches.Count, 0, k + "keyboard untouched");
        }
        FakeMouse n = new FakeMouse { HasHostsInfo = false }; MouseInfo o = new MouseFinder(new Ports(new FakePort { Mouse = n })).Read();
        Ok(o.Hosts[2].Paired == null, "no host table: unknown, still offered");
        FakeMouse kb = new FakeMouse { Name = "MX Keys", Type = 0 }; Ok(new MouseFinder(new Ports(new FakePort { Mouse = kb })).Read() == null, "keyboard alone is not a mouse");
        FakeMouse m705 = new FakeMouse { Name = "M720 Triathlon" }; MouseInfo best = new MouseFinder(new Ports(new FakePort { Mouse = m705, Pid = 0xB015 }, new FakePort { Mouse = new FakeMouse() })).Read(); Eq(best.Name, "MX Master 3S", "MX Master wins");
        Ok(new MouseFinder(new Ports()).Read() == null, "nothing connected");
    }
    static void Knowledge(string dir) {
        Status s = new Status(); s.Hosts.Add(new HostSlot { Paired = true }); s.Hosts.Add(new HostSlot { Paired = true, Name = "OTHER" }); s.Hosts.Add(new HostSlot { Paired = false });
        string file = Path.Combine(dir, "settings.txt"); File.Delete(file); Settings set = new Settings(file);
        s.Seen(0); Eq(s.ActiveHost, 0, "here"); s.SentAway(1); s.NoAnswer(); Eq(s.ActiveHost, 1, "sent stays sent"); set.Remember(s); set.SetName(1, " Bed=room \r\nPC "); 
        Status b = new Settings(file).Recall(); Eq(b.ActiveHost, 1, "remembered"); Eq(b.Shown().Count, 2, "empty hidden"); Eq(b.Label(1, new Settings(file), "ME"), "Bed=room   PC", "own name"); Eq(b.Label(0, new Settings(file), "ME"), "ME", "this PC");
        b.Seen(-1); Eq(b.ActiveHost, 0, "moved here"); b.NoAnswer(); Eq(b.ActiveHost, -1, "silent is not a guess");
        File.WriteAllText(file, "hosts=abc\nx=\n=3\nsent=9\ngarbage"); Eq(new Settings(file).Recall().Place, Place.Unknown, "broken settings file");
        StillHereCheck c = new StillHereCheck(); int asks = 0; for (int t = 0; t < 3600; t++) if (c.Due(t)) asks++; Eq(asks, 3, "asks three times an hour, then rests"); c.Moved(); Ok(!c.Due(5) && c.Due(21), "asks again after a move");
        FakeMouse m = new FakeMouse(); string r = CheckReport.Write(new Ports(new FakePort { Mouse = m }), new List<HidInterface>(), "ME"); Ok(r.StartsWith("RESULT: ready") && m.Switches.Count == 0, "check report"); Console.WriteLine(r);
        m.Asleep = true; Ok(CheckReport.Write(new Ports(new FakePort { Mouse = m }), new List<HidInterface>(), "ME").StartsWith("RESULT: your mouse didn't"), "check without mouse");
    }
    public static void Pump(Func<bool> until) { DateTime end = DateTime.UtcNow.AddSeconds(8); for (int i = 0; i < 6; i++) { Application.DoEvents(); Thread.Sleep(10); } while (!until() && DateTime.UtcNow < end) { Application.DoEvents(); Thread.Sleep(10); } Application.DoEvents(); }
    static void Shot(Form f, string file) { Application.DoEvents(); using (Bitmap b = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height)); b.Save(file, ImageFormat.Png); } }
    static void Window(string dir) {
        FakeMouse m = new FakeMouse(); string fa = Path.Combine(dir, "a.txt"), fb = Path.Combine(dir, "b.txt"); File.Delete(fa); File.Delete(fb);
        WidgetForm a = new WidgetForm(new Ports(new FakePort { Mouse = m, PcHost = 0 }), new Settings(fa), "DESKTOP-ONE"), b = new WidgetForm(new Ports(new FakePort { Mouse = m, PcHost = 1 }), new Settings(fb), "HOME-PC");
        a.Show(); b.Show(); Pump(() => !a.busy && !b.busy);
        Eq(a.status.Place, Place.Here, "PC1 sees it"); Eq(b.status.Place, Place.Unknown, "PC2 has not met it"); Shot(a, dir + "/1-pc1-here.png"); Shot(b, dir + "/2-pc2-first-start.png");
        a.SwitchTo(1); Shot(a, dir + "/3-switching.png"); Pump(() => !a.busy); Eq(m.Host, 1, "clicked over"); Eq(a.status.ActiveHost, 1, "PC1 shows PC2");
        a.MouseMoved(0xB034); Eq(a.status.ActiveHost, 1, "last twitch ignored"); Shot(a, dir + "/4-pc1-sent.png");
        Thread.Sleep(5100); b.MouseMoved(0xB034); Pump(() => !b.busy); Eq(b.status.ActiveHost, 1, "PC2 shows PC2"); Shot(b, dir + "/5-pc2-here.png");
        b.SwitchTo(0); Pump(() => !b.busy); Eq(m.Host, 0, "and back"); Eq(b.status.ActiveHost, 0, "PC2 shows PC1"); a.MouseMoved(0xC548); Eq(a.status.ActiveHost, 1, "another Logitech mouse ignored"); a.MouseMoved(0xB034); Eq(a.status.ActiveHost, 0, "PC1 at once"); Pump(() => !a.busy);
        b.SwitchTo(1); Pump(() => !b.busy); Ok(b.message.StartsWith("The mouse isn't answering"), "explains itself: " + b.message); Eq(b.failedHost, 1, "shown as failed"); Shot(b, dir + "/6-message.png"); Eq(m.Host, 0, "stays put");
        m.Refuse = true; a.SwitchTo(1); Pump(() => !a.busy); Eq(a.status.ActiveHost, 0, "refused: still PC1"); 
        a.Close(); b.Close();
        WidgetForm again = new WidgetForm(new Ports(new FakePort { Mouse = m, PcHost = 1 }), new Settings(fb), "HOME-PC"); again.Show(); Pump(() => !again.busy); Eq(again.status.ActiveHost, 0, "PC2 restarted, still shows PC1"); again.Close();
    }
    static int Main(string[] a) { Directory.CreateDirectory(a[0]); string what = a.Length > 1 ? a[1] : "core"; if (what == "route") { RouteHost.Run(a[0]); return 0; } if (what == "core") { Protocol(); Mouse(); Knowledge(a[0]); More.Core(a[0]); } if (what == "window") Window(a[0]); if (what == "more") More.Window(a[0]); if (what == "looks") Looks.All(a[0]); if (what == "center") { Center.Core(a[0]); Center.Window(a[0]); } Console.WriteLine(good + " passed, " + bad + " failed"); return bad; }
}
