// The only file that talks to Windows device and window functions.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace MouseSwitcher
{
    public static class Native
    {
        public const uint GenericReadWrite = 0xC0000000;
        public const uint ShareReadWrite = 3;
        public const uint OpenExisting = 3;
        public const uint Overlapped = 0x40000000;
        public const int HidpSuccess = 0x00110000;

        [StructLayout(LayoutKind.Sequential)]
        public struct InterfaceData { public int Size; public Guid Class; public int Flags; public IntPtr Reserved; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct InterfaceDetail
        {
            public int Size;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 1024)] public string Path;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct HidAttributes { public int Size; public ushort Vendor, Product, Version; }

        [StructLayout(LayoutKind.Sequential)]
        public struct HidCaps
        {
            public ushort Usage, UsagePage, InputLength, OutputLength, FeatureLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 27)] public ushort[] Rest;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct RawInputDevice { public ushort UsagePage, Usage; public uint Flags; public IntPtr Window; }

        [StructLayout(LayoutKind.Sequential)]
        public struct RawInputHeader { public uint Type, Size; public IntPtr Device, WParam; }

        [DllImport("hid.dll")] public static extern void HidD_GetHidGuid(out Guid g);
        [DllImport("hid.dll")] [return: MarshalAs(UnmanagedType.U1)]
        public static extern bool HidD_GetAttributes(SafeFileHandle h, ref HidAttributes a);
        [DllImport("hid.dll")] [return: MarshalAs(UnmanagedType.U1)]
        public static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr data);
        [DllImport("hid.dll")] [return: MarshalAs(UnmanagedType.U1)]
        public static extern bool HidD_FreePreparsedData(IntPtr data);
        [DllImport("hid.dll")] public static extern int HidP_GetCaps(IntPtr data, out HidCaps caps);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr SetupDiGetClassDevsW(ref Guid g, IntPtr enumerator, IntPtr window, int flags);
        [DllImport("setupapi.dll", SetLastError = true)]
        public static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr info, ref Guid g, int index, ref InterfaceData data);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool SetupDiGetDeviceInterfaceDetailW(IntPtr set, ref InterfaceData data, ref InterfaceDetail detail, int size, IntPtr needed, IntPtr info);
        [DllImport("setupapi.dll")] public static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern SafeFileHandle CreateFileW(string path, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CancelIoEx(SafeFileHandle h, IntPtr overlapped);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RegisterRawInputDevices(RawInputDevice[] devices, uint count, uint size);
        [DllImport("user32.dll")]
        public static extern int GetRawInputData(IntPtr input, uint command, out RawInputHeader data, ref uint size, uint headerSize);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetRawInputDeviceInfoW(IntPtr device, uint command, StringBuilder data, ref uint size);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr window);

        // Each screen's own scaling where Windows can (10 version 1703 and later).
        public static void UseScreenScaling()
        {
            try { if (SetProcessDpiAwarenessContext(new IntPtr(-4))) return; }
            catch (EntryPointNotFoundException) { }
            SetProcessDPIAware();
        }

        public static int WindowDpi(IntPtr window)              // 0: this Windows can't say
        {
            try { return (int)GetDpiForWindow(window); }
            catch (EntryPointNotFoundException) { return 0; }
        }

        [StructLayout(LayoutKind.Sequential)] public struct XY { public int X, Y; public XY(int x, int y) { X = x; Y = y; } }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] struct Blend { public byte Op, Flags, Alpha, Format; }
        [DllImport("user32.dll", SetLastError = true)]
        static extern bool UpdateLayeredWindow(IntPtr window, IntPtr screen, ref XY at, ref XY size, IntPtr source, ref XY from, int key, ref Blend blend, int flags);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr window);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window, IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr thing);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr thing);

        // Shows a picture with soft, see-through edges as the whole window.
        public static void ShowPicture(IntPtr window, System.Drawing.Bitmap picture, int x, int y, byte alpha)
        {
            IntPtr screen = GetDC(IntPtr.Zero), memory = CreateCompatibleDC(screen);
            IntPtr bits = picture.GetHbitmap(System.Drawing.Color.FromArgb(0)), old = SelectObject(memory, bits);
            try
            {
                XY at = new XY(x, y), size = new XY(picture.Width, picture.Height), from = new XY(0, 0);
                Blend b = new Blend();
                b.Alpha = alpha;
                b.Format = 1;                                   // the picture carries its own transparency
                UpdateLayeredWindow(window, screen, ref at, ref size, memory, ref from, 0, ref b, 2);
            }
            finally
            {
                SelectObject(memory, old);
                DeleteObject(bits);
                DeleteDC(memory);
                ReleaseDC(IntPtr.Zero, screen);
            }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowW(string kind, string title);
        [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr window, out int process);
        [DllImport("user32.dll")] static extern bool PostMessageW(IntPtr window, uint message, IntPtr a, IntPtr b);

        // The same as clicking a window's X, and only if that window belongs to that program.
        public static bool AskToClose(string title, int process)
        {
            IntPtr w = FindWindowW(null, title);
            int owner;
            if (w == IntPtr.Zero) return false;
            GetWindowThreadProcessId(w, out owner);
            return owner == process && PostMessageW(w, 0x0010, IntPtr.Zero, IntPtr.Zero);
        }

        [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr window, int id);
        [DllImport("user32.dll")] static extern bool SystemParametersInfoW(uint what, uint n, out int value, uint how);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int what, ref int value, int size);

        // "Transparency effects" in Windows' own settings.
        public static bool SeeThroughOn()
        {
            try
            {
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    object v = k == null ? null : k.GetValue("EnableTransparency");
                    return !(v is int) || (int)v != 0;
                }
            }
            catch (Exception) { return true; }
        }

        // "Animation effects" in Windows' accessibility settings.
        public static bool AnimationsOn()
        {
            int on;
            return !SystemParametersInfoW(0x1042, 0, out on, 0) || on != 0;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageW(IntPtr window, int message, IntPtr a, string b);
        public static void Placeholder(IntPtr textBox, string text) { SendMessageW(textBox, 0x1501, new IntPtr(1), text); }

        public static void DarkTitle(IntPtr window, bool dark)
        {
            int v = dark ? 1 : 0;
            try { DwmSetWindowAttribute(window, 20, ref v, 4); } catch (DllNotFoundException) { }
        }
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr window, string app, string ids);
        public static void DarkScroll(IntPtr window, bool dark)
        {
            try { SetWindowTheme(window, dark ? "DarkMode_Explorer" : "Explorer", null); } catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { }
        }
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr window);
    }

    public class HidInterface
    {
        public string Path;
        public int ProductId, UsagePage, Usage, InputLength, OutputLength;
    }

    public static class DevicePath
    {
        static readonly Regex Ids = new Regex(@"vid[_&](?:[0-9a-f]{2})?046d.pid[_&]([0-9a-f]{4})", RegexOptions.IgnoreCase);
        static readonly Regex Collection = new Regex(@"&col[0-9a-f]{2}", RegexOptions.IgnoreCase);

        // Logitech product id inside a Windows device path, or -1.
        // USB:       \\?\HID#VID_046D&PID_C548&MI_02&Col01#...
        // Bluetooth: \\?\HID#{00001812-...}_Dev_VID&02046d_PID&b034_REV&0011_...&Col01#...
        public static int LogitechProduct(string path)
        {
            Match m = Ids.Match(path ?? "");
            return m.Success ? int.Parse(m.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture) : -1;
        }

        // The collections of one device differ in "&ColNN" and in the instance
        // part after the second '#', whose last number is the collection too.
        public static string DeviceKey(string path)
        {
            string p = Collection.Replace(path.ToLowerInvariant(), "");
            string[] parts = p.Split('#');
            if (parts.Length >= 3)
            {
                int cut = parts[2].LastIndexOf('&');
                if (cut > 0) parts[2] = parts[2].Substring(0, cut);
            }
            return string.Join("#", parts);
        }
    }

    public class WindowsPortFinder : IPortFinder
    {
        public List<IPort> Find()
        {
            Dictionary<string, WindowsPort> ports = new Dictionary<string, WindowsPort>();
            List<IPort> found = new List<IPort>();
            foreach (HidInterface i in List())
            {
                // HID++ collections: vendor page, 20-byte (long) or 7-byte (short) messages.
                if (i.UsagePage < 0xFF00 || (i.OutputLength != 20 && i.OutputLength != 7)) continue;
                string key = DevicePath.DeviceKey(i.Path);
                WindowsPort p;
                if (!ports.TryGetValue(key, out p))
                {
                    p = new WindowsPort(key, i.ProductId);
                    ports[key] = p;
                    found.Add(p);
                }
                p.Parts.Add(i);
            }
            return found;
        }

        // Every Logitech HID collection on this PC. Looks only; opens nothing for writing.
        public static List<HidInterface> List()
        {
            List<HidInterface> result = new List<HidInterface>();
            Guid hid;
            Native.HidD_GetHidGuid(out hid);
            IntPtr set = Native.SetupDiGetClassDevsW(ref hid, IntPtr.Zero, IntPtr.Zero, 0x12); // present + interfaces
            if (set == new IntPtr(-1)) return result;
            try
            {
                Native.InterfaceData data = new Native.InterfaceData();
                data.Size = Marshal.SizeOf(typeof(Native.InterfaceData));
                for (int n = 0; Native.SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref hid, n, ref data); n++)
                {
                    Native.InterfaceDetail detail = new Native.InterfaceDetail();
                    detail.Size = IntPtr.Size == 8 ? 8 : 6;     // fixed by Windows, not the real size
                    if (!Native.SetupDiGetDeviceInterfaceDetailW(set, ref data, ref detail,
                            Marshal.SizeOf(typeof(Native.InterfaceDetail)), IntPtr.Zero, IntPtr.Zero)) continue;
                    HidInterface i = Describe(detail.Path);
                    if (i != null) result.Add(i);
                }
            }
            finally { Native.SetupDiDestroyDeviceInfoList(set); }
            return result;
        }

        static HidInterface Describe(string path)
        {
            using (SafeFileHandle h = Native.CreateFileW(path, 0, Native.ShareReadWrite, IntPtr.Zero, Native.OpenExisting, 0, IntPtr.Zero))
            {
                if (h.IsInvalid) return null;
                Native.HidAttributes a = new Native.HidAttributes();
                a.Size = Marshal.SizeOf(typeof(Native.HidAttributes));
                if (!Native.HidD_GetAttributes(h, ref a) || a.Vendor != 0x046D) return null;
                IntPtr data;
                if (!Native.HidD_GetPreparsedData(h, out data)) return null;
                Native.HidCaps c;
                int ok = Native.HidP_GetCaps(data, out c);
                Native.HidD_FreePreparsedData(data);
                if (ok != Native.HidpSuccess) return null;
                HidInterface i = new HidInterface();
                i.Path = path;
                i.ProductId = a.Product;
                i.UsagePage = c.UsagePage;
                i.Usage = c.Usage;
                i.InputLength = c.InputLength;
                i.OutputLength = c.OutputLength;
                return i;
            }
        }
    }

    public class WindowsPort : IPort
    {
        public readonly List<HidInterface> Parts = new List<HidInterface>();
        readonly string key;
        readonly int product;

        public WindowsPort(string key, int product) { this.key = key; this.product = product; }
        public string Key { get { return key; } }
        public int ProductId { get { return product; } }
        public bool IsReceiver { get { return (product & 0xFF00) == 0xC500; } }  // Bolt C548, Unifying C52B, ...

        public ILink Open()
        {
            WindowsLink link = new WindowsLink();
            foreach (HidInterface i in Parts) link.Add(i);
            if (link.IsOpen) return link;
            link.Dispose();
            return null;
        }
    }

    // Long and short messages can live on two separate handles. Replies from
    // both land in one queue.
    public class WindowsLink : ILink
    {
        class Pipe { public SafeFileHandle Handle; public FileStream Stream; public int In, Out; }

        readonly List<Pipe> pipes = new List<Pipe>();
        readonly Queue<byte[]> inbox = new Queue<byte[]>();
        volatile bool closed;
        int listening;                      // pipes that can still bring a message

        public bool IsOpen { get { return pipes.Count > 0; } }
        public bool Alive { get { return !closed && Thread.VolatileRead(ref listening) > 0; } }
        public void Wake() { lock (inbox) { woken = true; Monitor.PulseAll(inbox); } }
        bool woken;

        void Lost() { if (Interlocked.Decrement(ref listening) <= 0) Wake(); }

        public void Add(HidInterface i)
        {
            SafeFileHandle h = Native.CreateFileW(i.Path, Native.GenericReadWrite, Native.ShareReadWrite,
                IntPtr.Zero, Native.OpenExisting, Native.Overlapped, IntPtr.Zero);
            if (h.IsInvalid) { h.Dispose(); return; }
            Pipe p = new Pipe();
            p.Handle = h;
            p.In = i.InputLength;
            p.Out = i.OutputLength;
            try { p.Stream = new FileStream(h, FileAccess.ReadWrite, 1, true); }
            catch (Exception) { h.Dispose(); return; }
            pipes.Add(p);
            if (p.In > 0) { Interlocked.Increment(ref listening); Listen(p); }
        }

        void Listen(Pipe p)
        {
            byte[] buffer = new byte[p.In];
            try
            {
                p.Stream.BeginRead(buffer, 0, buffer.Length, delegate(IAsyncResult r)
                {
                    int n;
                    try { n = p.Stream.EndRead(r); }
                    catch (Exception) { Lost(); return; }   // closed, or the mouse left
                    if (n <= 0 || closed) { Lost(); return; }
                    byte[] message = new byte[n];
                    Array.Copy(buffer, message, n);
                    lock (inbox) { inbox.Enqueue(message); Monitor.Pulse(inbox); }
                    Listen(p);
                }, null);
            }
            catch (Exception) { Lost(); }                   // the mouse left; Receive returns at once
        }

        public bool Send(byte[] frame)
        {
            foreach (Pipe p in pipes)
            {
                if (p.Out != frame.Length) continue;
                try
                {
                    // A Bluetooth mouse that has left can hold a write for many seconds.
                    IAsyncResult r = p.Stream.BeginWrite(frame, 0, frame.Length, null, null);
                    if (!r.AsyncWaitHandle.WaitOne(1500)) Native.CancelIoEx(p.Handle, IntPtr.Zero);
                    p.Stream.EndWrite(r);
                    return true;
                }
                catch (Exception) { return false; }
            }
            return false;
        }

        public byte[] Receive(int timeoutMs)
        {
            lock (inbox)
            {
                int start = Environment.TickCount;
                while (inbox.Count == 0)
                {
                    int left = timeoutMs - unchecked(Environment.TickCount - start);
                    if (left <= 0 || woken && !Alive) return null;
                    if (woken) { woken = false; return null; }
                    Monitor.Wait(inbox, left);
                }
                return inbox.Dequeue();
            }
        }

        public void Dispose()
        {
            closed = true;
            foreach (Pipe p in pipes)
            {
                try { Native.CancelIoEx(p.Handle, IntPtr.Zero); } catch (Exception) { }
                try { p.Stream.Dispose(); } catch (Exception) { }
            }
            pipes.Clear();
        }
    }
}
