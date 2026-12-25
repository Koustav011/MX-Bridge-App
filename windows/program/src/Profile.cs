// Settings that can travel in a file: "mx-bridge.profiles", version 1, the same file the offline editor writes.
// A file is only ever read as data. It is checked in full before anything is used, and one mistake refuses all of it.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MouseSwitcher
{
    public class ProfileError : Exception { public ProfileError(string why) : base(why) { } }

    // Reads plain JSON: objects, lists, text, numbers, true, false, null. Strict, small and bounded.
    public class Json
    {
        const int Deepest = 8;
        readonly string s;
        int i;

        Json(string text) { s = text; }

        public static object Read(string text)
        {
            Json j = new Json(text);
            object v = j.Value(0);
            j.Space();
            if (j.i < j.s.Length) throw Bad();
            return v;
        }

        static ProfileError Bad() { return new ProfileError("Choose a valid JSON file."); }

        void Space() { while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n')) i++; }

        object Value(int deep)
        {
            if (deep > Deepest) throw Bad();
            Space();
            if (i >= s.Length) throw Bad();
            char c = s[i];
            if (c == '"') return Words();
            if (c == '{')
            {
                Dictionary<string, object> o = new Dictionary<string, object>();
                i++;
                if (Next('}')) return o;
                while (true)
                {
                    Space();
                    if (i >= s.Length || s[i] != '"') throw Bad();
                    string key = Words();
                    if (!Next(':') || o.ContainsKey(key)) throw Bad();
                    o[key] = Value(deep + 1);
                    if (Next('}')) return o;
                    if (!Next(',')) throw Bad();
                }
            }
            if (c == '[')
            {
                List<object> l = new List<object>();
                i++;
                if (Next(']')) return l;
                while (true)
                {
                    l.Add(Value(deep + 1));
                    if (Next(']')) return l;
                    if (!Next(',')) throw Bad();
                }
            }
            if (Word("true")) return true;
            if (Word("false")) return false;
            if (Word("null")) return null;
            Match m = Number.Match(s, i);
            if (!m.Success) throw Bad();
            i += m.Length;
            double d;
            if (!double.TryParse(m.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out d) || double.IsInfinity(d)) throw Bad();
            return d;
        }
        static readonly Regex Number = new Regex(@"\G-?(0|[1-9][0-9]*)(\.[0-9]+)?([eE][+-]?[0-9]+)?");

        bool Next(char c) { Space(); if (i >= s.Length || s[i] != c) return false; i++; return true; }
        bool Word(string w) { if (string.CompareOrdinal(s, i, w, 0, w.Length) != 0) return false; i += w.Length; return true; }

        string Words()
        {
            StringBuilder t = new StringBuilder();
            i++;
            while (true)
            {
                if (i >= s.Length || s[i] < ' ') throw Bad();
                char c = s[i++];
                if (c == '"') return t.ToString();
                if (c != '\\') { t.Append(c); continue; }
                if (i >= s.Length) throw Bad();
                c = s[i++];
                int at = "\"\\/bfnrt".IndexOf(c);
                if (at >= 0) { t.Append("\"\\/\b\f\n\r\t"[at]); continue; }
                int code;
                if (c != 'u' || i + 4 > s.Length || !int.TryParse(s.Substring(i, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out code)) throw Bad();
                t.Append((char)code);
                i += 4;
            }
        }

        public static string Quote(string text)
        {
            StringBuilder t = new StringBuilder("\"");
            foreach (char c in text)
            {
                if (c == '"' || c == '\\') t.Append('\\').Append(c);
                else if (c < ' ' || c > '~') t.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                else t.Append(c);
            }
            return t.Append('"').ToString();
        }
    }

    public class ChannelProfile { public string Label = "", Icon = "pc", Shortcut = ""; }

    // What one kind of device can carry in the file.
    public class Profile
    {
        public string Theme = "studio", Mode = "system", Size = "medium", TabletGap = "normal", Motion = "system", PhoneLayout = "compact", Refresh = "30";
        public int Opacity = 100;
        public double Delay = 1.5;
        public bool ShowMouse = true, ShowBattery = true, Compact, AlwaysOnTop = true, StartAtLogin, Tray, Listen = true, Low = true, Critical = true, Full;
        public readonly ChannelProfile[] Channels = { new ChannelProfile(), new ChannelProfile(), new ChannelProfile() };
    }

    public static class ProfileFile
    {
        public const int Largest = 100000;
        public static readonly string[] Devices = { "windows", "androidTablet", "androidPhone", "macOS", "iPhone", "iPad" };
        static readonly string[] DeviceNames = { "Windows PC", "Android tablet", "Android phone", "Mac", "iPhone", "iPad" };
        static readonly string[] Themes = { "graphite", "iris", "porcelain", "glacier", "studio", "signal" }, Modes = { "signature", "system", "light", "dark" }, Sizes = { "small", "medium", "large" },
            Gaps = { "none", "small", "normal", "large" }, Motions = { "system", "on", "off" }, Layouts = { "mini", "compact", "expanded" }, Refreshes = { "off", "arrival", "15", "30", "60" };
        static readonly Regex Shortcut = new Regex(@"\A(Ctrl\+|Ctrl\+Alt\+|Alt\+)(Shift\+)?[A-Z0-9]\z");
        const int Fields = 20;

        public static Dictionary<string, Profile> Read(string text)
        {
            if (text.Length > Largest) throw new ProfileError("This file is too large for a profile export.");
            Dictionary<string, object> top = Json.Read(text.TrimStart('\uFEFF')) as Dictionary<string, object>;
            object format, version, all, last;
            if (top == null || !top.TryGetValue("format", out format) || !"mx-bridge.profiles".Equals(format) || !top.TryGetValue("version", out version) || !1.0.Equals(version)
                || !top.TryGetValue("profiles", out all) || !(all is Dictionary<string, object>)) throw new ProfileError("Choose an MX Bridge version 1 profile export.");
            Dictionary<string, object> profiles = (Dictionary<string, object>)all;
            foreach (string k in top.Keys) if (k != "format" && k != "version" && k != "profiles" && k != "last") throw new ProfileError("The file has a part this version doesn't know: " + Short(k) + ".");
            foreach (string k in profiles.Keys) if (Array.IndexOf(Devices, k) < 0) throw new ProfileError("The file has a device this version doesn't know: " + Short(k) + ".");
            if (top.TryGetValue("last", out last) && (!(last is string) || Array.IndexOf(Devices, (string)last) < 0)) throw new ProfileError("The file names a device this version doesn't know.");
            Dictionary<string, Profile> clean = new Dictionary<string, Profile>();
            for (int i = 0; i < Devices.Length; i++)
            {
                object p;
                if (!profiles.TryGetValue(Devices[i], out p) || !(p is Dictionary<string, object>)) throw new ProfileError("Missing " + DeviceNames[i] + " profile.");
                clean[Devices[i]] = One(Devices[i], (Dictionary<string, object>)p);
            }
            return clean;
        }

        static string Short(string s) { return s.Length > 30 ? s.Substring(0, 30) + "\u2026" : s; }

        static Profile One(string device, Dictionary<string, object> o)
        {
            Profile p = new Profile();
            p.Theme = Pick(o, "theme", Themes);
            p.Mode = Pick(o, "mode", Modes);
            p.Size = Pick(o, "size", Sizes);
            p.Opacity = (int)Between(o, "opacity", 40, 100, 1);
            if ((device == "androidTablet" || device == "iPad") && p.Opacity != 70 && p.Opacity != 85 && p.Opacity != 100) throw Wrong("opacity");
            p.TabletGap = Pick(o, "tabletGap", Gaps);
            p.ShowMouse = Yes(o, "showMouse");
            p.ShowBattery = Yes(o, "showBattery");
            p.Motion = Pick(o, "motion", Motions);
            p.Compact = Yes(o, "compact");
            p.Delay = Between(o, "delay", 0.5, 10, 2);
            p.AlwaysOnTop = Yes(o, "alwaysOnTop");
            p.StartAtLogin = Yes(o, "startAtLogin");
            p.Tray = Yes(o, "tray");
            p.Listen = Yes(o, "listen");
            p.PhoneLayout = Pick(o, "phoneLayout", Layouts);
            p.Refresh = Pick(o, "refresh", Refreshes);
            if (device == "windows" && p.Refresh == "off") throw Wrong("refresh");
            p.Low = Yes(o, "low");
            p.Critical = Yes(o, "critical");
            p.Full = Yes(o, "full");

            object v;
            List<object> l = o.TryGetValue("channels", out v) ? v as List<object> : null;
            if (l == null || l.Count != 3) throw new ProfileError("Each profile needs three channel settings.");
            if (o.Count != Fields) throw new ProfileError("A profile has a setting this version doesn't know.");
            List<string> used = new List<string>();
            for (int i = 0; i < 3; i++)
            {
                Dictionary<string, object> c = l[i] as Dictionary<string, object>;
                ChannelProfile to = p.Channels[i];
                if (c == null || c.Count != 3 || !Text(c, "label", 40, out to.Label) || !Text(c, "icon", 10, out to.Icon) || !Text(c, "shortcut", 32, out to.Shortcut)
                    || Array.IndexOf(Icons.Kinds, to.Icon) < 0 || to.Shortcut.Length > 0 && !Shortcut.IsMatch(to.Shortcut)) throw new ProfileError("Invalid channel settings.");
                if (to.Shortcut.Length > 0 && used.Contains(to.Shortcut)) throw new ProfileError("Each shortcut must be unique.");
                used.Add(to.Shortcut);
            }
            return p;
        }

        static ProfileError Wrong(string field) { return new ProfileError("Invalid value for " + field + "."); }

        static bool Text(Dictionary<string, object> o, string key, int longest, out string text)
        {
            object v;
            text = o.TryGetValue(key, out v) ? v as string : null;
            if (text == null || text.Length > longest) return false;
            foreach (char c in text) if (c < ' ') return false;
            return true;
        }

        static string Pick(Dictionary<string, object> o, string key, string[] allowed)
        {
            object v;
            string s = o.TryGetValue(key, out v) ? v as string : null;
            if (s == null || Array.IndexOf(allowed, s) < 0) throw Wrong(key);
            return s;
        }

        static bool Yes(Dictionary<string, object> o, string key)
        {
            object v;
            if (!o.TryGetValue(key, out v) || !(v is bool)) throw Wrong(key);
            return (bool)v;
        }

        static double Between(Dictionary<string, object> o, string key, double low, double high, int perUnit)
        {
            object v;
            if (!o.TryGetValue(key, out v) || !(v is double)) throw Wrong(key);
            double d = (double)v;
            if (d < low || d > high || d * perUnit != Math.Floor(d * perUnit)) throw Wrong(key);
            return d;
        }

        public static string Write(Dictionary<string, Profile> profiles, string last)
        {
            StringBuilder t = new StringBuilder("{\r\n  \"format\": \"mx-bridge.profiles\",\r\n  \"version\": 1,\r\n  \"profiles\": {");
            for (int i = 0; i < Devices.Length; i++)
            {
                Profile p = profiles[Devices[i]];
                t.Append(i > 0 ? "," : "").Append("\r\n    \"").Append(Devices[i]).Append("\": {");
                Put(t, "theme", Json.Quote(p.Theme)); Put(t, "mode", Json.Quote(p.Mode)); Put(t, "size", Json.Quote(p.Size)); Put(t, "opacity", p.Opacity.ToString(CultureInfo.InvariantCulture));
                Put(t, "tabletGap", Json.Quote(p.TabletGap)); Put(t, "showMouse", Yes(p.ShowMouse)); Put(t, "showBattery", Yes(p.ShowBattery)); Put(t, "motion", Json.Quote(p.Motion)); Put(t, "compact", Yes(p.Compact));
                Put(t, "delay", p.Delay.ToString(CultureInfo.InvariantCulture)); Put(t, "alwaysOnTop", Yes(p.AlwaysOnTop)); Put(t, "startAtLogin", Yes(p.StartAtLogin)); Put(t, "tray", Yes(p.Tray)); Put(t, "listen", Yes(p.Listen));
                Put(t, "phoneLayout", Json.Quote(p.PhoneLayout)); Put(t, "refresh", Json.Quote(p.Refresh)); Put(t, "low", Yes(p.Low)); Put(t, "critical", Yes(p.Critical)); Put(t, "full", Yes(p.Full));
                t.Append("\r\n      \"channels\": [");
                for (int c = 0; c < 3; c++)
                    t.Append(c > 0 ? ", " : "").Append("{ \"label\": ").Append(Json.Quote(p.Channels[c].Label)).Append(", \"icon\": ").Append(Json.Quote(p.Channels[c].Icon)).Append(", \"shortcut\": ").Append(Json.Quote(p.Channels[c].Shortcut)).Append(" }");
                t.Append("]\r\n    }");
            }
            return t.Append("\r\n  },\r\n  \"last\": \"").Append(last).Append("\"\r\n}\r\n").ToString();
        }

        static void Put(StringBuilder t, string key, string value) { t.Append("\r\n      \"").Append(key).Append("\": ").Append(value).Append(","); }
        static string Yes(bool b) { return b ? "true" : "false"; }

        // ---- between a file and this PC's own settings ----

        static readonly int[] SizePercent = { 85, 100, 125 };

        public static string ModeOf(ThemeChoice t) { return t == ThemeChoice.Light ? "light" : t == ThemeChoice.Dark ? "dark" : t == ThemeChoice.Original ? "signature" : "system"; }

        public static Profile FromPrefs(Prefs s, bool startup, Converter<int, string> icon)
        {
            Profile p = new Profile();
            p.Theme = s.Skin.Id;
            p.Mode = ModeOf(s.Theme);
            p.Size = Sizes[Math.Max(0, s.Size <= 90 ? 0 : s.Size < 112 ? 1 : 2)];
            p.Opacity = s.Opacity;
            p.ShowMouse = s.ShowMouse; p.ShowBattery = s.ShowBattery;
            p.Motion = Motions[(int)s.Motion];
            p.Compact = s.Compact;
            p.Delay = Math.Round(s.CollapseMs / 500.0) / 2;
            p.AlwaysOnTop = s.OnTop; p.StartAtLogin = startup; p.Tray = s.Tray;
            p.Refresh = s.RefreshMinutes == 0 ? "arrival" : s.RefreshMinutes <= 15 ? "15" : s.RefreshMinutes <= 30 ? "30" : "60";
            p.Low = s.AlertLow; p.Critical = s.AlertCritical; p.Full = s.AlertFull;
            for (int i = 0; i < 3; i++)
            {
                string name = s.Name(i), key = s.Shortcut(i);
                p.Channels[i].Label = name.Length > 40 ? name.Substring(0, 40) : name;
                p.Channels[i].Icon = icon(i);
                p.Channels[i].Shortcut = Shortcut.IsMatch(key) ? key : "";      // the file only knows letters and digits
            }
            return p;
        }

        // The whole file for this PC. The other devices get the theme and otherwise the usual settings, with no names.
        public static string Export(Prefs s, bool startup, Converter<int, string> icon)
        {
            Dictionary<string, Profile> all = new Dictionary<string, Profile>();
            foreach (string d in Devices) { Profile p = new Profile(); p.Theme = s.Skin.Id; p.Mode = ModeOf(s.Theme); all[d] = p; }
            all["windows"] = FromPrefs(s, startup, icon);
            return Write(all, "windows");
        }

        // Only the look: the theme and its colours.
        public static void TakeTheme(Profile p, Prefs s)
        {
            s.Skin = Skin.Find(p.Theme);
            s.Theme = p.Mode == "light" ? ThemeChoice.Light : p.Mode == "dark" ? ThemeChoice.Dark : p.Mode == "signature" ? ThemeChoice.Original : ThemeChoice.System;
        }

        // Everything this PC has a setting for. Shortcuts reach into every program, so they need their own yes.
        public static void TakeAll(Profile p, Prefs s, bool shortcuts, Converter<int, string> shown)
        {
            TakeTheme(p, s);
            s.Size = SizePercent[Array.IndexOf(Sizes, p.Size)];
            s.Opacity = p.Opacity;
            s.ShowMouse = p.ShowMouse; s.ShowBattery = p.ShowBattery;
            s.Motion = (Motion)Array.IndexOf(Motions, p.Motion);
            s.Compact = p.Compact;
            s.CollapseMs = (int)(p.Delay * 1000);
            s.OnTop = p.AlwaysOnTop; s.Tray = p.Tray;
            s.RefreshMinutes = p.Refresh == "arrival" ? 0 : int.Parse(p.Refresh, CultureInfo.InvariantCulture);
            s.AlertLow = p.Low; s.AlertCritical = p.Critical; s.AlertFull = p.Full;
            for (int i = 0; i < 3; i++)
            {
                bool same = s.OwnIcon(i).Length == 0 && shown(i) == p.Channels[i].Icon;     // the picture it already gets by itself
                s.SetName(i, p.Channels[i].Label);
                if (!same) s.SetIcon(i, p.Channels[i].Icon);
                if (shortcuts) s.SetShortcut(i, p.Channels[i].Shortcut);
            }
        }

        // In words, what would be different. For the summary before anything is taken over.
        public static List<string> Differences(Prefs a, Prefs b)
        {
            List<string> d = new List<string>();
            Differ(d, "Theme", a.Skin.Name, b.Skin.Name);
            Differ(d, "Colours", Words(a.Theme), Words(b.Theme));
            Differ(d, "Size", a.Size + "%", b.Size + "%");
            Differ(d, "Opacity", a.Opacity + "%", b.Opacity + "%");
            Differ(d, "Mouse picture", OnOff(a.ShowMouse), OnOff(b.ShowMouse));
            Differ(d, "Battery", OnOff(a.ShowBattery), OnOff(b.ShowBattery));
            Differ(d, "Animations", a.Motion.ToString(), b.Motion.ToString());
            Differ(d, "Compact mode", OnOff(a.Compact), OnOff(b.Compact));
            Differ(d, "Shrink after", Seconds(a.CollapseMs), Seconds(b.CollapseMs));
            Differ(d, "Always on top", OnOff(a.OnTop), OnOff(b.OnTop));
            Differ(d, "Icon beside the clock", OnOff(a.Tray), OnOff(b.Tray));
            Differ(d, "Battery refresh", Minutes(a.RefreshMinutes), Minutes(b.RefreshMinutes));
            Differ(d, "Warning at 20%", OnOff(a.AlertLow), OnOff(b.AlertLow));
            Differ(d, "Warning at 10%", OnOff(a.AlertCritical), OnOff(b.AlertCritical));
            Differ(d, "Message when full", OnOff(a.AlertFull), OnOff(b.AlertFull));
            for (int i = 0; i < 3; i++)
            {
                string n = "Channel " + (i + 1) + " ";
                Differ(d, n + "name", a.Name(i).Length > 0 ? a.Name(i) : "as in the mouse", b.Name(i).Length > 0 ? b.Name(i) : "as in the mouse");
                Differ(d, n + "picture", IconWord(a.OwnIcon(i)), IconWord(b.OwnIcon(i)));
                Differ(d, n + "shortcut", a.Shortcut(i).Length > 0 ? a.Shortcut(i) : "none", b.Shortcut(i).Length > 0 ? b.Shortcut(i) : "none");
            }
            return d;
        }

        static void Differ(List<string> d, string what, string a, string b) { if (a != b) d.Add(what + ": " + a + " \u2192 " + b); }
        static string OnOff(bool b) { return b ? "on" : "off"; }
        static string Seconds(int ms) { return (ms / 1000.0).ToString("0.0", CultureInfo.InvariantCulture) + " s"; }
        static string Minutes(int m) { return m == 0 ? "on arrival" : m + " min"; }
        public static string Words(ThemeChoice t) { return t == ThemeChoice.Original ? "theme original" : t == ThemeChoice.System ? "as Windows" : t == ThemeChoice.Dark ? "dark" : "light"; }
        public static string IconWord(string kind) { return kind == "pc" ? "desktop" : kind == "mac" ? "laptop" : kind == "phone" ? "phone" : kind == "tab" ? "tablet" : kind == "usb" ? "receiver" : "automatic"; }
    }
}
