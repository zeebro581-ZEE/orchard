// What a scene can be made of besides a photo: silk folds, glowing panels, colour emoji. And what the widgets tell: prayer times, clocks.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace Scenery
{
    public static class Art
    {
        static float S(float a, float b, float x) { x = Math.Max(0, Math.Min(1, (x - a) / (b - a))); return x * x * (3 - 2 * x); }

        /// Folds of cloth lit from above. The lower ones stand in front of the clock (mask). The light follows the hour.
        public static Pix Silk(int w, int h, Color a, Color b, int seed, DateTime now, float[] mask)
        {
            Pix p = new Pix(w, h); Random r = new Random(seed); float day = .82f + .30f * (float)Math.Sin(Math.PI * Math.Max(0, Math.Min(1, (now.TimeOfDay.TotalHours - 5) / 14))); const int N = 6;
            float[] y0 = { .10f, .22f, .44f, .50f, .66f, .84f }, tilt = { -.55f, -.30f, .10f, -.16f, -.42f, .22f }, amp = new float[N], ph = new float[N], fq = new float[N];
            for (int i = 0; i < N; i++) { amp[i] = .05f + .06f * (float)r.NextDouble(); ph[i] = (float)(r.NextDouble() * 6.28); fq[i] = 1.1f + 1.1f * (float)r.NextDouble(); }
            float[] A = { a.B, a.G, a.R }, B = { b.B, b.G, b.R };
            Par.For(0, w, x =>
            {
                float u = (x + .5f) / w; float[] c = new float[N], k = new float[N];
                for (int i = 0; i < N; i++) { c[i] = y0[i] + tilt[i] * (u - .5f) + amp[i] * (float)Math.Sin(ph[i] + u * fq[i] * 3.1416f); float d = tilt[i] + amp[i] * fq[i] * 3.1416f * (float)Math.Cos(ph[i] + u * fq[i] * 3.1416f); k[i] = 1 / (float)Math.Sqrt(1 + d * d * (h * (float)h) / (w * (float)w)); }
                for (int y = 0; y < h; y++)
                {
                    float v = (y + .5f) / h, lum = .16f + .10f * (1 - v), edge = 0, over = 0;
                    for (int i = 0; i < N; i++)
                    {
                        float d = (v - c[i]) * k[i]; float on = S(-.6f / h, .6f / h, d); if (on <= 0) { lum *= 1 - .55f * (float)Math.Exp(d / .035f) * (i == N - 1 ? 1 : .8f); continue; }
                        float sheen = (float)Math.Exp(-d / (.16f + .05f * i % .1f)) * (.34f + .5f * S(0, 1, i % 2 == 0 ? u : 1 - u)), q = .07f + sheen * .62f; lum = lum + (q - lum) * on; float ln = (float)Math.Exp(-d * h / Math.Max(1.2f, h / 900f)); edge = edge * (1 - on) + ln * .55f * on; if (i >= 2) over = Math.Max(over, on);
                    }
                    lum = Math.Min(1.1f, lum * day * 1.25f); int o = (y * w + x) * 4; float mix = S(.1f, .95f, v * .7f + u * .3f);
                    for (int n = 0; n < 3; n++) { float t = A[n] + (B[n] - A[n]) * mix, z = t * lum + (255 - t) * edge * .5f * day; p.B[o + n] = (byte)Math.Max(0, Math.Min(255, z)); } p.B[o + 3] = 255; if (mask != null) mask[y * w + x] = over;
                }
            });
            return p;
        }

        /// Panels with glowing rims, the front one before the clock.
        public static Pix Glow(int w, int h, Color a, Color b, float[] mask)
        {
            Pix p = new Pix(w, h); float[] A = { a.B, a.G, a.R }, B = { b.B, b.G, b.R }, cy = { -.10f, .20f, .46f, .92f, 1.24f }, hh = { .24f, .20f, .22f, .40f, .34f }, cx = { .30f, .66f, .36f, .5f, .30f }, hw = { .34f, .38f, .42f, .60f, .34f }; float asp = (float)w / h;
            Par.For(0, h, y =>
            {
                for (int x = 0; x < w; x++)
                {
                    float u = (x + .5f) / w, v = (y + .5f) / h, lum = .22f, line = 0, front = 0;
                    for (int i = 0; i < 5; i++)
                    {
                        float r = .13f, qx = (Math.Abs(u - cx[i]) - hw[i]) * asp + r, qy = Math.Abs(v - cy[i]) - hh[i] + r, mx = Math.Max(qx, 0), my = Math.Max(qy, 0), d = (float)Math.Sqrt(mx * mx + my * my) + Math.Min(Math.Max(qx, qy), 0) - r;
                        float on = S(.6f / h, -.6f / h, d); lum = lum + (.17f + .16f * S(.3f, -.2f, v - cy[i]) - lum) * on; line *= 1 - on * .9f; float g = Math.Abs(d) * h; line += (float)Math.Exp(-g / Math.Max(1.3f, h / 800f)) * .8f + (float)Math.Exp(-g / (h * .022f)) * .24f; if (i >= 3) front = Math.Max(front, on);
                    }
                    int o = (y * w + x) * 4; for (int n = 0; n < 3; n++) { float t = B[n] + (A[n] - B[n]) * lum * 2, z = t * (.45f + lum) + (255 * .35f + A[n] * .65f) * Math.Min(1.2f, line) * .8f; p.B[o + n] = (byte)Math.Max(0, Math.Min(255, z)); } p.B[o + 3] = 255; if (mask != null) mask[y * w + x] = front;
                }
            });
            return p;
        }

        // ---- colour emoji: Windows keeps them as layers of plain shapes in Segoe UI Emoji; neither GDI+ nor WPF puts the colours in

        static byte[] font; static System.Windows.Media.GlyphTypeface face; static int colr, cpal; static readonly object gate = new object();
        static int U16(int o) { return font[o] << 8 | font[o + 1]; }
        static int U32(int o) { return font[o] << 24 | font[o + 1] << 16 | font[o + 2] << 8 | font[o + 3]; }

        public static Bitmap Emoji(string text, int n)
        {
            lock (gate)
            {
                string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "seguiemj.ttf");
                if (font == null) { font = File.ReadAllBytes(file); for (int i = 0, t = U16(4); i < t; i++) { string tag = System.Text.Encoding.ASCII.GetString(font, 12 + i * 16, 4); if (tag == "COLR") colr = U32(12 + i * 16 + 8); if (tag == "CPAL") cpal = U32(12 + i * 16 + 8); } }
                face = new System.Windows.Media.GlyphTypeface(new Uri(file)); int cp = char.ConvertToUtf32(text, 0); ushort g; Bitmap b = new Bitmap(n, n); if (!face.CharacterToGlyphMap.TryGetValue(cp, out g)) return b;
                List<KeyValuePair<ushort, Color>> ly = new List<KeyValuePair<ushort, Color>>(); int lo = 0, hi = U16(colr + 2) - 1, bases = colr + U32(colr + 4), layers = colr + U32(colr + 8), pal = cpal + U32(cpal + 8) + U16(cpal + 12) * 4;
                while (lo <= hi) { int m = (lo + hi) / 2, at = bases + m * 6, q = U16(at); if (q == g) { for (int i = 0; i < U16(at + 4); i++) { int l = layers + (U16(at + 2) + i) * 4, c = U16(l + 2), o = pal + c * 4; ly.Add(new KeyValuePair<ushort, Color>((ushort)U16(l), c == 0xFFFF ? Color.Black : Color.FromArgb(font[o + 3], font[o + 2], font[o + 1], font[o]))); } break; } if (q < g) lo = m + 1; else hi = m - 1; }
                if (ly.Count == 0) ly.Add(new KeyValuePair<ushort, Color>(g, Color.White));
                List<GraphicsPath> ps = ly.Select(l => Path_(face.GetGlyphOutline(l.Key, 100, 100))).ToList(); RectangleF r = RectangleF.Empty; foreach (GraphicsPath p in ps) if (p.PointCount > 0) r = r.IsEmpty ? p.GetBounds() : RectangleF.Union(r, p.GetBounds());
                if (!r.IsEmpty) using (Graphics d = Graphics.FromImage(b)) { d.SmoothingMode = SmoothingMode.AntiAlias; d.PixelOffsetMode = PixelOffsetMode.HighQuality; float k = (n - 2) / Math.Max(r.Width, r.Height); d.TranslateTransform(n / 2f, n / 2f); d.ScaleTransform(k, k); d.TranslateTransform(-r.X - r.Width / 2, -r.Y - r.Height / 2); for (int i = 0; i < ps.Count; i++) using (SolidBrush q = new SolidBrush(ly[i].Value)) if (ps[i].PointCount > 0) d.FillPath(q, ps[i]); }
                foreach (GraphicsPath p in ps) p.Dispose(); return b;
            }
        }
        static GraphicsPath Path_(System.Windows.Media.Geometry g)
        {
            GraphicsPath p = new GraphicsPath(FillMode.Winding);
            foreach (System.Windows.Media.PathFigure f in g.GetFlattenedPathGeometry(.05, System.Windows.Media.ToleranceType.Absolute).Figures)
            {
                List<PointF> q = new List<PointF> { new PointF((float)f.StartPoint.X, (float)f.StartPoint.Y) };
                foreach (System.Windows.Media.PathSegment s in f.Segments) { System.Windows.Media.PolyLineSegment l = s as System.Windows.Media.PolyLineSegment; if (l != null) q.AddRange(l.Points.Select(z => new PointF((float)z.X, (float)z.Y))); else { System.Windows.Media.LineSegment e = s as System.Windows.Media.LineSegment; if (e != null) q.Add(new PointF((float)e.Point.X, (float)e.Point.Y)); } }
                if (q.Count > 2) p.AddPolygon(q.ToArray());
            }
            return p;
        }
        public static List<string> Each(string t) { List<string> l = new List<string>(); System.Globalization.TextElementEnumerator e = System.Globalization.StringInfo.GetTextElementEnumerator(t ?? ""); while (e.MoveNext()) if (e.GetTextElement().Trim().Length > 0) l.Add(e.GetTextElement()); return l; }
        public static void Emojis(Graphics g, string text, int w, int h)
        {
            List<string> e = Each(text); if (e.Count == 0) return; int n = Math.Max(8, h / 6); Bitmap[] b = e.Select(x => Emoji(x, n * 3 / 4)).ToArray();
            for (int y = 0; y * n < h + n; y++) for (int x = -1; x * n < w + n; x++) g.DrawImage(b[((x + y * 2 + 64) % b.Length)], x * n + (y & 1) * n / 2f + n * .13f, y * n + n * .1f, n * .74f, n * .74f); foreach (Bitmap q in b) q.Dispose();
        }
    }

    /// Places the widgets know: for prayer times and the second clock. Nothing is looked up online and the computer's own place is not read.
    public sealed class City
    {
        public string Name, Code, Zone; public double Lat, Lon, Fajr, Isha; public int IshaMin;
        City(string n, string c, double la, double lo, string z, double f, double i, int m = 0) { Name = n; Code = c; Lat = la; Lon = lo; Zone = z; Fajr = f; Isha = i; IshaMin = m; }
        public static readonly City[] All = {
            new City("Dubai", "DXB", 25.20, 55.27, "Arabian Standard Time", 18.2, 18.2), new City("Abu Dhabi", "AUH", 24.45, 54.38, "Arabian Standard Time", 18.2, 18.2), new City("Sharjah", "SHJ", 25.35, 55.42, "Arabian Standard Time", 18.2, 18.2),
            new City("Ajman", "AJM", 25.41, 55.51, "Arabian Standard Time", 18.2, 18.2), new City("Umm Al Quwain", "UAQ", 25.56, 55.55, "Arabian Standard Time", 18.2, 18.2), new City("Ras Al Khaimah", "RKT", 25.79, 55.94, "Arabian Standard Time", 18.2, 18.2), new City("Fujairah", "FJR", 25.12, 56.33, "Arabian Standard Time", 18.2, 18.2), new City("Al Ain", "AAN", 24.21, 55.74, "Arabian Standard Time", 18.2, 18.2),
            new City("Salalah", "SLL", 17.02, 54.09, "Arabian Standard Time", 18, 18), new City("Muscat", "MCT", 23.59, 58.41, "Arabian Standard Time", 18, 18), new City("Makkah", "JED", 21.42, 39.83, "Arab Standard Time", 18.5, 0, 90), new City("Doha", "DOH", 25.29, 51.53, "Arab Standard Time", 18, 0, 90), new City("Kuwait", "KWI", 29.38, 47.99, "Arab Standard Time", 18, 17.5),
            new City("Mumbai", "MUM", 19.08, 72.88, "India Standard Time", 18, 18), new City("Kochi", "COK", 9.93, 76.27, "India Standard Time", 18, 18), new City("Delhi", "DEL", 28.61, 77.21, "India Standard Time", 18, 18), new City("Karachi", "KHI", 24.86, 67.01, "Pakistan Standard Time", 18, 18), new City("London", "LON", 51.51, -.13, "GMT Standard Time", 18, 17), new City("New York", "NYC", 40.71, -74.01, "Eastern Standard Time", 15, 15) };
        public static City Get(string n, string or) { if (n == "Here") { if (Here != null) return Here; n = or; } return All.FirstOrDefault(c => c.Name == n) ?? All.First(c => c.Name == or); }
        public TimeZoneInfo Tz { get { try { return TimeZoneInfo.FindSystemTimeZoneById(Zone); } catch (Exception) { return TimeZoneInfo.Local; } } }

        /// Where the user is, when Windows told: the sums of the nearest city here, at the place itself.
        public static City Here; public static int[] Tune = new int[5];
        public static City At(double la, double lo)
        {
            Func<City, double> far = c => Math.Sqrt(Math.Pow((c.Lat - la) * 111, 2) + Math.Pow((c.Lon - lo) * 111 * Math.Cos(Rad(la)), 2)); City n = All.OrderBy(far).First(); double d = far(n); bool known = d < 700;
            return new City(d < 30 ? n.Name : "My Location", n.Code, la, lo, TimeZoneInfo.Local.Id, known ? n.Fajr : 18, known ? n.Isha : 17, known ? n.IshaMin : 0);
        }
        bool Emirates { get { return Fajr == 18.2; } }

        static double Rad(double d) { return d * Math.PI / 180; }
        static void Sun(double jd, out double dec, out double eq)
        {
            double g = Rad((357.529 + .98560028 * jd) % 360), q = (280.459 + .98564736 * jd) % 360, L = Rad((q + 1.915 * Math.Sin(g) + .020 * Math.Sin(2 * g)) % 360), e = Rad(23.439 - .00000036 * jd); dec = Math.Asin(Math.Sin(e) * Math.Sin(L)); eq = q / 15 - Math.Atan2(Math.Cos(e) * Math.Sin(L), Math.Cos(L)) * 12 / Math.PI; while (eq > 12) eq -= 24; while (eq < -12) eq += 24;
        }
        /// Fajr, sunrise, noon, Asr, sunset, Isha in hours of the city's clock. Each is worked out with the sun as it stands at that very time, not at noon.
        double[] Hours(DateTime day)
        {
            double jd = (day.Date - new DateTime(2000, 1, 1, 12, 0, 0)).TotalDays, la = Rad(Lat), off = Tz.GetUtcOffset(DateTime.SpecifyKind(day.Date.AddHours(12), DateTimeKind.Unspecified)).TotalHours;
            Func<double, double, int, double> at = (a, t, side) => { double dec, eq; Sun(jd + t / 24, out dec, out eq); double noon0 = 12 - Lon / 15 - eq; if (side == 0) return noon0; if (double.IsNaN(a)) a = -Math.Atan(1 / (1 + Math.Tan(Math.Abs(la - dec)))) * 180 / Math.PI; return noon0 + side * Math.Acos((-Math.Sin(Rad(a)) - Math.Sin(dec) * Math.Sin(la)) / (Math.Cos(dec) * Math.Cos(la))) * 12 / Math.PI; };
            Func<double, double, int, double> find = (a, t, side) => { for (int i = 0; i < 4 && !double.IsNaN(t); i++) t = at(a, t, side); return t; };
            double n = find(0, 12 - Lon / 15, 0), up = find(.833, n - 6, -1), dn = find(.833, n + 6, 1), f = find(Fajr, n - 7, -1), s = find(double.NaN, n + 3, 1), night = 24 - (dn - up), x;
            if (IshaMin > 0) x = dn + (Zone == "Arab Standard Time" && Fajr == 18.5 && new System.Globalization.UmAlQuraCalendar().GetMonth(day) == 9 ? 120 : IshaMin) / 60.0; else x = find(Isha, n + 7.5, 1);
            if (double.IsNaN(f)) f = up - night * Fajr / 60; if (double.IsNaN(x)) x = dn + night * Isha / 60; // far north in summer, where it never gets dark
            return new[] { f + off, up + off, n + off, s + off, dn + off, x + off };
        }
        static DateTime Clock(DateTime day, double h, int more) { return double.IsNaN(h) ? day.Date : day.Date.AddMinutes(Math.Floor(h * 60 + .5) + more); }
        /// Sunrise as calendars print it, and the sun's own rise and set.
        public DateTime Sunrise(DateTime day) { return Clock(day, Hours(day)[1], Emirates ? -3 : 0); }
        public DateTime[] RiseSet(DateTime day) { double[] h = Hours(day); return new[] { Clock(day, h[1], 0), Clock(day, h[4], 0) }; }
        /// Fajr, noon prayer, Asr (shadow as long as the thing), Maghrib, Isha of a day, in the city's own time.
        public DateTime[] Prayers(DateTime day)
        {
            double[] h = Hours(day); int gulf = Zone == "Arabian Standard Time" ? 3 : 0, asr = Emirates ? 3 : 0; // the margins that the calendars there keep
            return new[] { Clock(day, h[0], Tune[0]), Clock(day, h[2], gulf + Tune[1]), Clock(day, h[3], asr + Tune[2]), Clock(day, h[4], gulf + Tune[3]), Clock(day, h[5], Tune[4]) };
        }
    }

    /// Finds the subject of a photo with the ISNet model in `model`, through ONNX Runtime's C interface. Runs as a process of its own (--cut),
    /// so that the gigabyte it needs for two seconds is given back. Nothing leaves the computer.
    static class Subject
    {
        public static string Model { get { return Path.Combine(Path.GetDirectoryName(App.Exe), "model", "subject.onnx"); } }
        public static bool Here { get { return File.Exists(Model) && File.Exists(Path.Combine(Path.GetDirectoryName(App.Exe), "onnxruntime.dll")); } }
        [DllImport("onnxruntime.dll")] static extern IntPtr OrtGetApiBase();
        delegate IntPtr GetApi(uint v); delegate IntPtr F1(int lvl, byte[] id, out IntPtr env); delegate IntPtr F2(out IntPtr o); delegate IntPtr F3(IntPtr o, int n); delegate IntPtr F4(IntPtr env, [MarshalAs(UnmanagedType.LPWStr)] string path, IntPtr o, out IntPtr s); delegate IntPtr F5(int a, int b, out IntPtr m);
        delegate IntPtr F6(IntPtr m, IntPtr data, UIntPtr len, long[] shape, UIntPtr n, int type, out IntPtr v); delegate IntPtr F7(IntPtr s, IntPtr ro, IntPtr[] inNames, IntPtr[] ins, UIntPtr ni, IntPtr[] outNames, UIntPtr no, IntPtr[] outs); delegate IntPtr F8(IntPtr v, out IntPtr p); delegate IntPtr F9(IntPtr st);
        static IntPtr api; static T Fn<T>(int i) { return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(api, i * IntPtr.Size), typeof(T)); }
        static void Ok(IntPtr st) { if (st != IntPtr.Zero) throw new InvalidOperationException(Marshal.PtrToStringAnsi(Fn<F9>(2)(st))); }

        public static void Cut(string photo, string to)
        {
            const int N = 1024; float[] x = new float[3 * N * N];
            using (Bitmap b = new Bitmap(photo))
            {
                Pix p = Pix.Draw(N, N, g => { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(b, 0, 0, N, N); }); for (int i = 0; i < N * N; i++) for (int c = 0; c < 3; c++) x[c * N * N + i] = p.B[i * 4 + 2 - c] / 255f - .5f;
                IntPtr bas = OrtGetApiBase(); api = ((GetApi)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(bas), typeof(GetApi)))(22); if (api == IntPtr.Zero) throw new InvalidOperationException("onnxruntime.dll is too old");
                IntPtr env, so, s, mem, v, o; Ok(Fn<F1>(3)(3, new byte[] { 115, 0 }, out env)); Ok(Fn<F2>(10)(out so)); Ok(Fn<F3>(24)(so, Math.Max(1, Environment.ProcessorCount / 2))); Ok(Fn<F4>(7)(env, Model, so, out s)); Ok(Fn<F5>(69)(0, 0, out mem));
                GCHandle h = GCHandle.Alloc(x, GCHandleType.Pinned); Ok(Fn<F6>(49)(mem, h.AddrOfPinnedObject(), (UIntPtr)(x.Length * 4), new long[] { 1, 3, N, N }, (UIntPtr)4, 1, out v)); IntPtr[] outs = { IntPtr.Zero };
                Ok(Fn<F7>(9)(s, IntPtr.Zero, new[] { Marshal.StringToHGlobalAnsi("input_image") }, new[] { v }, (UIntPtr)1, new[] { Marshal.StringToHGlobalAnsi("output_image") }, (UIntPtr)1, outs)); Ok(Fn<F8>(51)(outs[0], out o)); float[] m = new float[N * N]; Marshal.Copy(o, m, 0, m.Length); h.Free();
                float lo = m.Min(), hi = m.Max(); if (hi - lo < .2f || hi < .5f) throw new InvalidDataException("no subject"); for (int i = 0; i < m.Length; i++) m[i] = (m[i] - lo) / (hi - lo);
                double k = Math.Min(1, 2000.0 / Math.Max(b.Width, b.Height)); int w = (int)(b.Width * k), t = (int)(b.Height * k); Pix q = new Pix(N, N); for (int i = 0; i < m.Length; i++) { q.B[i * 4] = q.B[i * 4 + 1] = q.B[i * 4 + 2] = (byte)(Math.Max(0, Math.Min(1, (m[i] - .5f) * 1.25f + .5f)) * 255); q.B[i * 4 + 3] = 255; }
                using (Bitmap a = q.ToBitmap()) using (Bitmap r = Pix.Draw(w, t, g => { g.InterpolationMode = InterpolationMode.HighQualityBicubic; using (System.Drawing.Imaging.ImageAttributes ia = new System.Drawing.Imaging.ImageAttributes()) { ia.SetWrapMode(WrapMode.TileFlipXY); g.DrawImage(a, new Rectangle(0, 0, w, t), 0, 0, N, N, GraphicsUnit.Pixel, ia); } }).ToBitmap()) r.Save(to, System.Drawing.Imaging.ImageFormat.Png);
            }
        }
    }
}
