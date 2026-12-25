// The time, and waiting for it. The tests put their own clock here, so that nine seconds or fourteen days take no time.

using System;
using System.Threading;

namespace MouseSwitcher
{
    public static class Clock
    {
        public static Func<DateTime> Source = delegate { return DateTime.UtcNow; };
        public static Action<int> Waiting = delegate(int ms) { Thread.Sleep(ms); };

        public static DateTime Now { get { return Source(); } }
        public static void Wait(int ms) { Waiting(ms); }
    }
}
