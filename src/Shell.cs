// Programs, their pictures and windows, the bin, files, and Windows' own taskbar, which steps aside while the Mac's Dock is there.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SD = System.Drawing;
using LinearGradientBrush = System.Drawing.Drawing2D.LinearGradientBrush;

namespace Orchard
{
    public sealed class AppItem { public string Id, Name, Exe; public string Launch { get { return Id.StartsWith("exe:") ? Id.Substring(4) : "shell:AppsFolder\\" + Id; } } }

    static class Shell
    {
        // ---- pictures

        [StructLayout(LayoutKind.Sequential)] struct Size { public int W, H; }
        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IFactory { [PreserveSig] int GetImage(Size s, int flags, out IntPtr bmp); }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHCreateItemFromParsingName(string n, IntPtr b, ref Guid g, [MarshalAs(UnmanagedType.Interface)] out IFactory f);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
        [StructLayout(LayoutKind.Sequential)] struct Dib { public int Type, W, H, Stride; public short Planes, Bits; public IntPtr Data; }
        [DllImport("gdi32.dll")] static extern int GetObject(IntPtr h, int n, out Dib b);

        /// The picture Windows has for a program or a file, with its transparency. `thumb`: what is in the file, when there is such.
        public static SD.Bitmap Picture(string path, int size, bool thumb)
        {
            Guid g = typeof(IFactory).GUID; IFactory f; if (SHCreateItemFromParsingName(path, IntPtr.Zero, ref g, out f) != 0) return null; IntPtr h; if (f.GetImage(new Size { W = size, H = size }, thumb ? 0 : 4, out h) != 0) return null;
            try { Dib d; GetObject(h, Marshal.SizeOf(typeof(Dib)), out d); if (d.Bits != 32 || d.Data == IntPtr.Zero) return SD.Image.FromHbitmap(h); byte[] q = new byte[d.Stride * d.H]; Marshal.Copy(d.Data, q, 0, q.Length);
                // some have their rows from the top, some from the foot, and nothing in them says which: Windows' own drawing of it does
                bool down = false; using (SD.Bitmap sure = SD.Image.FromHbitmap(h)) { Pix w = Pix.From(sure); long a0 = 0, b0 = 0; for (int y = 0; y < d.H; y += Math.Max(1, d.H / 40)) for (int x = 0; x < d.W; x += Math.Max(1, d.W / 40)) for (int k = 0; k < 3; k++) { int o = w.B[(y * d.W + x) * 4 + k]; a0 += Math.Abs(o - q[(d.H - 1 - y) * d.Stride + x * 4 + k]); b0 += Math.Abs(o - q[y * d.Stride + x * 4 + k]); } down = b0 < a0; } Pix p = new Pix(d.W, d.H); bool any = false; for (int y = 0; y < d.H; y++) for (int x = 0; x < d.W; x++) { int s = (down ? y : d.H - 1 - y) * d.Stride + x * 4, o = (y * d.W + x) * 4; byte a = q[s + 3]; any |= a != 0; for (int k = 0; k < 3; k++) p.B[o + k] = a == 0 ? (byte)0 : (byte)Math.Min(255, q[s + k] * 255 / a); p.B[o + 3] = a; } if (!any) for (int i = 3; i < p.B.Length; i += 4) p.B[i] = 255; return p.ToBitmap(); } finally { DeleteObject(h); Marshal.ReleaseComObject(f); }
        }

