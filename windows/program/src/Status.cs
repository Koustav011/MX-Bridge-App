// Where the mouse is, as far as this PC can know. No window, no hardware; covered by the tests.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace MouseSwitcher
{
    public enum Place
    {
        Unknown,        // never seen on this PC
        Here,           // it answered, or it moved
        Sent,           // this PC sent it away
        Silent          // it stopped answering: asleep, off, or moved with its own button
    }

    // What a device's button shows.
    public enum Link { None, Connected, Switching, Sent, Failed }

    public class Status
    {
        public Place Place = Place.Unknown;
        public int ThisHost = -1;
        public int SentTo = -1;
        public DateTime SentAt = DateTime.MinValue;
        public int LastHost = -1;                   // the last channel that was confirmed, and when
        public DateTime LastAt = DateTime.MinValue;
        public List<HostSlot> Hosts = new List<HostSlot>();

        // The channel to highlight, or -1 when we cannot be sure.
        public int ActiveHost
        {
            get
            {
                if (Place == Place.Here) return ThisHost;
                return Place == Place.Sent ? SentTo : -1;
            }
        }

        public void Seen(int host)
        {
            Place = Place.Here;
            if (host >= 0) ThisHost = host;
            SentTo = -1;
            if (ThisHost >= 0) { LastHost = ThisHost; LastAt = Clock.Now; }
        }

        public void SentAway(int host) { Place = Place.Sent; SentTo = host; SentAt = Clock.Now; }

        // A mouse that finds nobody on the other channel comes back by itself after
        // about 5 seconds. That is a switch that failed, as far as this PC can tell.
        public bool CameBackEarly(DateTime now)
        {
            return Place == Place.Sent && (now - SentAt).TotalSeconds < 9;
        }

        // Only the mouse being here is confirmed. "Sent" is what this PC asked for.
        public Link LinkOf(int host, int switchingTo, int failed)
        {
            if (host == switchingTo) return Link.Switching;
            if (host == failed) return Link.Failed;
            if (Place == Place.Here && host == ThisHost) return Link.Connected;
            return Place == Place.Sent && host == SentTo ? Link.Sent : Link.None;
        }

        // Silence after we sent it away is expected and changes nothing.
        public void NoAnswer() { if (Place == Place.Here) Place = Place.Silent; }

        public List<int> Shown()
        {
            List<int> shown = new List<int>();
            for (int i = 0; i < Hosts.Count; i++)
                if (Hosts[i].Paired != false) shown.Add(i);
            return shown;
        }

        public string Label(int host, Settings settings, string machine)
        {
            string own = settings.Name(host);
            return own.Length > 0 ? own : StoredLabel(host, machine);
        }

        // Without a name of your own: this PC's name, or what the mouse has stored.
        public string StoredLabel(int host, string machine)
        {
            if (host == ThisHost) return machine;
            string stored = host < Hosts.Count ? Hosts[host].Name : "";
            return stored.Length > 0 ? stored : "Device " + (host + 1).ToString(CultureInfo.InvariantCulture);
        }
    }

    // Asks the mouse if it is still here after it has been still for a while,
    // then stops asking so that it can sleep and save its battery.
    public class StillHereCheck
    {
        static readonly int[] AfterSeconds = { 20, 60, 180 };
        int asked;

        public void Moved() { asked = 0; }

        public bool Due(double stillSeconds)
        {
            if (asked >= AfterSeconds.Length || stillSeconds < AfterSeconds[asked]) return false;
            while (asked < AfterSeconds.Length && stillSeconds >= AfterSeconds[asked]) asked++;
            return true;
        }
    }
}
