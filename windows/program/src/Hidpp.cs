// HID++ messages. No hardware needed; covered by the tests.

using System;

namespace MouseSwitcher
{
    public enum Verdict { Ignore, Match, Error }

    public static class Hidpp
    {
        public const byte ShortReport = 0x10;   // 7 bytes
        public const byte LongReport = 0x11;    // 20 bytes
        public const byte DirectDevice = 0xFF;  // Bluetooth; receivers use 1 to 6

        public const int FeatureName = 0x0005;
        public const int FeatureChangeHost = 0x1814;
        public const int FeatureHostsInfo = 0x1815;
        public const int FeatureUnifiedBattery = 0x1004;   // MX Master 3S and other newer mice
        public const int FeatureBatteryStatus = 0x1000;    // older mice

        public const byte ErrorBusy = 0x08;

        public static int Length(byte report) { return report == ShortReport ? 7 : 20; }

        public static byte[] Build(byte report, byte device, byte feature, int function, int softwareId, byte[] args)
        {
            byte[] f = new byte[Length(report)];
            if (args.Length > f.Length - 4) throw new ArgumentException("too many parameters");
            f[0] = report;
            f[1] = device;
            f[2] = feature;
            f[3] = (byte)((function << 4) | (softwareId & 0x0F));
            Array.Copy(args, 0, f, 4, args.Length);
            return f;
        }

        // Every program that has the mouse open sees every reply, so a reply
        // only counts when device, feature, function and our id all match.
        public static Verdict Classify(byte[] reply, byte[] request)
        {
            if (reply == null || reply.Length < 7) return Verdict.Ignore;
            if (reply[0] != ShortReport && reply[0] != LongReport) return Verdict.Ignore;
            bool sameDevice = reply[1] == request[1] || (request[1] == DirectDevice && reply[1] == 0);
            if (!sameDevice) return Verdict.Ignore;
            if (reply[2] == 0xFF || reply[2] == 0x8F)
                return reply[3] == request[2] && reply[4] == request[3] ? Verdict.Error : Verdict.Ignore;
            return reply[2] == request[2] && reply[3] == request[3] ? Verdict.Match : Verdict.Ignore;
        }
    }
}
