// Finds the mouse, reads it and moves it.
// Logitech mice accept "HID++" messages: feature 0x1814 moves the mouse, 0x1815
// knows the device names, 0x1004 (or 0x1000) reports the battery.
// Protocol facts were checked against the mxswitch (MIT) and Solaar projects.

using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;

namespace MouseSwitcher
{
    // An open connection that carries whole HID++ messages.
    public interface ILink : IDisposable
    {
        bool Send(byte[] frame);            // false: could not be written
        byte[] Receive(int timeoutMs);      // null: nothing arrived in time
        bool Alive { get; }                 // false: closed, or the mouse left
        void Wake();                        // makes a waiting Receive return
    }

    // One Logitech connection on this PC: a Bluetooth device or a receiver.
    public interface IPort
    {
        string Key { get; }
        int ProductId { get; }
        bool IsReceiver { get; }
        ILink Open();                       // null: could not be opened
    }

    public interface IPortFinder { List<IPort> Find(); }

    public class HostSlot
    {
        public bool? Paired;                // null: the mouse did not say
        public string Name = "";            // as stored in the mouse
    }

    public class MouseInfo
    {
        public string PortKey;
        public int ProductId;
        public bool ViaReceiver;
        public byte Device;
        public byte ChangeHostIndex;
        public string Name = "";
        public int Type = -1;               // 3 = mouse
        public int CurrentHost;             // zero-based
        public List<HostSlot> Hosts = new List<HostSlot>();
        public int BatteryFeature;          // 0: this mouse has no battery report
        public byte BatteryIndex;
        public BatteryReading Battery;      // null: not read
    }

    public enum SwitchResult { Sent, AlreadyThere, NothingPaired, MouseNotHere, Refused }

    public class HidppSession : IDisposable
    {
        readonly ILink link;
        readonly byte device;
        byte report = Hidpp.LongReport;
        int softwareId = 0x08 + (Environment.TickCount & 7);    // so two readers rarely share one

        public byte LastError;

        public HidppSession(ILink link, byte device) { this.link = link; this.device = device; }
        public void Dispose() { link.Dispose(); }

        // Returns the reply's parameters, or null.
        public byte[] Call(byte feature, int function, int timeoutMs, params byte[] args)
        {
            for (int attempt = 0; attempt < 3; attempt++)
            {
                LastError = 0;
                byte[] request = Next(feature, function, args);
                if (!link.Send(request)) return null;
                int start = Environment.TickCount;
                while (true)
                {
                    int left = timeoutMs - unchecked(Environment.TickCount - start);
                    if (left <= 0) return null;
                    byte[] reply = link.Receive(left);
                    if (reply == null) return null;
                    Verdict v = Hidpp.Classify(reply, request);
                    if (v == Verdict.Match)
                    {
                        byte[] data = new byte[reply.Length - 4];
                        Array.Copy(reply, 4, data, 0, data.Length);
                        return data;
                    }
                    if (v == Verdict.Error) { LastError = reply[5]; break; }
                }
                if (LastError != Hidpp.ErrorBusy) return null;
                Clock.Wait(80);
            }
            return null;
        }

        // For the switch itself. A mouse that obeys leaves at once and says nothing.
        // Returns false only when it could not be written or the mouse refused.
        public bool Tell(byte feature, int function, params byte[] args)
        {
            LastError = 0;
            byte[] request = Next(feature, function, args);
            if (!link.Send(request)) return false;
            int start = Environment.TickCount;
            while (true)
            {
                int left = 250 - unchecked(Environment.TickCount - start);
                byte[] reply = left > 0 ? link.Receive(left) : null;
                if (reply == null) return true;
                Verdict v = Hidpp.Classify(reply, request);
                if (v == Verdict.Error) { LastError = reply[5]; return false; }
                if (v == Verdict.Match) return true;
            }
        }

        // 0 means the device does not have the feature, or did not answer.
        public byte FindFeature(int id, int timeoutMs)
        {
            byte[] r = Call(0, 0, timeoutMs, (byte)(id >> 8), (byte)id);
            return r == null ? (byte)0 : r[0];
        }

