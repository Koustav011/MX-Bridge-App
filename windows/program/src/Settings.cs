// The settings file and "Start with Windows".

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MouseSwitcher
{
    // Kept beside the program, one file per PC, so a synced folder is safe too.
    public class Settings
    {
        readonly Dictionary<string, string> values = new Dictionary<string, string>();
        readonly string file;

        public Settings(string file)
        {
            this.file = file;
            try
            {
                foreach (string line in File.ReadAllLines(file))
                {
                    int eq = line.IndexOf('=');
                    if (eq > 0) values[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        // A copy that lives in memory only: what you try out before you apply it.
        Settings(Settings from)
        {
            foreach (KeyValuePair<string, string> p in from.values) values[p.Key] = p.Value;
        }

        public Settings Trial() { return new Settings(this); }

        public string Get(string key) { string v; return values.TryGetValue(key, out v) ? v : ""; }

        public int GetInt(string key, int otherwise)
        {
            int v;
            return int.TryParse(Get(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : otherwise;
        }

        public void Set(string key, string value)
        {
            if (Get(key) == value) return;
            values[key] = Clean(value);
            string ignored;
            Save(out ignored);                          // settings are a comfort, not a need
        }

        static string Clean(string value) { return value.Replace("\r", " ").Replace("\n", " "); }

        // Several at once: all of them are saved, or none is changed.
        public bool SetAll(Dictionary<string, string> changes, out string problem)
        {
            Dictionary<string, string> before = new Dictionary<string, string>(values);
            foreach (KeyValuePair<string, string> p in changes) values[p.Key] = Clean(p.Value);
            if (Save(out problem)) return true;
            values.Clear();
            foreach (KeyValuePair<string, string> p in before) values[p.Key] = p.Value;
            return false;
        }

        // Written beside the old file first and swapped in when it is complete, so a power cut can't leave half a file.
        bool Save(out string problem)
        {
            problem = "";
            if (file == null) return true;
            StringBuilder text = new StringBuilder();
            foreach (KeyValuePair<string, string> p in values) text.AppendLine(p.Key + "=" + p.Value);
            string fresh = file + ".new";
            try
            {
                File.WriteAllText(fresh, text.ToString());
                if (File.Exists(file)) File.Replace(fresh, file, null); else File.Move(fresh, file);
                return true;
            }
            catch (IOException x) { problem = x.Message; }
            catch (UnauthorizedAccessException x) { problem = x.Message; }
            try { File.Delete(fresh); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return false;
        }

        // ---- copies to go back to ----

        string Beside(string what) { return Path.Combine(Path.GetDirectoryName(file), Path.GetFileNameWithoutExtension(file) + "." + what + ".txt"); }

        // Once, before this version changes anything: the file as version 2.1 left it.
        public void KeepOldVersion()
        {
            if (file == null || Get("app").Length > 0) return;
            try { if (values.Count > 0 && File.Exists(file) && !File.Exists(Beside("before-mx-bridge"))) File.Copy(file, Beside("before-mx-bridge")); }
            catch (IOException) { return; }
            catch (UnauthorizedAccessException) { return; }
            Set("app", "2.2");
        }

        public bool KeepBeforeImport()
        {
            if (file == null) return true;
            try { if (File.Exists(file)) File.Copy(file, Beside("before-import"), true); return true; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        // What was kept before the last import, or null.
        public Settings BeforeImport { get { return file != null && File.Exists(Beside("before-import")) ? new Settings(new Settings(Beside("before-import"))) : null; } }

        public void Set(string key, int value) { Set(key, value.ToString(CultureInfo.InvariantCulture)); }

        public string Name(int host) { return Get("name" + (host + 1).ToString(CultureInfo.InvariantCulture)); }
        public void SetName(int host, string name) { Set("name" + (host + 1).ToString(CultureInfo.InvariantCulture), name.Trim()); }

        public void Remember(Status s)
        {
            Set("this", s.ThisHost);
            Set("sent", s.Place == Place.Sent ? s.SentTo : -1);
            Set("last", s.LastHost);
            Set("lastat", s.LastAt == DateTime.MinValue ? "" : s.LastAt.ToString("o", CultureInfo.InvariantCulture));
            Set("hosts", s.Hosts.Count);
            for (int i = 0; i < s.Hosts.Count; i++)
            {
                string n = (i + 1).ToString(CultureInfo.InvariantCulture);
                Set("paired" + n, s.Hosts[i].Paired == null ? "" : s.Hosts[i].Paired.Value ? "1" : "0");
                Set("stored" + n, s.Hosts[i].Name);
            }
        }

        public Status Recall()
        {
            Status s = new Status();
            int count = Math.Min(GetInt("hosts", 0), 8);
            for (int i = 0; i < count; i++)
            {
                string n = (i + 1).ToString(CultureInfo.InvariantCulture);
                HostSlot h = new HostSlot();
                string paired = Get("paired" + n);
                if (paired.Length > 0) h.Paired = paired == "1";
                h.Name = Get("stored" + n);
                s.Hosts.Add(h);
            }
            if (count == 0) return s;
            s.ThisHost = GetInt("this", -1);
            s.Place = Place.Silent;
            int sent = GetInt("sent", -1);
            if (sent >= 0 && sent < count) s.SentAway(sent);
            s.SentAt = DateTime.MinValue;
            s.LastHost = Math.Min(GetInt("last", -1), count - 1);
            DateTime at;
            if (DateTime.TryParse(Get("lastat"), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out at)) s.LastAt = at.ToUniversalTime();
            return s;
        }
    }

    // Light, dark, as Windows, or the colours the theme was drawn in.
    // Version 2.1 reads the first three from the same setting and takes anything else for System.
    public enum ThemeChoice { System, Light, Dark, Original }
    public enum Motion { System, On, Off }

    // What you can choose, with what it is when you haven't.
    public class Prefs
    {
        static readonly string[] Keys = { "skin", "theme", "size", "opacity", "showbattery", "showmouse", "compact", "collapse", "ontop", "tray",
            "motion", "refresh", "alertlow", "alertcritical", "alertfull" };
        static readonly string[] Channels = { "name1", "name2", "name3", "icon1", "icon2", "icon3", "key1", "key2", "key3" };

        readonly Settings s;
        public event Action Changed;

        public Prefs(Settings s) { this.s = s; }

        public ThemeChoice Theme { get { return (ThemeChoice)Pick("theme", 0, 0, 3); } set { Put("theme", (int)value); } }
        public Skin Skin { get { return Skin.Find(s.Get("skin")); } set { s.Set("skin", value.Id); Tell(); } }
        public int Size { get { return Pick("size", 100, 85, 125); } set { Put("size", value); } }                  // percent
        public int Opacity { get { return Pick("opacity", 100, 40, 100); } set { Put("opacity", value); } }         // percent
        public bool ShowBattery { get { return Yes("showbattery", true); } set { Put("showbattery", value); } }
        public bool ShowMouse { get { return Yes("showmouse", true); } set { Put("showmouse", value); } }
        public bool Compact { get { return Yes("compact", false); } set { Put("compact", value); } }
        public int CollapseMs { get { return Pick("collapse", 1500, 500, 10000); } set { Put("collapse", value); } }
        public bool OnTop { get { return Yes("ontop", true); } set { Put("ontop", value); } }
        public bool Tray { get { return Yes("tray", false); } set { Put("tray", value); } }
        public Motion Motion { get { return (Motion)Pick("motion", 0, 0, 2); } set { Put("motion", (int)value); } }
        public int RefreshMinutes { get { return Pick("refresh", 30, 0, 60); } set { Put("refresh", value); } }     // 0: only when the mouse arrives
        public bool AlertLow { get { return Yes("alertlow", true); } set { Put("alertlow", value); } }
        public bool AlertCritical { get { return Yes("alertcritical", true); } set { Put("alertcritical", value); } }
        public bool AlertFull { get { return Yes("alertfull", false); } set { Put("alertfull", value); } }

        public string Shortcut(int host) { return s.Get("key" + (host + 1).ToString(CultureInfo.InvariantCulture)); }
        public void SetShortcut(int host, string keys) { s.Set("key" + (host + 1).ToString(CultureInfo.InvariantCulture), keys); Tell(); }
        public void SetName(int host, string name) { s.SetName(host, name); Tell(); }

        public string Name(int host) { return s.Name(host); }

        // Your own choice of picture, or "" to go by the name.
        public string OwnIcon(int host) { string i = s.Get("icon" + (host + 1).ToString(CultureInfo.InvariantCulture)); return Array.IndexOf(Icons.Kinds, i) < 0 ? "" : i; }
        public void SetIcon(int host, string kind) { s.Set("icon" + (host + 1).ToString(CultureInfo.InvariantCulture), kind); Tell(); }

        public string Icon(int host, string label, bool thisPc)
        {
            string own = OwnIcon(host), n = label.ToLowerInvariant();
            if (own.Length > 0) return own;
            if (n.Contains("bolt") || n.Contains("receiver") || n.Contains("dongle") || n.Contains("usb")) return "usb";
            if (thisPc) return "pc";
            if (n.Contains("phone") || n.Contains("pixel")) return "phone";
            if (n.Contains("tab") || n.Contains("pad")) return "tab";
            return n.Contains("mac") || n.Contains("laptop") ? "mac" : "pc";
        }

        // Device names, their pictures and shortcuts, and the place on the screen stay.
        public void Reset() { foreach (string k in Keys) s.Set(k, ""); Tell(); }

        // ---- trying things out ----

        public Prefs Trial() { return new Prefs(s.Trial()); }

        static IEnumerable<string> Every()
        {
            foreach (string k in Keys) yield return k;
            foreach (string k in Channels) yield return k;
        }

        public bool SameAs(Prefs other)
        {
            foreach (string k in Every()) if (s.Get(k) != other.s.Get(k)) return false;
            return true;
        }

        // Takes over what the trial says, all at once. False: nothing has changed, and `problem` says why.
        public bool Take(Prefs trial, out string problem)
        {
            Dictionary<string, string> changes = new Dictionary<string, string>();
            foreach (string k in Every()) if (s.Get(k) != trial.s.Get(k)) changes[k] = trial.s.Get(k);
            problem = "";
            if (changes.Count == 0) return true;
            if (!s.SetAll(changes, out problem)) return false;
            Tell();
            return true;
        }

        // Something was changed elsewhere, for example in the bar's own menu. A trial follows where it hadn't chosen differently.
        public void Follow(Prefs real, Prefs realBefore)
        {
            foreach (string k in Every()) if (s.Get(k) == realBefore.s.Get(k)) s.Set(k, real.s.Get(k));
        }

        public bool KeepBeforeImport() { return s.KeepBeforeImport(); }
        public Prefs BeforeImport { get { Settings b = s.BeforeImport; return b == null ? null : new Prefs(b); } }

        int Pick(string key, int otherwise, int low, int high)
        {
            int v = s.GetInt(key, otherwise);
            return v < low || v > high ? otherwise : v;
        }
        bool Yes(string key, bool otherwise) { return Pick(key, otherwise ? 1 : 0, 0, 1) == 1; }
        void Put(string key, int v) { s.Set(key, v); Tell(); }
        void Put(string key, bool v) { Put(key, v ? 1 : 0); }
        void Tell() { if (Changed != null) Changed(); }
    }

    // The first start in a new folder takes over the settings of the copy used until now.
    // It only copies; the older folder is left as it is.
    public static class FirstStart
    {
        public static void TakeOver(string file, params string[] oldPrograms)
        {
            if (File.Exists(file)) return;
            string here = Path.GetDirectoryName(file), name = Path.GetFileName(file);
            List<string> places = new List<string>();
            try
            {
                foreach (string o in oldPrograms)
                    if (!string.IsNullOrEmpty(o)) places.Add(Path.GetDirectoryName(o.Trim('"')));
                // Beside this folder, and one step further out: "Extract All" may put each version in a folder of its own.
                string up = Path.GetDirectoryName(here);
                for (int step = 0; step < 2 && !string.IsNullOrEmpty(up); step++, up = Path.GetDirectoryName(up))
                {
                    places.Add(Path.Combine(up, "MouseSwitcher2"));
                    foreach (string d in Newest(up, "MouseSwitcher*2*", name)) places.Add(d);
                    foreach (string d in Newest(up, "MX-Bridge*", name)) places.Add(d);
                    foreach (string d in Newest(up, "MouseSwitcher*", name)) places.Add(d);
                }
                foreach (string p in places)
                {
                    string old = Path.Combine(p, name);
                    if (string.Equals(old, file, StringComparison.OrdinalIgnoreCase) || !File.Exists(old)) continue;
                    File.Copy(old, file, false);
                    return;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (ArgumentException) { }
        }

        // Folders of that kind that hold this PC's settings, themselves or one level down. The one used last comes first.
        static List<string> Newest(string inside, string kind, string name)
        {
            List<string> found = new List<string>();
            try
            {
                foreach (string d in Directory.GetDirectories(inside, kind))
                {
                    if (File.Exists(Path.Combine(d, name))) found.Add(d);
                    foreach (string e in Directory.GetDirectories(d, "M*")) if (File.Exists(Path.Combine(e, name))) found.Add(e);
                }
                found.Sort(delegate(string a, string b) { return File.GetLastWriteTimeUtc(Path.Combine(b, name)).CompareTo(File.GetLastWriteTimeUtc(Path.Combine(a, name))); });
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }                 // a folder that isn't ours to read
            return found;
        }
    }

    // "Start with Windows" is one entry for this user only. Unticking removes it.
    public static class Startup
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Entry = "MouseSwitcher";

        public static bool IsOn
        {
            get
            {
                try
                {
                    using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey))
                        return k != null && string.Equals(k.GetValue(Entry) as string, Command, StringComparison.OrdinalIgnoreCase);
                }
                catch (System.Security.SecurityException) { return false; }
            }
        }

        // Null: done. Otherwise why Windows didn't allow it; company PCs can block this.
        public static string Set(bool on)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (k == null) return "Windows didn't open its list of start-up programs.";
                    if (on) k.SetValue(Entry, Command);
                    else k.DeleteValue(Entry, false);
                }
                return null;
            }
            catch (UnauthorizedAccessException x) { return x.Message; }
            catch (System.Security.SecurityException x) { return x.Message; }
            catch (IOException x) { return x.Message; }
        }

        // The program the entry starts now, which can still be version 1. Null: none.
        public static string Program
        {
            get { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey)) return k == null ? null : k.GetValue(Entry) as string; }
        }

        // An update in another folder: the entry follows, if it started the copy that was just replaced.
        public static bool Follows(string entry, string replaced)
        {
            return !string.IsNullOrEmpty(entry) && !string.IsNullOrEmpty(replaced) && string.Equals(entry.Trim('"'), replaced, StringComparison.OrdinalIgnoreCase);
        }

        static string Command { get { return "\"" + Application.ExecutablePath + "\""; } }
    }
}
