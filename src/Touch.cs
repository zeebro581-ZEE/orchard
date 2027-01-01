// Two fingers pushed sideways over the desktop. Read from the touchpad itself through raw input, beside Windows: nothing is taken from it.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace Orchard
{
    sealed class TouchPad
    {
        [DllImport("user32.dll")] static extern int GetRawInputDeviceInfo(IntPtr h, int c, byte[] d, ref int n);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(byte[] pre, byte[] caps);
        [DllImport("hid.dll")] static extern int HidP_GetValueCaps(int type, byte[] caps, ref ushort n, byte[] pre);
        [DllImport("hid.dll")] static extern int HidP_GetUsageValue(int type, ushort page, ushort link, ushort usage, out int v, byte[] pre, byte[] report, int len);
        [DllImport("hid.dll")] static extern int HidP_GetUsages(int type, ushort page, ushort link, [Out] ushort[] list, ref int n, byte[] pre, byte[] report, int len);
        const int Good = 0x00110000;

        sealed class Dev { public byte[] Pre; public ushort[] Links; public int X0, X1, Y0, Y1; }
        readonly Dictionary<IntPtr, Dev> devs = new Dictionary<IntPtr, Dev>();
        /// -1: to the one before, 1: to the next (the fingers moved left, as on the phone).
        public Action<int> Swipe; public Func<bool> Wanted;

        public static string Describe(IntPtr h) { Dev d = Learn(h); return d == null ? null : d.Links.Length + " contacts, x " + d.X0 + ".." + d.X1 + ", y " + d.Y0 + ".." + d.Y1; }

        static Dev Learn(IntPtr h)
        {
            int n = 0; GetRawInputDeviceInfo(h, 0x20000005, null, ref n); if (n <= 0) return null; byte[] pre = new byte[n]; if (GetRawInputDeviceInfo(h, 0x20000005, pre, ref n) <= 0) return null;
            byte[] caps = new byte[64]; if (HidP_GetCaps(pre, caps) != Good) return null; ushort k = BitConverter.ToUInt16(caps, 48); byte[] v = new byte[72 * Math.Max(1, (int)k)]; if (k == 0 || HidP_GetValueCaps(0, v, ref k, pre) != Good) return null;
            Dev d = new Dev { Pre = pre }; List<ushort> links = new List<ushort>();
            for (int i = 0; i < k; i++)
            {
                int o = i * 72; ushort page = BitConverter.ToUInt16(v, o), link = BitConverter.ToUInt16(v, o + 6), use = BitConverter.ToUInt16(v, o + 56); int lo = BitConverter.ToInt32(v, o + 40), hi = BitConverter.ToInt32(v, o + 44);
                if (page == 1 && use == 0x30) { links.Add(link); d.X0 = lo; d.X1 = hi; } else if (page == 1 && use == 0x31) { d.Y0 = lo; d.Y1 = hi; }
            }
            d.Links = links.ToArray(); return d.Links.Length == 0 || d.X1 <= d.X0 || d.Y1 <= d.Y0 ? null : d;
        }

        /// One WM_INPUT of a HID device: header, size of a report, number of reports, the reports.
        public void Input(byte[] raw, int head)
        {
            IntPtr h = IntPtr.Size == 8 ? (IntPtr)BitConverter.ToInt64(raw, 8) : (IntPtr)BitConverter.ToInt32(raw, 8); Dev d; if (!devs.TryGetValue(h, out d)) devs[h] = d = Learn(h); if (d == null) return;
            int size = BitConverter.ToInt32(raw, head), count = BitConverter.ToInt32(raw, head + 4);
            for (int i = 0; i < count; i++)
            {
                byte[] r = new byte[size]; Buffer.BlockCopy(raw, head + 8 + i * size, r, 0, size); double sx = 0, sy = 0; int n = 0;
                foreach (ushort l in d.Links)
                {
                    ushort[] u = new ushort[8]; int c = 8; if (HidP_GetUsages(0, 0x0D, l, u, ref c, d.Pre, r, size) != Good || !u.Take(c).Contains((ushort)0x42)) continue; // this finger is not down
                    int x, y; if (HidP_GetUsageValue(0, 1, l, 0x30, out x, d.Pre, r, size) != Good || HidP_GetUsageValue(0, 1, l, 0x31, out y, d.Pre, r, size) != Good) continue; sx += (x - d.X0) / (double)(d.X1 - d.X0); sy += (y - d.Y0) / (double)(d.X1 - d.X0); n++;
                }
                Feed(n, n > 0 ? sx / n : 0, n > 0 ? sy / n : 0, Environment.TickCount);
            }
        }

        bool on, spent; double x0, y0; int t0;
        /// Fingers on the pad and their middle, in widths of the pad.
        public void Feed(int fingers, double x, double y, int now)
        {
            if (fingers != 2) { on = false; if (fingers == 0) spent = false; else if (fingers > 2) spent = true; return; } // three and four fingers are Windows' own
            if (!on) { on = true; x0 = x; y0 = y; t0 = now; return; }
            if (spent) return; double dx = x - x0, dy = Math.Abs(y - y0);
            if (now - t0 > 900 || dy > .12) { spent = true; return; }
            if (Math.Abs(dx) > .13 && Math.Abs(dx) > dy * 2.2) { spent = true; if (Wanted()) Swipe(dx < 0 ? 1 : -1); }
        }
    }

    /// Work shared among half the processors, so that what moves on the screen keeps the others.
    static class Par
    {
        static readonly System.Threading.Tasks.ParallelOptions half = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) };
        public static void For(int a, int b, Action<int> f) { if (b > a) System.Threading.Tasks.Parallel.For(a, b, half, f); }
    }
}