        // Some connections only take short messages.
        public void UseShortReports() { report = Hidpp.ShortReport; }

        byte[] Next(byte feature, int function, byte[] args)
        {
            softwareId = softwareId >= 0x0F ? 0x08 : softwareId + 1;
            return Hidpp.Build(report, device, feature, function, softwareId, args);
        }
    }

    public class MouseFinder
    {
        const int ProbeMs = 400;
        const int CallMs = 700;

        readonly IPortFinder ports;
        volatile MouseInfo known;

        public MouseFinder(IPortFinder ports) { this.ports = ports; }

        // The best Logitech mouse that answers on this PC now, or null.
        public MouseInfo Read()
        {
            MouseInfo best = null;
            foreach (IPort port in ports.Find())
            {
                byte first = port.IsReceiver ? (byte)1 : Hidpp.DirectDevice;
                byte last = port.IsReceiver ? (byte)6 : Hidpp.DirectDevice;
                for (int d = first; d <= last; d++)
                {
                    MouseInfo m = ReadOne(port, (byte)d);
                    if (m != null && (best == null || Rank(m) < Rank(best))) best = m;
                }
            }
            if (best != null) known = best;     // keep the last one: it will come back
            return best;
        }

        // The channel the mouse is on if it answers here, or -1. One short question.
        public int CurrentHost()
        {
            if (known == null) return -1;
            using (HidppSession s = OpenKnown())
            {
                if (s == null) return -1;
                return ReadHost(s);
            }
        }

        // The battery, if the mouse answers here; otherwise null. Never a guess.
        public BatteryReading ReadBattery()
        {
            if (known == null || known.BatteryFeature == 0) return null;
            using (HidppSession s = OpenKnown())
            {
                if (s == null) return null;
                ReadBattery(s, known);
                return known.Battery;
            }
        }

        // Hears the mouse's own battery news (cable in, cable out, a new level).
        // It only listens, so it can't get in the way of a switch.
        public BatteryListener ListenForBattery(Action<BatteryReading> heard)
        {
            MouseInfo m = known;
            if (m == null || m.BatteryFeature == 0) return null;
            foreach (IPort port in ports.Find())
                if (port.Key == m.PortKey) return new BatteryListener(port, m.Device, m.BatteryFeature, m.BatteryIndex, heard);
            return null;
        }

        // Never sends the mouse to a channel that is known to be empty.
        public SwitchResult SwitchTo(int host)
        {
            if (CurrentHost() < 0 && Read() == null) return SwitchResult.MouseNotHere;
            if (host < 0 || host >= known.Hosts.Count) return SwitchResult.NothingPaired;
            if (known.Hosts[host].Paired == false) return SwitchResult.NothingPaired;
            using (HidppSession s = OpenKnown())
            {
                if (s == null) return SwitchResult.MouseNotHere;
                int now = ReadHost(s);
                if (now < 0) return SwitchResult.MouseNotHere;
                if (now == host) return SwitchResult.AlreadyThere;
                return s.Tell(known.ChangeHostIndex, 1, (byte)host) ? SwitchResult.Sent : SwitchResult.Refused;
            }
        }

        // Index of ChangeHost can move after a firmware update, so it is looked
        // up again each time the mouse is opened, never assumed.
        HidppSession OpenKnown()
        {
            foreach (IPort port in ports.Find())
            {
                if (port.Key != known.PortKey) continue;
                byte index;
                HidppSession s = OpenFor(port, known.Device, out index);
                if (s == null) return null;
                known.ChangeHostIndex = index;
                return s;
            }
            return null;
        }

        int ReadHost(HidppSession s)
        {
            byte[] r = s.Call(known.ChangeHostIndex, 0, CallMs);
            return r == null ? -1 : r[1];
        }

        static HidppSession OpenFor(IPort port, byte device, out byte index)
        {
            index = 0;
            ILink link = port.Open();
            if (link == null) return null;
            HidppSession s = new HidppSession(link, device);
            index = s.FindFeature(Hidpp.FeatureChangeHost, ProbeMs);
            if (index == 0 && s.LastError == 0 && port.IsReceiver)
            {
                s.UseShortReports();
                index = s.FindFeature(Hidpp.FeatureChangeHost, ProbeMs);
            }
            if (index != 0) return s;
            s.Dispose();
            return null;
        }

