// The mouse's battery: what it reports, hearing its news, and when to warn.
// Every figure comes from the mouse. When it gives none, there is none.

using System;
using System.Globalization;
using System.Threading;

namespace MouseSwitcher
{
    public enum Charge { Unknown, Discharging, Charging, Full, Problem }

    public class BatteryReading
    {
        public int Percent = -1;            // -1: the mouse gave no figure
        public string Level = "";           // its own word when it gives no figure
        public Charge Charge = Charge.Unknown;
        public DateTime At = Clock.Now;

        // One settings value: percent|charge|time
        public string Save()
        {
            return Percent.ToString(CultureInfo.InvariantCulture) + "|" + (int)Charge + "|" + At.ToString("o", CultureInfo.InvariantCulture);
        }

        public static BatteryReading Load(string text)
        {
            string[] p = (text ?? "").Split('|');
            int percent, charge;
            DateTime at;
            if (p.Length != 3 || !int.TryParse(p[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out percent) || percent < 0 || percent > 100
                || !int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out charge) || charge < 0 || charge > 4
                || !DateTime.TryParse(p[2], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out at)) return null;
            at = at.ToUniversalTime();
            if (at > Clock.Now.AddMinutes(5) || at < Clock.Now.AddDays(-14)) return null;   // too old to mean anything
            BatteryReading b = new BatteryReading();
            b.Percent = percent;
            b.Charge = (Charge)charge;
            b.At = at;
            return b;
        }
    }

    // Turns the mouse's bytes into a reading. Layouts as in Solaar and the Linux kernel driver.
    public static class BatteryCodec
    {
        public static BatteryReading Read(int feature, byte[] d)
        {
            if (d == null || d.Length < 3) return null;
            BatteryReading b = new BatteryReading();
            if (feature == Hidpp.FeatureUnifiedBattery)
            {
                // percent, level (8 full, 4 good, 2 low, 1 critical), charging state, cable
                b.Level = d[1] == 8 ? "Full" : d[1] == 4 ? "Good" : d[1] == 2 ? "Low" : d[1] == 1 ? "Critical" : "";
                b.Charge = d[2] == 0 ? Charge.Discharging : d[2] == 1 || d[2] == 2 ? Charge.Charging : d[2] == 3 ? Charge.Full : Charge.Problem;
            }
            else if (feature == Hidpp.FeatureBatteryStatus)
            {
                // percent, next lower step, state
                b.Charge = d[2] == 0 ? Charge.Discharging : d[2] == 1 || d[2] == 2 || d[2] == 4 ? Charge.Charging : d[2] == 3 ? Charge.Full : Charge.Problem;
            }
            else return null;
            if (d[0] >= 1 && d[0] <= 100) b.Percent = d[0];
            else if (b.Charge == Charge.Full) b.Percent = 100;      // the mouse itself says "complete"
            return b.Percent < 0 && b.Level.Length == 0 && b.Charge == Charge.Problem ? null : b;
        }

        // News the mouse sends by itself: same feature, function 0, no program's id.
        public static BatteryReading News(byte[] message, byte device, int feature, byte index)
        {
            if (message == null || message.Length < 7 || message[2] != index || message[3] != 0) return null;
            if (message[0] != Hidpp.ShortReport && message[0] != Hidpp.LongReport) return null;
            if (message[1] != device && !(device == Hidpp.DirectDevice && message[1] == 0)) return null;
            byte[] d = new byte[message.Length - 4];
            Array.Copy(message, 4, d, 0, d.Length);
            return Read(feature, d);
        }
    }

    // Waits for that news on its own thread. It writes nothing to the mouse, ever.
    public class BatteryListener
    {
        readonly object gate = new object();
        volatile bool stopped;
        ILink link;

        public BatteryListener(IPort port, byte device, int feature, byte index, Action<BatteryReading> heard)
        {
            Thread t = new Thread(delegate()
            {
                ILink l = null;
                try
                {
                    l = port.Open();
                    if (l == null) return;
                    lock (gate) link = l;
                    while (!stopped && l.Alive)
                    {
                        BatteryReading b = BatteryCodec.News(l.Receive(300000), device, feature, index);
                        if (b != null && !stopped) heard(b);
                    }
                }
                catch (Exception) { }                       // the regular reading still works
                finally { lock (gate) link = null; if (l != null) l.Dispose(); }
            });
            t.IsBackground = true;
            t.Name = "battery news";
            t.Start();
        }

        public void Stop()
        {
            stopped = true;
            lock (gate) if (link != null) link.Wake();
        }
    }

    public enum BatteryAlert { None, Low, Critical, Full }

    // One warning for each step down, one "full" for each charge. No repeats.
    public class AlertGate
    {
        public const int LowAt = 20, CriticalAt = 10, ClearAt = 25;

        public int Told;                    // 0, 20, 10, or 100 for "full"
        public bool WasCharging;

        public BatteryAlert Next(BatteryReading b)
        {
            if (b == null || b.Percent < 0) return BatteryAlert.None;
            if (b.Charge == Charge.Charging) { WasCharging = true; Told = 0; return BatteryAlert.None; }
            if (b.Charge == Charge.Full)
            {
                bool news = WasCharging && Told != 100;
                WasCharging = false;
                Told = 100;
                return news ? BatteryAlert.Full : BatteryAlert.None;
            }
            if (b.Charge != Charge.Discharging) return BatteryAlert.None;
            WasCharging = false;
            if (Told == 100 || b.Percent >= ClearAt) Told = 0;
            if (b.Percent <= CriticalAt && Told != 10) { Told = 10; return BatteryAlert.Critical; }
            if (b.Percent <= LowAt && Told == 0) { Told = 20; return BatteryAlert.Low; }
            return BatteryAlert.None;
        }
    }
}