        /// The outline every tile shares, for pictures drawn elsewhere.
        public static Geometry Outline() { PathFigure f = new PathFigure { IsClosed = true }; for (int i = 0; i < 96; i++) { double a = i * Math.PI / 48, c = Math.Cos(a), q = Math.Sin(a); System.Windows.Point p = new System.Windows.Point(96 + Math.Sign(c) * Math.Pow(Math.Abs(c), .4) * 89, 96 + Math.Sign(q) * Math.Pow(Math.Abs(q), .4) * 89); if (i == 0) f.StartPoint = p; else f.Segments.Add(new LineSegment(p, true)); } PathGeometry g = new PathGeometry(new[] { f }); g.Freeze(); return g; }
        static GraphicsPath Squircle(float x, float y, float n)
        {
            GraphicsPath p = new GraphicsPath(); List<SD.PointF> q = new List<SD.PointF>(); for (int i = 0; i < 96; i++) { double a = i * Math.PI / 48, c = Math.Cos(a), s = Math.Sin(a); q.Add(new SD.PointF((float)(x + n / 2 + Math.Sign(c) * Math.Pow(Math.Abs(c), .4) * n / 2), (float)(y + n / 2 + Math.Sign(s) * Math.Pow(Math.Abs(s), .4) * n / 2))); } p.AddPolygon(q.ToArray()); return p;
        }
        static readonly Dictionary<string, BitmapSource> icons = new Dictionary<string, BitmapSource>();
        /// A program's picture in the shape every Mac program has: cut to it where it fills its square, else laid on a tile.
        public static BitmapSource Icon(string launch)
        {
            lock (icons) { BitmapSource b; if (icons.TryGetValue(launch, out b)) return b; } const int N = 192; const float M = 7, B = N - 2 * M;
            SD.Bitmap first = Picture(launch, 256, false); if (first != null) { SD.Rectangle q = Box(first, 150); if (Math.Max(q.Width, q.Height) < first.Width * .45) { SD.Bitmap small = Picture(launch, 48, false); if (small != null) { first.Dispose(); first = small; } } } // Windows lays a small icon on a large sheet
            using (SD.Bitmap raw = first) using (SD.Bitmap o = new SD.Bitmap(N, N))
            {
                using (SD.Graphics g = SD.Graphics.FromImage(o)) using (GraphicsPath sh = Squircle(M, M, B))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; for (int i = 5; i > 0; i--) using (GraphicsPath q = Squircle(M - i * .8f, M - i * .8f + 2.5f, B + i * 1.6f)) using (SD.SolidBrush k = new SD.SolidBrush(SD.Color.FromArgb(9, 0, 0, 0))) g.FillPath(k, q);
                    SD.Rectangle box; double full = raw == null ? 0 : Fill(raw, out box); box = raw == null ? SD.Rectangle.Empty : Box(raw);
                    if (raw != null && full > .90 && Math.Abs(box.Width - box.Height) < box.Width * .08) { using (SD.Bitmap cut = new SD.Bitmap(N, N)) { using (SD.Graphics c = SD.Graphics.FromImage(cut)) { c.InterpolationMode = InterpolationMode.HighQualityBicubic; c.DrawImage(raw, new SD.RectangleF(M - 2, M - 2, B + 4, B + 4), box, SD.GraphicsUnit.Pixel); } using (SD.TextureBrush t = new SD.TextureBrush(cut)) g.FillPath(t, sh); } }
                    else { using (LinearGradientBrush t = new LinearGradientBrush(new SD.RectangleF(0, M - 1, N, B + 2), SD.Color.FromArgb(255, 255, 255), SD.Color.FromArgb(228, 230, 236), 90f)) g.FillPath(t, sh); if (raw != null) { float k = B * .74f / Math.Max(box.Width, box.Height), w = box.Width * k, h = box.Height * k; g.DrawImage(raw, new SD.RectangleF(N / 2f - w / 2, N / 2f - h / 2, w, h), box, SD.GraphicsUnit.Pixel); } }
                    using (SD.Pen r = new SD.Pen(SD.Color.FromArgb(70, 255, 255, 255), 1.6f)) g.DrawPath(r, sh);
                }
                BitmapSource s = Bits(o); lock (icons) icons[launch] = s; return s;
            }
        }
        public static BitmapSource Smaller(BitmapSource s, int n)
        {
            Pix p = new Pix(s.PixelWidth, s.PixelHeight); s.CopyPixels(p.B, p.W * 4, 0); using (SD.Bitmap a = p.ToBitmap()) using (SD.Bitmap b = new SD.Bitmap(n, n)) { using (SD.Graphics g = SD.Graphics.FromImage(b)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(a, 0, 0, n, n); } return Bits(b); }
        }
        public static BitmapSource Bits(SD.Bitmap b) { Pix p = Pix.From(b); BitmapSource r = BitmapSource.Create(p.W, p.H, 96, 96, PixelFormats.Bgra32, null, p.B, p.W * 4); r.Freeze(); return r; }
        static SD.Rectangle Box(SD.Bitmap b, int over = 24) { Pix p = Pix.From(b); int l = p.W, t = p.H, r = 0, d = 0; for (int y = 0; y < p.H; y++) for (int x = 0; x < p.W; x++) if (p.B[(y * p.W + x) * 4 + 3] > over) { l = Math.Min(l, x); r = Math.Max(r, x + 1); t = Math.Min(t, y); d = Math.Max(d, y + 1); } return r <= l ? new SD.Rectangle(0, 0, p.W, p.H) : new SD.Rectangle(l, t, r - l, d - t); }
        static double Fill(SD.Bitmap b, out SD.Rectangle box) { box = Box(b); Pix p = Pix.From(b); int n = 0; for (int y = box.Top; y < box.Bottom; y++) for (int x = box.Left; x < box.Right; x++) if (p.B[(y * p.W + x) * 4 + 3] > 200) n++; return n / (double)Math.Max(1, box.Width * box.Height); }

