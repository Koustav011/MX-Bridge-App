// The check: reads the mouse and never switches it.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace MouseSwitcher
{
    public static class CheckReport
    {
        public static string Write(IPortFinder ports, List<HidInterface> parts, string machine)
        {
            StringBuilder t = new StringBuilder();
            MouseInfo m = new MouseFinder(ports).Read();
            if (m == null)
            {
                t.AppendLine("RESULT: your mouse didn't answer on this PC.");
                t.AppendLine();
                t.AppendLine("1. Press the button under the mouse until this PC's number lights up.");
                t.AppendLine("2. Move the mouse to check that the pointer moves here.");
                t.AppendLine("3. Run this check again.");
            }
            else
            {
                List<int> others = new List<int>();
                for (int i = 0; i < m.Hosts.Count; i++)
                    if (i != m.CurrentHost && m.Hosts[i].Paired != false) others.Add(i);
                t.AppendLine(others.Count > 0
                    ? "RESULT: ready. The widget can switch this mouse."
                    : "RESULT: the mouse works, but it is paired with this PC only.");
                t.AppendLine();
                t.AppendLine("Mouse:       " + (m.Name.Length > 0 ? m.Name : "(no name)"));
                t.AppendLine("Connection:  " + (m.ViaReceiver ? "USB receiver, slot " + m.Device : "Bluetooth"));
                BatteryReading b = m.Battery;
                t.AppendLine("Battery:     " + (b == null || b.Percent < 0 && b.Level.Length == 0 ? "not reported"
                    : (b.Percent >= 0 ? b.Percent + "%" : b.Level) + (b.Charge == Charge.Charging ? ", charging" : b.Charge == Charge.Full ? ", fully charged" : "")));
                t.AppendLine("This PC:     channel " + (m.CurrentHost + 1) + " (" + machine + ")");
                for (int i = 0; i < m.Hosts.Count; i++)
                {
                    HostSlot h = m.Hosts[i];
                    string state = h.Paired == null ? "not reported" : h.Paired.Value ? "paired" : "empty";
                    t.AppendLine("Channel " + (i + 1) + ":   " + state + (h.Name.Length > 0 ? ", " + h.Name : "")
                        + (i == m.CurrentHost ? "  <- the mouse is here" : ""));
                }
            }
            t.AppendLine();
            t.AppendLine("Nothing was switched or changed.");
            t.AppendLine();
            t.AppendLine("Details:");
            if (parts.Count == 0) t.AppendLine("  no Logitech device found on this PC");
            foreach (HidInterface i in parts)
                t.AppendLine(string.Format(CultureInfo.InvariantCulture, "  {0:X4}  page {1:X4}  usage {2:X4}  in {3}  out {4}",
                    i.ProductId, i.UsagePage, i.Usage, i.InputLength, i.OutputLength));
            if (m != null) t.AppendLine(string.Format(CultureInfo.InvariantCulture, "  battery feature {0:X4} at index {1}", m.BatteryFeature, m.BatteryIndex));
            if (m != null) t.AppendLine("  switch feature at index " + m.ChangeHostIndex + ", device type " + m.Type);
            t.AppendLine("  " + Environment.OSVersion.VersionString);
            return t.ToString();
        }
    }

    public class CheckForm : Form
    {
        readonly TextBox text = new TextBox();
        readonly Button copy = new Button();

        public CheckForm()
        {
            Text = "Mouse check";
            Font = new Font("Segoe UI", 9f);
            StartPosition = FormStartPosition.CenterScreen;
            float scale;
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96f;
            ClientSize = new Size((int)(560 * scale), (int)(440 * scale));
            text.Multiline = true;
            text.ReadOnly = true;
            text.ScrollBars = ScrollBars.Vertical;
            text.Dock = DockStyle.Fill;
            text.Font = new Font("Consolas", 10f);
            text.Text = "Reading the mouse. This takes a few seconds...";
            text.TabStop = false;
            copy.Text = "Copy this report";
            copy.Dock = DockStyle.Bottom;
            copy.Height = (int)(36 * scale);
            copy.Enabled = false;
            copy.Click += delegate { Clipboard.SetText(text.Text); copy.Text = "Copied. It holds your device names."; };
            Controls.Add(text);
            Controls.Add(copy);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Thread t = new Thread(delegate()
            {
                string report;
                try { report = CheckReport.Write(new WindowsPortFinder(), WindowsPortFinder.List(), Environment.MachineName); }
                catch (Exception x) { report = "RESULT: the check failed.\r\n\r\nNothing was switched or changed.\r\n\r\n" + x; }
                try { BeginInvoke((MethodInvoker)delegate { text.Text = report; copy.Enabled = true; }); }
                catch (InvalidOperationException) { }               // closed before it finished
            });
            t.IsBackground = true;
            t.Start();
        }
    }
}
