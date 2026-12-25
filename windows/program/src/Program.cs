// MX Bridge for Windows - a small floating bar that moves a Logitech Easy-Switch
// mouse (made for the MX Master 3S) between paired devices and shows its battery.
//
// It grew out of Mouse Switcher 2.1. The program file, the lock, the settings file and the start-up
// entry keep their old names, so an update carries on where the old version stopped.
//
// No downloads, no admin rights, no internet. It is compiled on the PC by
// the C# compiler that ships with Windows, so keep to C# 5 and ASCII.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("MX Bridge")]
[assembly: AssemblyProduct("MX Bridge")]
[assembly: AssemblyVersion("2.2.1.0")]

namespace MouseSwitcher
{
    public static class Program
    {
        public const string Version = "2.2.1";
        public static readonly bool OnWindows = Environment.OSVersion.Platform == PlatformID.Win32NT;

        [STAThread]
        public static void Main(string[] args)
        {
            if (OnWindows) Native.UseScreenScaling();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args.Length > 0 && args[0] == "--check") { Application.Run(new CheckForm()); return; }

            bool first;
            string replaced = null;
            using (Mutex one = new Mutex(true, "MouseSwitcherWidget", out first))
            {
                if (!first && !OldOneClosed(one, out replaced)) return;
                string file = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "settings-" + Environment.MachineName + ".txt");
                string entry = Startup.Program;
                FirstStart.TakeOver(file, replaced, entry);
                if (Startup.Follows(entry, replaced)) Startup.Set(true);
                Settings settings = new Settings(file);
                settings.KeepOldVersion();
                Application.Run(new WidgetForm(new WindowsPortFinder(), settings, Environment.MachineName));
                GC.KeepAlive(one);
            }
        }

        // All versions use the same lock, so two never run together. Asks before closing the other one.
        static bool OldOneClosed(Mutex one, out string replaced)
        {
            replaced = null;
            string question = "The old Mouse Switcher is still open.\n\nClose it and start the new one? The old one stays on this PC, so you can go back.";
            List<Process> old = new List<Process>(Process.GetProcessesByName("MouseSwitcher"));
            if (old.Count == 0)
            {
                foreach (Process p in Process.GetProcessesByName("MouseSwitcher2"))
                {
                    string at = PathOf(p);
                    if (at == null || string.Equals(at, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase)) continue;
                    replaced = at;                                      // version 2 from another folder
                    old.Add(p);
                }
                if (old.Count == 0) return false;                       // this one is already on the screen
                question = "An earlier version of the bar is open.\n\nClose it and use this one from now on? Your settings and \"Start with Windows\" move over.";
            }
            if (MessageBox.Show(question, "MX Bridge", MessageBoxButtons.OKCancel) != DialogResult.OK) return false;
            foreach (Process p in old)
            {
                try { if (Native.AskToClose("Mouse Switcher", p.Id)) p.WaitForExit(4000); }
                catch (InvalidOperationException) { }
            }
            try { if (one.WaitOne(1000)) return true; }
            catch (AbandonedMutexException) { return true; }
            MessageBox.Show("It didn't close. Right-click the old bar, choose \"Close the widget\", then start the new one again.", "MX Bridge");
            return false;
        }

        static string PathOf(Process p)
        {
            try { return p.MainModule.FileName; }
            catch (System.ComponentModel.Win32Exception) { return null; }
            catch (InvalidOperationException) { return null; }          // it has just closed
        }
    }
}
