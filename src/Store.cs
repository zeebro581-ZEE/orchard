// Scenes on disk, and the subject mask the user paints.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace Orchard
{
    public sealed class Saved
    {
        public List<Scene> Scenes { get; set; } public string Active { get; set; } public bool On { get; set; } public bool LongPress { get; set; } public bool Swipe { get; set; }
        public Saved() { Scenes = new List<Scene>(); On = true; LongPress = true; Swipe = true; }
    }

    public sealed class Store
    {
        public readonly string Dir; public Saved S = new Saved();
        string File1 { get { return Path.Combine(Dir, "scenes.json"); } }
        public string Path_(string n) { return Path.Combine(Dir, "pictures", n); }

        public Store(string dir)
        {
            Dir = dir; Directory.CreateDirectory(Path.Combine(dir, "pictures"));
            if (File.Exists(File1))
                try { S = new JavaScriptSerializer().Deserialize<Saved>(File.ReadAllText(File1)) ?? new Saved(); S.Scenes.RemoveAll(x => x == null || (x.Kind == "shuffle" && (x.Photos == null || x.Photos.Count == 0 || !x.Photos.All(f => File.Exists(Path_(f))))) || (x.Kind == "photo" && (x.Image == null || !File.Exists(Path_(x.Image))))); }
                catch (Exception) { File.Copy(File1, File1 + ".unreadable", true); S = new Saved(); }
            if (S.Scenes.Count == 0) First();
        }

        /// The first start: the wallpaper that is there now, and two to try.
        void First()
        {
            try
            {
                string now = Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop", "WallPaper", null) as string;
                if (!string.IsNullOrEmpty(now) && File.Exists(now)) S.Scenes.Add(new Scene { Image = Import(now) });
            }
            catch (Exception) { }
            S.Scenes.Add(new Scene { Kind = "silk", ColorA = "#5A5FD0", ColorB = "#3F5F9E", Seed = 7 });
            S.Scenes.Add(new Scene { Kind = "glow", ColorA = "#F08A9A", ColorB = "#3A1A20" });
            S.Active = S.Scenes[0].Id; Save();
        }

        public Scene Active { get { return S.Scenes.FirstOrDefault(x => x.Id == S.Active) ?? S.Scenes[0]; } }

        Task saving = Task.FromResult(0);
        /// Written beside the window's thread, one after the other: a disk or a virus scanner that takes its time must not stop an animation.
        public void Save()
        {
            Saved now = new Saved { Scenes = S.Scenes.Select(x => x.Copy()).ToList(), Active = S.Active, On = S.On, LongPress = S.LongPress, Swipe = S.Swipe };
            saving = saving.ContinueWith(x =>
            {
                string text = new JavaScriptSerializer().Serialize(now);
                string t = File1 + ".new"; for (int i = 0; ; i++) try { File.WriteAllText(t, text, new UTF8Encoding(false)); if (File.Exists(File1)) File.Replace(t, File1, null); else File.Move(t, File1); return; } catch (IOException) { if (i == 5) throw; System.Threading.Thread.Sleep(100); }
            });
        }
        /// Wait for what is still being written. False if it could not be.
        public bool Flush() { try { return saving.Wait(5000); } catch (AggregateException) { return false; } }

        /// A copy of the picture, turned the right way up and no larger than a 4K screen needs.
        public string Import(string file)
        {
            string n = Guid.NewGuid().ToString("N").Substring(0, 12) + ".jpg";
            using (Image i = Image.FromFile(file))
            {
                if (i.PropertyIdList.Contains(0x112)) { int o = i.GetPropertyItem(0x112).Value[0]; RotateFlipType[] t = { 0, 0, RotateFlipType.RotateNoneFlipX, RotateFlipType.Rotate180FlipNone, RotateFlipType.RotateNoneFlipY, RotateFlipType.Rotate90FlipX, RotateFlipType.Rotate90FlipNone, RotateFlipType.Rotate270FlipX, RotateFlipType.Rotate270FlipNone }; if (o > 1 && o < 9) i.RotateFlip(t[o]); }
                double k = Math.Min(1, 4096.0 / Math.Max(i.Width, i.Height));
                using (Bitmap b = new Bitmap(Math.Max(1, (int)(i.Width * k)), Math.Max(1, (int)(i.Height * k)), PixelFormat.Format24bppRgb))
                {
                    using (Graphics g = Graphics.FromImage(b)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(i, 0, 0, b.Width, b.Height); }
                    using (EncoderParameters p = new EncoderParameters(1)) { p.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 95L); b.Save(Path_(n), ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid), p); }
                }
            }
            return n;
        }

        /// Delete pictures no scene uses any more (only ever our own copies).
        public void Tidy()
        {
            HashSet<string> used = new HashSet<string>(S.Scenes.SelectMany(x => new[] { x.Image, x.Mask }.Concat(x.Photos ?? new List<string>()).Concat(x.Masks ?? new List<string>())).Where(x => x != null), StringComparer.OrdinalIgnoreCase);
            foreach (string f in Directory.GetFiles(Path.Combine(Dir, "pictures"))) if (!used.Contains(Path.GetFileName(f))) try { File.Delete(f); } catch (Exception) { }
        }
    }

    /// The wallpaper and its mask at one size, kept until something they are made of changes.
    public sealed class Painter
    {
        readonly Store store; readonly object gate = new object(); string photoName, baseKey, maskKey; Bitmap photo; Pix wall; float[] mask, art;
        public Painter(Store s) { store = s; }
        static string Num(double d) { return d.ToString("R", System.Globalization.CultureInfo.InvariantCulture); }

        /// What a shuffle shows now: the next picture every hour.
        public static Scene Now(Scene s)
        {
            if (s.Kind != "shuffle" || s.Photos.Count == 0) return s; Scene c = s.Copy(); int i = (int)((DateTime.Now - new DateTime(2020, 1, 1)).TotalHours % s.Photos.Count); c.Kind = "photo"; c.Image = s.Photos[i]; c.Mask = i < s.Masks.Count ? s.Masks[i] : null; return c;
        }

        public Pix Draw(Scene s, int w, int h, Renderer.Places at, bool plain = false)
        {
            s = Now(s);
            lock (gate)
            {
                string size = w + "x" + h + "|" + Num(s.Zoom) + "|" + Num(s.PanX) + "|" + Num(s.PanY);
                if (s.Kind == "photo" && photoName != s.Image) { if (photo != null) photo.Dispose(); photo = null; photo = new Bitmap(store.Path_(s.Image)); photoName = s.Image; }
                string k = s.Kind + s.Image + "|" + size + "|" + s.Filter + s.ColorA + s.ColorB + s.Blur + s.Seed + s.Emoji + (s.Kind == "silk" ? DateTime.Now.Hour : 0);
                if (k != baseKey) { wall = Renderer.Base(s, photo, w, h, out art); baseKey = k; }
                string m = s.Mask + "|" + size;
                if (m != maskKey)
                {
                    mask = null; maskKey = m;
                    if (s.Mask != null && s.Kind == "photo" && File.Exists(store.Path_(s.Mask)))
                        using (Bitmap b = new Bitmap(store.Path_(s.Mask)))
                        {
                            Pix p = Pix.Draw(w, h, g => { g.Clear(Color.Black); g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.DrawImage(b, Renderer.Cover(s, photo.Width, photo.Height, w, h)); });
                            mask = new float[w * h]; for (int i = 0; i < mask.Length; i++) mask[i] = p.B[i * 4] / 255f;
                        }
                }
                return Renderer.Compose(s, wall, art ?? mask, DateTime.Now, at, plain);
            }
        }
        public void Free() { lock (gate) { wall = null; mask = null; baseKey = maskKey = photoName = null; if (photo != null) photo.Dispose(); photo = null; } }
    }

    public static class Cut
    {
        /// A roughly painted mask drawn to the picture's own edges (guided filter, He et al.), at the picture's shape and at most 1400 wide.
        public static Bitmap Snap(Bitmap photo, float[] rough, int rw, int rh)
        {
            double k = Math.Min(1, 1400.0 / photo.Width); int w = Math.Max(8, (int)(photo.Width * k)), h = Math.Max(8, (int)(photo.Height * k));
            Pix c = Pix.Draw(w, h, g => { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(photo, 0, 0, w, h); });
            int n = w * h; float[] I = new float[n], p = new float[n];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int i = y * w + x; I[i] = (c.B[i * 4] * .11f + c.B[i * 4 + 1] * .59f + c.B[i * 4 + 2] * .3f) / 255f; p[i] = rough[Math.Min(rh - 1, y * rh / h) * rw + Math.Min(rw - 1, x * rw / w)]; }
            int r = Math.Max(3, w / 110); const float eps = .0008f;
            float[] mI = Mean(I, w, h, r), mp = Mean(p, w, h, r), Ip = Mean(Mul(I, p), w, h, r), II = Mean(Mul(I, I), w, h, r), a = new float[n], b = new float[n];
            for (int i = 0; i < n; i++) { a[i] = (Ip[i] - mI[i] * mp[i]) / (II[i] - mI[i] * mI[i] + eps); b[i] = mp[i] - a[i] * mI[i]; }
            a = Mean(a, w, h, r); b = Mean(b, w, h, r); Pix o = new Pix(w, h);
            for (int i = 0; i < n; i++) { float v = (a[i] * I[i] + b[i] - .5f) * 2.2f + .5f; byte q = (byte)(Math.Max(0, Math.Min(1, v)) * 255); o.B[i * 4] = o.B[i * 4 + 1] = o.B[i * 4 + 2] = q; o.B[i * 4 + 3] = 255; }
            return o.ToBitmap();
        }
        static float[] Mul(float[] a, float[] b) { float[] c = new float[a.Length]; for (int i = 0; i < c.Length; i++) c[i] = a[i] * b[i]; return c; }
        static float[] Mean(float[] a, int w, int h, int r)
        {
            float[] t = new float[a.Length], o = new float[a.Length];
            Par.For(0, h, y => { double s = 0; int n = 0, k = y * w; for (int x = 0; x < Math.Min(r, w); x++) { s += a[k + x]; n++; } for (int x = 0; x < w; x++) { if (x + r < w) { s += a[k + x + r]; n++; } if (x - r - 1 >= 0) { s -= a[k + x - r - 1]; n--; } t[k + x] = (float)(s / n); } });
            Par.For(0, w, x => { double s = 0; int n = 0; for (int y = 0; y < Math.Min(r, h); y++) { s += t[y * w + x]; n++; } for (int y = 0; y < h; y++) { if (y + r < h) { s += t[(y + r) * w + x]; n++; } if (y - r - 1 >= 0) { s -= t[(y - r - 1) * w + x]; n--; } o[y * w + x] = (float)(s / n); } });
            return o;
        }
    }
}