        static MouseInfo ReadOne(IPort port, byte device)
        {
            byte index;
            using (HidppSession s = OpenFor(port, device, out index))
            {
                if (s == null) return null;
                byte[] host = s.Call(index, 0, CallMs);
                if (host == null || host[0] == 0) return null;

                MouseInfo m = new MouseInfo();
                m.PortKey = port.Key;
                m.ProductId = port.ProductId;
                m.ViaReceiver = port.IsReceiver;
                m.Device = device;
                m.ChangeHostIndex = index;
                m.CurrentHost = host[1];
                for (int i = 0; i < Math.Min((int)host[0], 8); i++) m.Hosts.Add(new HostSlot());
                ReadName(s, m);
                if (Rank(m) > 1) return null;       // a keyboard also has channels
                ReadHosts(s, m);
                ReadBattery(s, m);
                return m;
            }
        }

        static void ReadBattery(HidppSession s, MouseInfo m)
        {
            m.Battery = null;
            m.BatteryFeature = 0;
            byte index = s.FindFeature(Hidpp.FeatureUnifiedBattery, CallMs);
            if (index != 0)
            {
                m.BatteryFeature = Hidpp.FeatureUnifiedBattery;
                m.BatteryIndex = index;
                m.Battery = BatteryCodec.Read(m.BatteryFeature, s.Call(index, 1, CallMs));
                return;
            }
            if (s.LastError != 0) return;
            index = s.FindFeature(Hidpp.FeatureBatteryStatus, CallMs);
            if (index == 0) return;
            m.BatteryFeature = Hidpp.FeatureBatteryStatus;
            m.BatteryIndex = index;
            m.Battery = BatteryCodec.Read(m.BatteryFeature, s.Call(index, 0, CallMs));
        }

        static int Rank(MouseInfo m)
        {
            if (m.Name.IndexOf("MX Master", StringComparison.OrdinalIgnoreCase) >= 0) return 0;
            return m.Type == 3 ? 1 : 2;
        }

        static void ReadName(HidppSession s, MouseInfo m)
        {
            byte index = s.FindFeature(Hidpp.FeatureName, CallMs);
            if (index == 0) return;
            byte[] r = s.Call(index, 2, CallMs);
            if (r != null) m.Type = r[0];
            r = s.Call(index, 0, CallMs);
            if (r != null) m.Name = ReadText(s, index, 1, r[0], 0, null);
        }

        static void ReadHosts(HidppSession s, MouseInfo m)
        {
            byte index = s.FindFeature(Hidpp.FeatureHostsInfo, CallMs);
            if (index == 0) return;
            byte[] caps = s.Call(index, 0, CallMs);
            if (caps == null || (caps[0] & 1) == 0) return;
            for (int h = 0; h < m.Hosts.Count; h++)
            {
                byte[] r = s.Call(index, 1, CallMs, (byte)h);
                if (r == null || r[0] != h) continue;
                m.Hosts[h].Paired = r[1] != 0;
                m.Hosts[h].Name = ReadText(s, index, 3, r[4], 2, (byte)h);
            }
            // The channel we are talking on is paired, whatever the table says.
            if (m.CurrentHost < m.Hosts.Count) m.Hosts[m.CurrentHost].Paired = true;
        }

        // Text comes in pieces; each reply has `skip` bytes before the text.
        static string ReadText(HidppSession s, byte index, int function, int length, int skip, byte? host)
        {
            List<byte> text = new List<byte>();
            while (text.Count < length)
            {
                byte offset = (byte)text.Count;
                byte[] r = host.HasValue
                    ? s.Call(index, function, CallMs, host.Value, offset)
                    : s.Call(index, function, CallMs, offset);
                if (r == null || r.Length <= skip) break;
                for (int i = skip; i < r.Length && text.Count < length; i++) text.Add(r[i]);
            }
            string t = Encoding.UTF8.GetString(text.ToArray());
            int end = t.IndexOf('\0');
            return (end >= 0 ? t.Substring(0, end) : t).Trim();
        }
    }
}
