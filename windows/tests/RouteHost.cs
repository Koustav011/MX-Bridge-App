// Up to three Windows PCs for the route tests: the real widget, its real decisions and messages, behind a made-up mouse in another program.
// Reads one command a line, asks for the mouse's answers with "tx", and ends every command with "ok" and what the bar shows.
using System; using System.Collections.Generic; using System.Drawing; using System.Globalization; using System.IO; using System.Reflection; using System.Text; using System.Threading; using System.Windows.Forms;
using MouseSwitcher;

static class RouteHost {
    static TextReader input; static TextWriter output; static readonly object line = new object(); static double at; static readonly DateTime start = new DateTime(2026, 12, 26, 0, 0, 0, DateTimeKind.Utc);
    static string Ask(string what) { lock (line) { output.WriteLine(what); output.Flush(); return input.ReadLine(); } }
    static string Hex(byte[] b) { StringBuilder s = new StringBuilder(); foreach (byte x in b) s.Append(x.ToString("x2")); return s.ToString(); }
    static byte[] Bytes(string h) { byte[] b = new byte[h.Length / 2]; for (int i = 0; i < b.Length; i++) b[i] = byte.Parse(h.Substring(i * 2, 2), NumberStyles.HexNumber); return b; }

    class Port : IPort, IPortFinder {
        public string Id; public bool Near, Receiver; public int Opened, Closed;
        public string Key { get { return "p" + Id; } } public int ProductId { get { return Receiver ? 0xC548 : 0xB034; } } public bool IsReceiver { get { return Receiver; } }
        public List<IPort> Find() { List<IPort> l = new List<IPort>(); if (Near || Receiver) l.Add(this); return l; }       // a receiver stays plugged in when the mouse is away
        public ILink Open() { if (!Near && !Receiver) return null; Interlocked.Increment(ref Opened); return new Wire { Port = this }; }
    }
    class Wire : ILink {
        public Port Port; readonly Queue<byte[]> q = new Queue<byte[]>(); bool gone, woken; public bool Alive { get { return !gone; } }
        public void Wake() { lock (q) { woken = true; Monitor.PulseAll(q); } }
        public void Dispose() { if (!gone) Interlocked.Increment(ref Port.Closed); gone = true; Wake(); }
        public bool Send(byte[] f) {
            string r = Ask("tx " + Port.Id + " " + Hex(f));
            if (r == "fail") return false;
            if (r == "gone") { Port.Near = false; return true; }
            lock (q) { foreach (string one in r.Split(',')) if (one != "-") q.Enqueue(Bytes(one)); }
            return true; }
        public byte[] Receive(int ms) { lock (q) { if (q.Count == 0 && !woken && ms > 5000) Monitor.Wait(q, ms); woken = false; return q.Count > 0 ? q.Dequeue() : null; } }
    }

    class Pc { public WidgetForm Bar; public Port Port; public Settings Set; }

    static void Settle(WidgetForm w) { DateTime end = DateTime.UtcNow.AddSeconds(20); do { Application.DoEvents(); if (w.busy) Thread.Sleep(1); } while (w.busy && DateTime.UtcNow < end); Application.DoEvents(); if (w.busy) throw new Exception("never finished"); }

    static string Show(Pc p) {
        WidgetForm w = p.Bar; StringBuilder s = new StringBuilder("ok {\"place\":\"" + w.status.Place + "\",\"this\":" + w.status.ThisHost + ",\"active\":" + w.status.ActiveHost + ",\"looks\":[");
        for (int i = 0; i < 3; i++) { DeviceButton b = w.model.Buttons.Find(delegate(DeviceButton x) { return x.Host == i; }); s.Append(i > 0 ? "," : "").Append(b == null ? "null" : "\"" + b.Link + "\""); }
        return s.Append("],\"message\":" + Json.Quote(w.message) + ",\"told\":" + Json.Quote(w.notified) + ",\"percent\":" + (w.battery == null ? -1 : w.battery.Percent) + ",\"charging\":" + (w.battery != null && w.battery.Charge == Charge.Charging ? "true" : "false") + ",\"stale\":" + (w.model.Stale ? "true" : "false") + ",\"open\":" + (p.Port.Opened - p.Port.Closed) + "}").ToString();
    }

    static Pc Make(string id, bool receiver, string file) {
        Pc p = new Pc { Port = new Port { Id = id, Receiver = receiver }, Set = new Settings(file) };
        p.Bar = new WidgetForm(p.Port, p.Set, "PC-" + id); p.Bar.prefs.Motion = Motion.Off;
        IntPtr h = p.Bar.Handle; if (h == IntPtr.Zero) throw new Exception("no window"); return p;                          // a real window, never shown
    }

    public static void Run(string dir) {
        input = Console.In; output = Console.Out;
        Clock.Source = delegate { return start.AddMilliseconds(at); };
        Clock.Waiting = delegate(int ms) { at = double.Parse(Ask("wait " + ms), CultureInfo.InvariantCulture); };
        Dictionary<string, Pc> all = new Dictionary<string, Pc>(); int made = 0; MethodInfo tick = typeof(WidgetForm).GetMethod("Tick", BindingFlags.Instance | BindingFlags.NonPublic);
        for (string l; (l = input.ReadLine()) != null; ) {
            string[] c = l.Split(' '); string id = c.Length > 1 ? c[1] : ""; Pc p; all.TryGetValue(id, out p);
            try {
                if (c[0] == "quit") return;
                if (c[0] == "clear") { foreach (Pc x in all.Values) x.Bar.Dispose(); all.Clear(); output.WriteLine("ok {}"); output.Flush(); continue; }
                if (c[0] == "time") { at = double.Parse(id, CultureInfo.InvariantCulture); output.WriteLine("ok {}"); output.Flush(); continue; }
                if (c[0] == "new") { string f = Path.Combine(dir, "route-" + made++ + ".txt"); File.Delete(f); all[id] = p = Make(id, c[2] == "bolt", f); }
                else if (c[0] == "restart") { bool near = p.Port.Near; string f = (string)typeof(Settings).GetField("file", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(p.Set); p.Bar.Dispose(); all[id] = p = Make(id, p.Port.Receiver, f); p.Port.Near = near; p.Bar.Look(); }
                else if (c[0] == "check") { p.Port.Near = true; p.Bar.Look(); }
                else if (c[0] == "near") { p.Port.Near = c[2] == "1"; if (p.Port.Near) p.Bar.MouseMoved(p.Port.ProductId); }
                else if (c[0] == "moved") p.Bar.MouseMoved(p.Port.ProductId);
                else if (c[0] == "tick") tick.Invoke(p.Bar, null);
                else if (c[0] == "battery") p.Bar.AskBattery();
                else if (c[0] == "tap") foreach (string t in c[2].Split(',')) p.Bar.SwitchTo(int.Parse(t));                 // several: before the first has finished
                Settle(p.Bar); output.WriteLine(Show(p));
            } catch (Exception x) { output.WriteLine("bad " + (x.InnerException ?? x).ToString().Replace("\r", "").Replace("\n", " | ")); }
            output.Flush();
        }
    }
}
