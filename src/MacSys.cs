// What the Mac desktop reads from Windows and asks of it: the program in front, sound, brightness, radios, what is playing, keys.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32;
using Windows.Devices.Radios;
using Windows.Foundation;
using Windows.Media.Control;

namespace Orchard
{
    static class MacSys
    {
        // ---- sound

        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator { }
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IEnum { [PreserveSig] int Skip(); [PreserveSig] int Default(int flow, int role, out IDev d); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDev { [PreserveSig] int Activate(ref Guid i, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IVol { [PreserveSig] int A(); [PreserveSig] int B(); [PreserveSig] int C(); [PreserveSig] int D(); [PreserveSig] int Set(float v, ref Guid g); [PreserveSig] int E(); [PreserveSig] int Get(out float v); [PreserveSig] int F(); [PreserveSig] int G(); [PreserveSig] int H(); [PreserveSig] int I(); [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool m, ref Guid g); [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m); }
        static IVol Vol() { IDev d; if (((IEnum)new Enumerator()).Default(0, 1, out d) != 0) return null; Guid g = typeof(IVol).GUID; object o; return d.Activate(ref g, 23, IntPtr.Zero, out o) == 0 ? (IVol)o : null; }
        /// 0..1, or -1 when there is no sound device.
        public static double Volume { get { try { IVol v = Vol(); float f; bool m; if (v == null || v.Get(out f) != 0) return -1; v.GetMute(out m); return m ? 0 : f; } catch (Exception) { return -1; } } set { try { IVol v = Vol(); Guid g = Guid.Empty; if (v != null) { v.Set((float)Math.Max(0, Math.Min(1, value)), ref g); v.SetMute(value < .005, ref g); } } catch (Exception) { } } }

        // ---- brightness (WMI: slow, so never on the window's thread)

        public static double Brightness()
        {
            try { using (var s = new System.Management.ManagementObjectSearcher("root\\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness")) foreach (System.Management.ManagementObject o in s.Get()) return Convert.ToInt32(o["CurrentBrightness"]) / 100.0; } catch (Exception) { } return -1;
        }
        public static void Brightness(double v)
        {
            try { using (var s = new System.Management.ManagementObjectSearcher("root\\WMI", "SELECT * FROM WmiMonitorBrightnessMethods")) foreach (System.Management.ManagementObject o in s.Get()) o.InvokeMethod("WmiSetBrightness", new object[] { (uint)0, (byte)Math.Round(Math.Max(.03, Math.Min(1, v)) * 100) }); } catch (Exception) { }
        }

        // ---- radios and what is playing

        /// Latitude and longitude from Windows to about a kilometre, which is worth three seconds of sun; null when location is off.
        public static double[] Where()
        {
            if (Wait(global::Windows.Devices.Geolocation.Geolocator.RequestAccessAsync()) != global::Windows.Devices.Geolocation.GeolocationAccessStatus.Allowed) return null;
            global::Windows.Devices.Geolocation.BasicGeoposition p = Wait(new global::Windows.Devices.Geolocation.Geolocator { DesiredAccuracyInMeters = 1000 }.GetGeopositionAsync(TimeSpan.FromMinutes(20), TimeSpan.FromSeconds(20)), 4400).Coordinate.Point.Position; return new[] { Math.Round(p.Latitude, 2), Math.Round(p.Longitude, 2) };
        }
        static T Wait<T>(IAsyncOperation<T> o, int turns = 600) { for (int i = 0; i < turns && o.Status == AsyncStatus.Started; i++) Thread.Sleep(5); if (o.Status != AsyncStatus.Completed) throw new TimeoutException(); return o.GetResults(); }
        static Radio Find(RadioKind k) { return Wait(Radio.GetRadiosAsync()).FirstOrDefault(r => r.Kind == k); }
        /// 1 on, 0 off, -1 not there.
        public static int WiFi { get { return Is(RadioKind.WiFi); } }
        public static int Bluetooth { get { return Is(RadioKind.Bluetooth); } }
        static int Is(RadioKind k) { try { Radio r = Find(k); return r == null ? -1 : r.State == RadioState.On ? 1 : 0; } catch (Exception) { return -1; } }
        public static void Switch(bool wifi, bool on) { Radio r = Find(wifi ? RadioKind.WiFi : RadioKind.Bluetooth); if (r != null) Wait(r.SetStateAsync(on ? RadioState.On : RadioState.Off)); }
        public static bool Online { get { return System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().Any(n => n.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Wireless80211 && n.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up); } }

        public sealed class Song { public string Title, Artist; public bool Playing; public byte[] Art; }
        static GlobalSystemMediaTransportControlsSession Session() { return Wait(GlobalSystemMediaTransportControlsSessionManager.RequestAsync()).GetCurrentSession(); }
        static byte[] Cover(global::Windows.Storage.Streams.IRandomAccessStreamReference r)
        {
            if (r == null) return null; try { var s = Wait(r.OpenReadAsync()); uint n = (uint)Math.Min(s.Size, 4000000); var d = new global::Windows.Storage.Streams.DataReader(s.GetInputStreamAt(0)); var l = d.LoadAsync(n); for (int i = 0; i < 400 && l.Status == AsyncStatus.Started; i++) Thread.Sleep(5); byte[] b = new byte[d.UnconsumedBufferLength]; d.ReadBytes(b); return b.Length > 0 ? b : null; } catch (Exception) { return null; }
        }
        public static Song Now(bool art = false) { try { var s = Session(); if (s == null) return null; var p = Wait(s.TryGetMediaPropertiesAsync()); return string.IsNullOrEmpty(p.Title) ? null : new Song { Title = p.Title, Artist = p.Artist, Art = art ? Cover(p.Thumbnail) : null, Playing = s.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing }; } catch (Exception) { return null; } }
        public static void Media(int what) { try { var s = Session(); if (s != null) Wait(what == 0 ? s.TryTogglePlayPauseAsync() : what > 0 ? s.TrySkipNextAsync() : s.TrySkipPreviousAsync()); } catch (Exception) { } }

        // ---- light and dark

        const string Theme = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        public static bool Dark { get { object o = Registry.GetValue(@"HKEY_CURRENT_USER\" + Theme, "AppsUseLightTheme", 1); return o is int && (int)o == 0; } }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h, int m, IntPtr w, string l, int f, int ms, out IntPtr r);
        public static void SetDark(bool d) { using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Theme)) { k.SetValue("AppsUseLightTheme", d ? 0 : 1); k.SetValue("SystemUsesLightTheme", d ? 0 : 1); } IntPtr r; SendMessageTimeout((IntPtr)0xFFFF, 0x1A, IntPtr.Zero, "ImmersiveColorSet", 2, 300, out r); }

        // ---- the program in front

        public delegate void WinEvent(IntPtr h, uint e, IntPtr w, int o, int c, uint t, uint ms);
        [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint a, uint b, IntPtr m, WinEvent p, uint pid, uint tid, uint f);
        [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, int c);
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern void keybd_event(byte k, byte s, int f, IntPtr x);
        public static string Title(IntPtr h) { StringBuilder s = new StringBuilder(300); GetWindowText(h, s, 300); return s.ToString(); }
        public static string File_(IntPtr h) { int p; Win.GetWindowThreadProcessId(h, out p); try { using (Process q = Process.GetProcessById(p)) return q.MainModule.FileName; } catch (Exception) { return null; } }

        /// The desktop and the file manager are the Finder, as on a Mac.
        public static string Name(IntPtr h)
        {
            string f = h == IntPtr.Zero ? null : File_(h); string n = f == null ? "" : System.IO.Path.GetFileNameWithoutExtension(f).ToLowerInvariant(); if (f == null && h == IntPtr.Zero || n == "explorer" || n == "rustyfiles") return "Finder"; if (f == null) { string t = Title(h); return t.Length == 0 ? "Finder" : Last(t); }
            if (n == "applicationframehost" || n == "systemsettings") return Last(Title(h)); string d = null; try { d = FileVersionInfo.GetVersionInfo(f).FileDescription; } catch (Exception) { } d = string.IsNullOrEmpty(d) || d.Length > 32 ? System.IO.Path.GetFileNameWithoutExtension(f) : d.Trim(); return d;
        }
        static string Last(string t) { int i = t.LastIndexOf(" - "); return i > 0 && i < t.Length - 3 ? t.Substring(i + 3) : t; }

        /// The windows of the same program, for the Window menu.
        public static List<IntPtr> Windows(IntPtr of) { int p; Win.GetWindowThreadProcessId(of, out p); List<IntPtr> l = new List<IntPtr>(); Win.EnumWindows((h, x) => { int q; Win.GetWindowThreadProcessId(h, out q); if (q == p && IsWindowVisible(h) && GetWindow(h, 4) == IntPtr.Zero && Title(h).Length > 0 && (GetWindowLong(h, -20) & 0x80) == 0) l.Add(h); return true; }, IntPtr.Zero); return l; }
        /// Other programs' windows that are open, for Hide Others.
        public static List<IntPtr> Others(IntPtr of) { int p, me = Process.GetCurrentProcess().Id; Win.GetWindowThreadProcessId(of, out p); List<IntPtr> l = new List<IntPtr>(); Win.EnumWindows((h, x) => { int q; Win.GetWindowThreadProcessId(h, out q); if (q != p && q != me && IsWindowVisible(h) && !IsIconic(h) && GetWindow(h, 4) == IntPtr.Zero && Title(h).Length > 0 && (GetWindowLong(h, -20) & 0x80) == 0 && (GetWindowLong(h, -16) & 0x20000) != 0) l.Add(h); return true; }, IntPtr.Zero); return l; }

        /// Press keys together: "ctrl+shift+n".
        public static void Keys(string s)
        {
            List<byte> k = new List<byte>(); foreach (string q in s.ToLowerInvariant().Split('+')) k.Add(q == "ctrl" ? (byte)17 : q == "shift" ? (byte)16 : q == "alt" ? (byte)18 : q == "win" ? (byte)91 : q == "plus" ? (byte)0xBB : q == "minus" ? (byte)0xBD : q == "left" ? (byte)37 : q == "up" ? (byte)38 : q == "right" ? (byte)39 : q == "space" ? (byte)32 : q.Length > 1 && q[0] == 'f' ? (byte)(111 + int.Parse(q.Substring(1))) : (byte)char.ToUpperInvariant(q[0]));
            foreach (byte b in k) keybd_event(b, 0, b == 91 || (b >= 37 && b <= 40) ? 1 : 0, IntPtr.Zero); k.Reverse(); foreach (byte b in k) keybd_event(b, 0, (b == 91 || (b >= 37 && b <= 40) ? 1 : 0) | 2, IntPtr.Zero);
        }
        public static void Run(string f, string a = null) { try { Process.Start(new ProcessStartInfo(f, a ?? "") { UseShellExecute = true }); } catch (Exception e) { App.I.Log(e); } }

        [StructLayout(LayoutKind.Sequential)] struct InputInfo { public int Size; public uint Tick; } [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref InputInfo l);
        public static double Idle { get { InputInfo l = new InputInfo { Size = 8 }; GetLastInputInfo(ref l); return (uint)(Environment.TickCount - (int)l.Tick) / 1000.0; } }

        [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user); static long i0, t0;
        /// How busy the processors were since it was last asked, 0..1.
        public static double Busy() { long i, k, u; GetSystemTimes(out i, out k, out u); long t = k + u; double r = t0 == 0 || t == t0 ? 0 : 1 - (i - i0) / (double)(t - t0); i0 = i; t0 = t; return Math.Max(0, Math.Min(1, r)); }
        [StructLayout(LayoutKind.Sequential)] struct Mem { public int Size, Load; public ulong Total, Free, A, B, C, D, E; } [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Mem m);
        public static double Memory(out double gb) { Mem m = new Mem { Size = 64 }; GlobalMemoryStatusEx(ref m); gb = m.Total / 1073741824.0; return m.Load / 100.0; }

        // ---- a strip of the screen kept free

        [StructLayout(LayoutKind.Sequential)] struct Bar { public int Size; public IntPtr H; public int Msg, Edge; public Win.RECT R; public IntPtr L; }
        [DllImport("shell32.dll")] static extern IntPtr SHAppBarMessage(int m, ref Bar b);
        public static void Reserve(IntPtr h, System.Drawing.Rectangle screen, int height, int msg, int edge = 1) { Bar b = new Bar { Size = Marshal.SizeOf(typeof(Bar)), H = h, Msg = msg, Edge = edge }; SHAppBarMessage(0, ref b); b.R = edge == 1 ? new Win.RECT { L = screen.Left, T = screen.Top, R = screen.Right, B = screen.Top + height } : new Win.RECT { L = screen.Left, T = screen.Bottom - height, R = screen.Right, B = screen.Bottom }; SHAppBarMessage(3, ref b); }
        public static void Release(IntPtr h) { Bar b = new Bar { Size = Marshal.SizeOf(typeof(Bar)), H = h }; SHAppBarMessage(1, ref b); }
    }
}
