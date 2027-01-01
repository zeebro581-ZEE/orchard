// The window behind the desktop icons, and the long press on the desktop.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace Scenery
{
    static class Win
    {
        public delegate bool EnumProc(IntPtr h, IntPtr l);
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] public struct RID { public ushort Page, Usage; public int Flags; public IntPtr Target; }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
        [DllImport("user32.dll")] public static extern IntPtr SendMessageTimeout(IntPtr h, int m, IntPtr w, IntPtr l, int f, int ms, out IntPtr r);
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
        [DllImport("user32.dll")] public static extern IntPtr SetParent(IntPtr h, IntPtr p);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, int f);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int t, int f);
        [DllImport("user32.dll")] public static extern bool SetLayeredWindowAttributes(IntPtr h, int k, byte a, int f);
        [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT p);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int k);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] public static extern int GetWindowThreadProcessId(IntPtr h, out int p);
        [DllImport("user32.dll")] public static extern bool RegisterRawInputDevices(RID[] d, int n, int size);
        [DllImport("user32.dll")] public static extern int GetRawInputData(IntPtr h, int c, byte[] d, ref int n, int head);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, int m, int k);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("user32.dll")] public static extern int RegisterWindowMessage(string s);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        public static string Class(IntPtr h) { StringBuilder s = new StringBuilder(128); GetClassName(h, s, 128); return s.ToString(); }

        /// The window the wallpaper is drawn in. Windows makes it when asked with 0x052C, as every live wallpaper program does.
        public static IntPtr Worker()
        {
            IntPtr prog = FindWindow("Progman", null), x, w; if (prog == IntPtr.Zero) return IntPtr.Zero;
            w = FindWindowEx(prog, IntPtr.Zero, "WorkerW", null); if (w != IntPtr.Zero) return w; // Windows 11 24H2 and later
            SendMessageTimeout(prog, 0x052C, (IntPtr)0xD, (IntPtr)1, 0, 1000, out x);
            w = FindWindowEx(prog, IntPtr.Zero, "WorkerW", null); if (w != IntPtr.Zero) return w;
            EnumWindows((h, l) => { if (FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero) { IntPtr n = FindWindowEx(IntPtr.Zero, h, "WorkerW", null); if (n != IntPtr.Zero) w = n; } return true; }, IntPtr.Zero);
            return w;
        }
    }

    /// One per monitor: a child of the wallpaper's window that shows a picture. It never takes the focus or a click.
    sealed class Layer : NativeWindow, IDisposable
    {
        Bitmap pic; public readonly Rectangle Area; public IntPtr Parent;
        public Layer(Rectangle area, IntPtr parent)
        {
            Area = area; Parent = parent; Win.RECT r; Win.GetWindowRect(parent, out r);
            // layered: the desktop's own window has no picture of its own to draw children into
            CreateHandle(new CreateParams { Caption = "Scenery", X = area.X - r.L, Y = area.Y - r.T, Width = area.Width, Height = area.Height, Parent = parent, Style = 0x40000000 | 0x04000000, ExStyle = 0x80000 | 0x8000000 | 0x20 });
            Win.SetLayeredWindowAttributes(Handle, 0, 255, 2);
        }
        public Bitmap Picture { get { return pic; } }
        public void Show(Bitmap b)
        {
            Bitmap old = pic; pic = b; if (old != null) old.Dispose();
            using (Graphics g = Graphics.FromHwnd(Handle)) Paint(g);
            Win.SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x1 | 0x2 | 0x10 | 0x40); // shown, in front of Windows' own picture
            using (Graphics g = Graphics.FromHwnd(Handle)) Paint(g);
        }
        void Paint(Graphics g) { if (pic == null) return; g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy; g.DrawImage(pic, new Rectangle(0, 0, Area.Width, Area.Height), 0, 0, pic.Width, pic.Height, GraphicsUnit.Pixel); }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x14) { m.Result = (IntPtr)1; return; }
            if (m.Msg == 0x84) { m.Result = (IntPtr)(-1); return; }
            base.WndProc(ref m);
            if (m.Msg == 0xF && pic != null) using (Graphics g = Graphics.FromHwnd(Handle)) Paint(g);
        }
        public void Dispose() { if (Win.IsWindow(Handle)) DestroyHandle(); if (pic != null) pic.Dispose(); pic = null; }
    }

    /// Hears the mouse through raw input (nothing sits between the mouse and Windows, unlike with a hook) and tells of a long press.
    sealed class Press : NativeWindow, IDisposable
    {
        readonly Timer t = new Timer { Interval = 550 }; Win.POINT at; readonly int created = Win.RegisterWindowMessage("TaskbarCreated");
        public Func<bool> Wanted; public Action Long, Hot, Shell, Now, Find; public readonly TouchPad Pad = new TouchPad(); public bool HotOk;
        public Press()
        {
            CreateHandle(new CreateParams { Caption = "Scenery input", Style = unchecked((int)0x80000000), ExStyle = 0x80 });
            foreach (Win.RID d in new[] { new Win.RID { Page = 1, Usage = 2, Flags = 0x100, Target = Handle }, new Win.RID { Page = 13, Usage = 5, Flags = 0x100, Target = Handle } }) Win.RegisterRawInputDevices(new[] { d }, 1, Marshal.SizeOf(typeof(Win.RID))); // the mouse, and the touchpad
            HotOk = Win.RegisterHotKey(Handle, 1, 0x4000 | 2 | 1, (int)Keys.W); // Ctrl+Alt+W
            Win.RegisterHotKey(Handle, 2, 0x4000 | 2 | 1, (int)Keys.L); Win.RegisterHotKey(Handle, 3, 0x4000 | 1, (int)Keys.Space); // Alt+Space, where the Mac has its own; fails quietly when rustyfiles holds it
            t.Tick += (o, e) => { t.Stop(); Win.POINT p; Win.GetCursorPos(out p); if (Near(p) && (Win.GetAsyncKeyState(SystemInformation.MouseButtonsSwapped ? 2 : 1) & 0x8000) != 0 && Wanted()) Long(); };
        }
        bool Near(Win.POINT p) { return Math.Abs(p.X - at.X) < 9 && Math.Abs(p.Y - at.Y) < 9; }

        /// The desktop: Explorer's, or the one rustyfiles draws over it (a window of its own as large as the monitor, not in front of others).
        public static bool IsDesktop(Win.POINT p)
        {
            IntPtr h = Win.GetAncestor(Win.WindowFromPoint(p), 2); string c = Win.Class(h); if (c == "Progman" || c == "WorkerW") return true;
            int pid; Win.GetWindowThreadProcessId(h, out pid); string n; try { using (System.Diagnostics.Process q = System.Diagnostics.Process.GetProcessById(pid)) n = q.ProcessName; } catch (Exception) { return false; }
            if (!n.Equals("rustyfiles", StringComparison.OrdinalIgnoreCase)) return false;
            StringBuilder s = new StringBuilder(8); Win.RECT r; Win.GetWindowRect(h, out r); Rectangle m = Screen.FromPoint(new Point(p.X, p.Y)).Bounds;
            return GetWindowText(h, s, 8) == 0 && r.L == m.Left && r.T == m.Top && Math.Abs(r.R - m.Right) < 2 && Math.Abs(r.B - m.Bottom) < 2;
        }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0xFF)
            {
                int head = 8 + 2 * IntPtr.Size, n = 0; Win.GetRawInputData(m.LParam, 0x10000003, null, ref n, head); byte[] b = new byte[Math.Max(64, n)];
                if (n > 0 && Win.GetRawInputData(m.LParam, 0x10000003, b, ref n, head) > 0 && BitConverter.ToInt32(b, 0) == 2) Pad.Input(b, head);
                else if (n > 0)
                {
                    int f = BitConverter.ToUInt16(b, head + 4);
                    if ((f & 1) != 0) { Win.GetCursorPos(out at); t.Stop(); if (Wanted() && IsDesktop(at)) t.Start(); }
                    else if ((f & 2) != 0) t.Stop();
                    else if (t.Enabled) { Win.POINT p; Win.GetCursorPos(out p); if (!Near(p)) t.Stop(); }
                }
            }
            else if (m.Msg == 0x312) { if ((int)m.WParam == 2) Now(); else if ((int)m.WParam == 3) Find(); else Hot(); }
            else if (m.Msg == created) Shell();
            base.WndProc(ref m);
        }
        public void Dispose() { t.Dispose(); Win.UnregisterHotKey(Handle, 1); Win.UnregisterHotKey(Handle, 2); Win.UnregisterHotKey(Handle, 3); DestroyHandle(); }
    }
}