        // ---- programs

        static List<AppItem> apps; static readonly object gate = new object();
        /// Everything in Windows' list of programs. Takes a second the first time: not for the window's thread.
        public static List<AppItem> Apps()
        {
            lock (gate)
            {
                if (apps != null) return apps; List<AppItem> l = new List<AppItem>(); dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); dynamic f = sh.NameSpace("shell:AppsFolder"); foreach (dynamic i in f.Items()) { string id = i.Path, n = i.Name; if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(n) || id.StartsWith("http", StringComparison.OrdinalIgnoreCase) || n.StartsWith("Uninstall", StringComparison.OrdinalIgnoreCase)) continue; string t = null; try { t = i.ExtendedProperty("System.Link.TargetParsingPath") as string; } catch (Exception) { } l.Add(new AppItem { Id = id, Name = n, Exe = t }); }
                return apps = l.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            }
        }
        public static AppItem Find(string id) { return Apps().FirstOrDefault(a => a.Id.Equals(id, StringComparison.OrdinalIgnoreCase)); }

        [StructLayout(LayoutKind.Sequential, Pack = 4)] struct Key { public Guid G; public int Id; }
        [StructLayout(LayoutKind.Explicit, Size = 24)] struct Var { [FieldOffset(0)] public short T; [FieldOffset(8)] public IntPtr P; }
        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IStore { [PreserveSig] int N(out int n); [PreserveSig] int At(int i, out Key k); [PreserveSig] int Get(ref Key k, out Var v); }
        [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr h, ref Guid g, out IStore s);
        [DllImport("ole32.dll")] static extern int PropVariantClear(ref Var v);
        static string WindowId(IntPtr h) { Guid g = typeof(IStore).GUID; IStore s; if (SHGetPropertyStoreForWindow(h, ref g, out s) != 0) return null; try { Key k = new Key { G = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), Id = 5 }; Var v; if (s.Get(ref k, out v) != 0) return null; string r = v.T == 31 ? Marshal.PtrToStringUni(v.P) : null; PropVariantClear(ref v); return r; } finally { Marshal.ReleaseComObject(s); } }
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int n);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);

        public sealed class Open { public IntPtr H; public string Id, Exe; }
        /// The windows a taskbar would show, the one in front first.
        public static List<Open> Windows()
        {
            List<Open> l = new List<Open>(); int me = Process.GetCurrentProcess().Id; Win.EnumWindows((h, x) =>
            {
                int ex = MacSys.GetWindowLong(h, -20), cl; if (!IsWindowVisible(h) || (ex & 0x80) != 0 || (ex & 0x08000000) != 0 && (ex & 0x40000) == 0 || (MacSys.GetWindow(h, 4) != IntPtr.Zero && (ex & 0x40000) == 0) || MacSys.Title(h).Length == 0) return true; if (DwmGetWindowAttribute(h, 14, out cl, 4) == 0 && cl != 0) return true; int p; Win.GetWindowThreadProcessId(h, out p); if (p == me) return true; Win.RECT r; Win.GetWindowRect(h, out r); if (r.R - r.L < 20 || r.L < -20000 && !MacSys.IsIconic(h)) return true; l.Add(new Open { H = h, Id = WindowId(h), Exe = MacSys.File_(h) }); return true;
            }, IntPtr.Zero); return l;
        }

        // ---- the bin

        [StructLayout(LayoutKind.Sequential)] struct Bin { public int Size; public long Bytes, Items; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHQueryRecycleBin(string r, ref Bin b);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHEmptyRecycleBin(IntPtr h, string r, int f);
        public static long InBin { get { Bin b = new Bin { Size = Marshal.SizeOf(typeof(Bin)) }; return SHQueryRecycleBin(null, ref b) == 0 ? b.Items : 0; } }
        public static void EmptyBin() { SHEmptyRecycleBin(IntPtr.Zero, null, 0); } // Windows asks first

        // ---- files, from Windows' own index

        public static List<string> Files(string words, int max)
        {
            List<string> l = new List<string>(); string[] w = words.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(x => new string(x.Where(c => char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == '.').ToArray())).Where(x => x.Length > 0).ToArray(); if (w.Length == 0) return l;
            using (var c = new System.Data.OleDb.OleDbConnection("Provider=Search.CollatorDSO;Extended Properties='Application=Windows';")) { c.Open(); using (var q = new System.Data.OleDb.OleDbCommand("SELECT TOP " + max + " System.ItemPathDisplay FROM SystemIndex WHERE SCOPE='file:' AND " + string.Join(" AND ", w.Select(x => "System.FileName LIKE '%" + x.Replace("_", "[_]") + "%'")) + " ORDER BY System.DateModified DESC", c)) { q.CommandTimeout = 4; using (var r = q.ExecuteReader()) while (r.Read()) { string p = r[0] as string; if (!string.IsNullOrEmpty(p)) l.Add(p); } } } return l;
        }

        // ---- Windows' taskbar

        [StructLayout(LayoutKind.Sequential)] struct Bar { public int Size; public IntPtr H; public int Msg, Edge; public Win.RECT R; public IntPtr L; }
        [DllImport("shell32.dll")] static extern IntPtr SHAppBarMessage(int m, ref Bar b);
        static string Owed { get { return Path.Combine(App.DataDir(), "taskbar.owed"); } }
        static IntPtr Tray() { IntPtr h = IntPtr.Zero; while ((h = Win.FindWindowEx(IntPtr.Zero, h, "Shell_TrayWnd", null)) != IntPtr.Zero) { int p; Win.GetWindowThreadProcessId(h, out p); try { using (Process q = Process.GetProcessById(p)) if (q.ProcessName.Equals("explorer", StringComparison.OrdinalIgnoreCase)) return h; } catch (Exception) { } } return IntPtr.Zero; }
        /// rustyfiles' Dock is on: it has a taskbar window of its own. Two Docks would stand on each other.
        public static bool OtherDock { get { IntPtr h = IntPtr.Zero; while ((h = Win.FindWindowEx(IntPtr.Zero, h, "Shell_TrayWnd", null)) != IntPtr.Zero) { int p; Win.GetWindowThreadProcessId(h, out p); try { using (Process q = Process.GetProcessById(p)) if (q.ProcessName.Equals("rustyfiles", StringComparison.OrdinalIgnoreCase)) return true; } catch (Exception) { } } return false; } }
        static int State() { Bar b = new Bar { Size = Marshal.SizeOf(typeof(Bar)) }; return (int)SHAppBarMessage(4, ref b); }
        static void State(IntPtr h, int s) { Bar b = new Bar { Size = Marshal.SizeOf(typeof(Bar)), H = h, L = (IntPtr)s }; SHAppBarMessage(10, ref b); }
        public static void HideTaskbar()
        {
            IntPtr h = Tray(); if (h == IntPtr.Zero) return; if (!File.Exists(Owed)) { Directory.CreateDirectory(App.DataDir()); File.WriteAllText(Owed, State().ToString()); Process.Start(new ProcessStartInfo(App.Exe, "--watch " + Process.GetCurrentProcess().Id) { UseShellExecute = false, CreateNoWindow = true }); }
            if ((State() & 1) == 0) State(h, State() | 1); if (IsWindowVisible(h)) MacSys.ShowWindow(h, 0);
        }
        public static void ShowTaskbar() { if (!File.Exists(Owed)) return; int s; if (!int.TryParse(File.ReadAllText(Owed), out s)) s = 0; IntPtr h = Tray(); if (h != IntPtr.Zero) { State(h, s); if (!OtherDock) MacSys.ShowWindow(h, 5); } File.Delete(Owed); }
        /// A second, small process: should the first one ever end without putting the taskbar back, this one does.
        public static int Watch(int pid) { try { using (Process p = Process.GetProcessById(pid)) p.WaitForExit(); } catch (ArgumentException) { } System.Threading.Thread.Sleep(400); ShowTaskbar(); return 0; }
    }
}
