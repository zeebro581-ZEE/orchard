// Draws a scene: wallpaper, date, the clock (liquid glass or solid, stretched the way iOS 26 does it) and the subject in front of it.
// All on the CPU and only when something changes, so a desktop at rest costs nothing.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace Scenery
{
    /// One wallpaper with its look. Plain data, saved as JSON.
    public sealed class Scene
    {
        public string Id { get; set; }
        public string Kind { get; set; }       // photo, shuffle, colour, emoji, silk, glow
        public string Image { get; set; }      // file name in the scene folder
        public string Mask { get; set; }       // subject mask, same folder
        public string ColorA { get; set; }
        public string ColorB { get; set; }
        public int Filter { get; set; }        // 0 natural, 1 black and white, 2 duotone, 3 colour wash
        public string Face { get; set; }
        public int Weight { get; set; }
        public double Stretch { get; set; }
        public double Size { get; set; }       // height of the digits, share of the screen's height
        public bool Glass { get; set; }
        public string Ink { get; set; }
        public bool Depth { get; set; }
        public bool Blur { get; set; }
        public double Zoom { get; set; }
        public double PanX { get; set; }       // -1..1
        public double PanY { get; set; }
        public List<string> Widgets { get; set; }
        public List<string> Photos { get; set; } // a shuffle's pictures, and their masks (same order, null where there is none)
        public List<string> Masks { get; set; }
        public string Emoji { get; set; }
        public int Seed { get; set; }
        public double Tone { get; set; }       // how strong the clock's colour is
        public string Digits { get; set; }     // latin, arabic
        public bool Hijri { get; set; }
        public string City { get; set; }
        public string City2 { get; set; }

        public Scene()
        {
            Id = Guid.NewGuid().ToString("N").Substring(0, 12); Kind = "photo"; ColorA = "#3A6EA5"; ColorB = "#0B1B3A"; Face = "sf"; Weight = 620; Tone = .72; Digits = "latin"; Hijri = true; City = "Dubai"; City2 = "Mumbai"; Photos = new List<string>(); Masks = new List<string>();
            Stretch = 2.77; Size = .1455; Glass = true; Ink = "auto"; Depth = true; Zoom = 1; Widgets = new List<string> { "prayer", "world", "battery" };
        }
        /// Only the main face has tall figures, as on the iPhone. Another face keeps the wish, for when the main one is chosen again.
        public static bool Stretches(Scene s) { return s.Face == "sf" && s.Digits != "arabic"; }
        public static double Tall(Scene s) { return Stretches(s) ? Math.Max(1, s.Stretch) : 1; }
        /// Tall figures are narrower than short ones of the same height, so the short ones are drawn smaller.
        public static double Cap(Scene s) { return !Stretches(s) && s.Stretch > 1.12 ? s.Size * .71 : s.Size; }
        public Scene Copy() { Scene s = (Scene)MemberwiseClone(); s.Widgets = new List<string>(Widgets); return s; }
    }

    /// Pixels, BGRA, not premultiplied; everything here is opaque.
    public sealed class Pix
    {
        public readonly int W, H; public readonly byte[] B;
        public Pix(int w, int h) { W = w; H = h; B = new byte[w * h * 4]; }
        public Pix(int w, int h, byte[] b) { W = w; H = h; B = b; }
        public Pix Copy() { return new Pix(W, H, (byte[])B.Clone()); }

        public static Pix Draw(int w, int h, Action<Graphics> draw)
        {
            using (Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(b)) { g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality; draw(g); }
                return From(b);
            }
        }
        public static Pix From(Bitmap b)
        {
            Pix p = new Pix(b.Width, b.Height);
            BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(d.Scan0, p.B, 0, p.B.Length); b.UnlockBits(d); return p;
        }
        public Bitmap ToBitmap()
        {
            Bitmap b = new Bitmap(W, H, PixelFormat.Format32bppArgb);
            BitmapData d = b.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(B, 0, d.Scan0, B.Length); b.UnlockBits(d); return b;
        }

        /// Three box blurs: close to a gaussian, and the radius costs nothing.
        public Pix Blurred(int r)
        {
            Pix a = Copy(); if (r < 1) return a;
            byte[] t = new byte[B.Length];
            for (int i = 0; i < 3; i++) { Box(a.B, t, W, H, r, 4, W * 4); Box(t, a.B, H, W, r, W * 4, 4); }
            return a;
        }
        static void Box(byte[] s, byte[] d, int n, int lines, int r, int step, int line)
        {
            Par.For(0, lines, y =>
            {
                for (int c = 0; c < 3; c++)
                {
                    int o = y * line + c, sum = s[o] * r, k = 2 * r + 1;
                    for (int i = 0; i < r; i++) sum += s[o + Math.Min(i, n - 1) * step];
                    for (int i = 0; i < n; i++)
                    {
                        sum += s[o + Math.Min(i + r, n - 1) * step]; d[o + i * step] = (byte)(sum / k);
                        sum -= s[o + Math.Max(i - r, 0) * step];
                    }
                }
                for (int i = 0; i < n; i++) d[y * line + i * step + 3] = 255;
            });
        }
    }

    public static class Faces
    {
        /// The add-on's own fonts, and the user's: whatever they put in the second folder is used before ours, and is never part of the add-on.
        public static string Folder, Own;
        static readonly Dictionary<string, FontFamily> got = new Dictionary<string, FontFamily>(); static readonly List<PrivateFontCollection> hold = new List<PrivateFontCollection>(); static Dictionary<string, string> own;
        public static readonly string[] Ids = { "sf", "rounded", "stencil", "serif", "slab", "rail" };

        static FontFamily Load(string file) { lock (got) { FontFamily f; if (got.TryGetValue(file, out f)) return f; PrivateFontCollection c = new PrivateFontCollection(); c.AddFontFile(file); hold.Add(c); return got[file] = c.Families[0]; } }

        /// The user's font with this name in it, or null.
        static FontFamily Mine(string name)
        {
            lock (got)
            {
                if (own == null) { own = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); if (Own != null && Directory.Exists(Own)) foreach (string f in Directory.GetFiles(Own)) if (f.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".otf", StringComparison.OrdinalIgnoreCase)) try { own[Load(f).Name.Replace(" ", "").TrimStart('.')] = f; } catch (Exception) { } }
                string hit = own.Keys.FirstOrDefault(k => k.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0); return hit == null ? null : Load(own[hit]);
            }
        }
        static int Step(int w) { return Math.Max(100, Math.Min(900, (int)Math.Round(w / 100.0) * 100)); }
        public static FontFamily Text(int weight) { return Load(Path.Combine(Folder, "text-" + Step(weight) + ".ttf")); }
        public static FontFamily Arabic(int weight) { return Load(Path.Combine(Folder, "arabic-" + Step(weight) + ".ttf")); }

        /// `even`: the font has one weight only; ours to make thicker or thinner.
        public static FontFamily Clock(string id, int weight, bool arabic, out bool even)
        {
            string n = id == "rounded" ? "SFRounded" : id == "stencil" ? "SFStencil" : id == "serif" ? "NewYork" : id == "slab" ? "Slab" : id == "rail" ? "SFRail" : "SFSoft"; FontFamily f = Mine(n); even = f != null; if (f != null) return f;
            return arabic ? Arabic(weight) : Load(Path.Combine(Folder, (id == "serif" || id == "slab" ? "serif-" : "clock-") + Step(weight) + ".ttf"));
        }
    }

    /// A shape as coverage (0..1) and distance to its edge, in a box of the screen.
    public sealed class Shape { public int X, Y, W, H; public float[] A, D; }

    public static class Renderer
    {
        public static Color Hex(string s) { try { return ColorTranslator.FromHtml(s); } catch (Exception) { return Color.White; } }
        static float Clamp(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
        static byte By(float v) { return (byte)(v < 0 ? 0 : v > 255 ? 255 : v + .5f); }

        // ---- wallpaper

        public static RectangleF Cover(Scene s, int iw, int ih, int w, int h)
        {
            double k = Math.Max((double)w / iw, (double)h / ih) * Math.Max(1, s.Zoom), dw = iw * k, dh = ih * k;
            return new RectangleF((float)((w - dw) / 2 * (1 + s.PanX)), (float)((h - dh) / 2 * (1 + s.PanY)), (float)dw, (float)dh);
        }

        public static Pix Base(Scene s, Bitmap photo, int w, int h, out float[] art)
        {
            art = null; if (s.Kind == "silk" || s.Kind == "glow") { art = new float[w * h]; Pix q = s.Kind == "silk" ? Art.Silk(w, h, Hex(s.ColorA), Hex(s.ColorB), s.Seed, DateTime.Now, art) : Art.Glow(w, h, Hex(s.ColorA), Hex(s.ColorB), art); if (s.Filter == 1) Tone(q, 1, Color.White, Color.Black); return s.Blur ? q.Blurred(Math.Max(2, h / 60)) : q; }
            Pix p = Pix.Draw(w, h, g =>
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                Color a = Hex(s.ColorA), b = Hex(s.ColorB);
                if (s.Kind == "photo" && photo != null) { using (ImageAttributes t = new ImageAttributes()) { t.SetWrapMode(WrapMode.TileFlipXY); RectangleF r = Cover(s, photo.Width, photo.Height, w, h); g.DrawImage(photo, Rectangle.Round(r), 0, 0, photo.Width, photo.Height, GraphicsUnit.Pixel, t); } return; }
                using (LinearGradientBrush l = new LinearGradientBrush(new Rectangle(0, -1, w, h + 2), a, b, 90f)) g.FillRectangle(l, 0, 0, w, h);
                if (s.Kind == "emoji") Art.Emojis(g, s.Emoji, w, h);
            });
            if (s.Filter != 0) Tone(p, s.Filter, Hex(s.ColorA), Hex(s.ColorB));
            return s.Blur ? p.Blurred(Math.Max(2, h / 60)) : p;
        }

        static void Tone(Pix p, int f, Color a, Color b)
        {
            byte[] q = p.B;
            Par.For(0, p.H, y =>
            {
                for (int i = y * p.W * 4, e = i + p.W * 4; i < e; i += 4)
                {
                    float l = (q[i] * .0722f + q[i + 1] * .7152f + q[i + 2] * .2126f) / 255f;
                    if (f == 1) { q[i] = q[i + 1] = q[i + 2] = By(l * 255); continue; }
                    float t = f == 2 ? Clamp((l - .5f) * 1.25f + .5f) : l, hi = f == 2 ? .15f : .45f;
                    // dark end, tint, light end
                    for (int c = 0; c < 3; c++)
                    {
                        float lo = (c == 0 ? b.B : c == 1 ? b.G : b.R) * (f == 2 ? .75f : .25f), mid = c == 0 ? a.B : c == 1 ? a.G : a.R, top = mid + (255 - mid) * hi;
                        q[i + c] = By(t < .55f ? lo + (mid - lo) * t / .55f : mid + (top - mid) * (t - .55f) / .45f);
                    }
                }
            });
        }

        // ---- shapes

        /// Cover of a path, as a field.
        static float[] Raster(GraphicsPath p, int W, int H)
        {
            Pix q = Pix.Draw(W, H, g => g.FillPath(Brushes.White, p)); float[] a = new float[W * H]; for (int i = 0; i < a.Length; i++) a[i] = q.B[i * 4 + 3] / 255f; return a;
        }

        public static Shape Clock(string text, Scene s, int w, int h)
        {
            bool arabic = s.Digits == "arabic"; if (arabic) text = new string(text.Select(c => c >= '0' && c <= '9' ? (char)(c - '0' + 0x660) : c).ToArray());
            float tall = (float)(Scene.Cap(s) * h), want = tall * (float)Scene.Tall(s); int pad = (int)(h * .03f) + 4; bool drawn = Scene.Tall(s) > 1.12, even; float wt = (s.Weight - 100) / 800f;
            FontFamily f = Faces.Clock(s.Face, s.Weight, arabic, out even); FontStyle st = f.IsStyleAvailable(FontStyle.Regular) ? FontStyle.Regular : FontStyle.Bold; RectangleF cap; using (GraphicsPath c = new GraphicsPath()) { c.AddString(arabic ? "\u0661" : "0", f, (int)st, 1000, PointF.Empty, StringFormat.GenericTypographic); cap = c.GetBounds(); }
            float fw = tall * .71f, t = fw * (.10f + .33f * wt), gap = drawn ? fw * .135f : tall * .075f, grow = !even || s.Face == "rail" ? 0 : s.Face == "serif" ? .038f * tall * wt : s.Face == "stencil" ? .05f * tall * Math.Min(.10f, wt - .42f) : .062f * tall * (wt - .42f), dot = drawn ? t * 1.17f : tall * .165f + (even ? 2 * grow : tall * .1f * (wt - .42f)); if (even && !drawn) gap += Math.Max(0, grow * 1.2f);
            // measure, then fit to the screen
            float[] gw = new float[text.Length]; GraphicsPath[] gp = new GraphicsPath[text.Length]; float total = 0, k = (tall - 2 * grow) / cap.Height;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == ':' && s.Face != "rail") gw[i] = dot; else if (drawn) gw[i] = fw * Digits.Width(text[i]);
                else { GraphicsPath c = new GraphicsPath(FillMode.Winding); c.AddString(text[i].ToString(), f, (int)st, 1000, PointF.Empty, StringFormat.GenericTypographic); RectangleF b = c.GetBounds(); gp[i] = c; gw[i] = b.Width * k + 2 * grow; }
                total += gw[i] + (i > 0 ? Gap(text, i, gap, drawn) : 0);
            }
            Shape o = new Shape { W = (int)Math.Ceiling(total) + 2 * pad, H = (int)want + 2 * pad }; o.X = (w - o.W) / 2; o.Y = (int)(h * .134f) - pad; o.A = new float[o.W * o.H]; float x = pad;
            for (int i = 0; i < text.Length; i++)
            {
                if (i > 0) x += Gap(text, i, gap, drawn); int gx = (int)x; float fx = x - gx;
                if (text[i] == ':' && gp[i] == null) { float cr = dot / 2, sp = drawn ? .20f : .215f; foreach (float cy in new[] { pad + want * (.5f - sp), pad + want * (.5f + sp) }) for (int y = (int)(cy - cr) - 1; y <= cy + cr + 1; y++) for (int u = (int)(x) - 1; u <= x + dot + 1; u++) if (u >= 0 && y >= 0 && u < o.W && y < o.H) { float dx = u + .5f - x - cr, dy = y + .5f - cy; o.A[y * o.W + u] = Math.Max(o.A[y * o.W + u], Clamp(cr - (float)Math.Sqrt(dx * dx + dy * dy) + .5f)); } }
                else if (drawn)
                {
                    int W = (int)Math.Ceiling(gw[i]) + 2, H = (int)want + 1; using (GraphicsPath p = Digits.Draw(text[i], gw[i], want, t, false)) using (Matrix m = new Matrix(1, 0, 0, 1, fx, 0)) { p.Transform(m); Put(o, Raster(p, W, H), W, H, gx, pad); }
                }
                else
                {
                    // the font's own outline, made heavier or lighter along its edge
                    int rim = (int)Math.Ceiling(Math.Abs(grow)) + 2, W = (int)Math.Ceiling(gw[i]) + 2 * rim + 2, H = (int)Math.Ceiling(tall) + 2 * rim + 2; using (GraphicsPath p = gp[i])
                    {
                        const int S = 3; RectangleF b = p.GetBounds(); float up = text[i] == ':' ? (cap.Height - b.Height) / 2 - (b.Y - cap.Y) : 0; using (Matrix m = new Matrix(k * S, 0, 0, k * S, (rim + fx + grow - b.X * k) * S, (rim + grow + (up - cap.Y) * k) * S)) p.Transform(m);
                        // three times as large, then made heavier or lighter by distance, then brought down: smooth edges, and no seams where outlines overlap
                        Shape big = new Shape { W = W * S, H = H * S }; big.A = Raster(p, big.W, big.H); if (Math.Abs(grow) > .05f) Thick(big, grow * S); float[] a = new float[W * H];
                        for (int y = 0; y < H; y++) for (int v = 0; v < W; v++) { float e = 0; for (int j = 0; j < S; j++) for (int n = 0; n < S; n++) e += big.A[(y * S + j) * big.W + v * S + n]; a[y * W + v] = e / (S * S); } Put(o, a, W, H, gx - rim, pad - rim);
                    }
                }
                x += gw[i];
            }
            if (drawn) Soften(o, t * .10f); else if (!drawn && !even && s.Face == "rounded") Soften(o, tall * .05f);
            Distance(o); return o;
        }
        /// A little less room before a colon than after it, as measured on the iPhone.
        static float Gap(string t, int i, float gap, bool drawn) { return drawn && t[i] == ':' ? gap * .68f : gap; }
        static void Put(Shape o, float[] a, int W, int H, int x, int y) { for (int j = 0; j < H && y + j < o.H; j++) for (int i = 0; i < W; i++) { int u = x + i; if (u >= 0 && u < o.W) { int q = (y + j) * o.W + u; o.A[q] = Math.Max(o.A[q], a[j * W + i]); } } }

        /// Thicker (or thinner) by r on every side.
        static void Thick(Shape o, float r)
        {
            int n = o.A.Length; if (r < 0) { Distance(o); for (int i = 0; i < n; i++) o.A[i] = Clamp(o.D[i] + r + .5f); return; }
            Shape c = new Shape { W = o.W, H = o.H, A = new float[n] }; for (int i = 0; i < n; i++) c.A[i] = 1 - o.A[i]; Distance(c); for (int i = 0; i < n; i++) o.A[i] = Math.Max(o.A[i], Clamp(r - c.D[i] + .5f));
        }

        /// Round the corners: in by r, out again by r.
        static void Soften(Shape o, float r)
        {
            Distance(o); float[] d = o.D; int n = d.Length;
            Shape c = new Shape { W = o.W, H = o.H, A = new float[n] };
            for (int i = 0; i < n; i++) c.A[i] = 1 - Clamp(d[i] - r + .5f);
            Distance(c); for (int i = 0; i < n; i++) o.A[i] = Clamp(r - c.D[i] + .5f);
        }

        public static Shape RoundRect(int x, int y, int w, int h, float r)
        {
            int pad = 3; Shape o = new Shape { X = x - pad, Y = y - pad, W = w + 2 * pad, H = h + 2 * pad }; o.A = new float[o.W * o.H]; o.D = new float[o.W * o.H];
            r = Math.Min(r, Math.Min(w, h) / 2f);
            for (int j = 0; j < o.H; j++) for (int i = 0; i < o.W; i++)
                {
                    float qx = Math.Abs(i + .5f - o.W / 2f) - w / 2f + r, qy = Math.Abs(j + .5f - o.H / 2f) - h / 2f + r, mx = Math.Max(qx, 0), my = Math.Max(qy, 0);
                    float d = r - (float)Math.Sqrt(mx * mx + my * my) - Math.Min(Math.Max(qx, qy), 0);
                    o.A[j * o.W + i] = Clamp(d + .5f); o.D[j * o.W + i] = Math.Max(0, d);
                }
            return o;
        }

        /// Exact distance to the outside for every pixel inside (Felzenszwalb), moved by the coverage of the edge pixels.
        static void Distance(Shape o)
        {
            int W = o.W, H = o.H; float[] g = new float[W * H]; const float Far = 1e9f;
            Par.For(0, W, x =>
            {
                float d = Far;
                for (int y = 0; y < H; y++) { d = o.A[y * W + x] < .5f ? 0 : d + 1; g[y * W + x] = d; }
                d = Far;
                for (int y = H - 1; y >= 0; y--) { d = o.A[y * W + x] < .5f ? 0 : d + 1; if (d < g[y * W + x]) g[y * W + x] = d; }
            });
            o.D = new float[W * H];
            Par.For(0, H, y =>
            {
                int[] v = new int[W]; float[] z = new float[W + 1]; int k = 0, r = y * W; z[0] = -Far; z[1] = Far;
                Func<int, float> f = i => { float q = g[r + i]; return q > 1e5f ? 1e10f : q * q; };
                for (int q = 1; q < W; q++)
                {
                    float s;
                    while (true) { s = (float)(((double)f(q) + (double)q * q - f(v[k]) - (double)v[k] * v[k]) / (2.0 * q - 2 * v[k])); if (s <= z[k] && k > 0) k--; else break; }
                    if (s > z[k]) k++; v[k] = q; z[k] = s; z[k + 1] = Far;
                }
                k = 0;
                for (int q = 0; q < W; q++)
                {
                    while (z[k + 1] < q) k++;
                    float d = (float)Math.Sqrt((q - v[k]) * (float)(q - v[k]) + f(v[k])), a = o.A[r + q];
                    o.D[r + q] = d == 0 ? 0 : d < 1.5f ? Math.Max(0, d - 1 + Math.Max(0, a)) : Math.Min(d - .5f, 1e4f);
                }
            });
        }

        static float[] Smooth(float[] a, int W, int H, int r)
        {
            float[] b = (float[])a.Clone(), t = new float[a.Length];
            for (int n = 0; n < 2; n++)
            {
                Par.For(0, H, y => { float s = 0; int o = y * W; for (int i = -r; i <= r; i++) s += b[o + Math.Max(0, Math.Min(W - 1, i))]; for (int x = 0; x < W; x++) { t[o + x] = s / (2 * r + 1); s += b[o + Math.Min(W - 1, x + r + 1)] - b[o + Math.Max(0, x - r)]; } });
                Par.For(0, W, x => { float s = 0; for (int i = -r; i <= r; i++) s += t[Math.Max(0, Math.Min(H - 1, i)) * W + x]; for (int y = 0; y < H; y++) { b[y * W + x] = s / (2 * r + 1); s += t[Math.Min(H - 1, y + r + 1) * W + x] - t[Math.Max(0, y - r) * W + x]; } });
            }
            return b;
        }

        // ---- materials

        static void Shadow(Pix p, Shape o, float strength, int r, int down)
        {
            // a margin, so that the shadow is not cut off at the shape's box
            int m = r * 2 + 2, W = o.W + 2 * m, H = o.H + 2 * m; float[] a = new float[W * H];
            for (int y = 0; y < o.H; y++) Array.Copy(o.A, y * o.W, a, (y + m) * W + m, o.W);
            a = Smooth(a, W, H, r);
            Par.For(0, H, y =>
            {
                int py = o.Y - m + y + down; if (py < 0 || py >= p.H) return;
                for (int x = 0; x < W; x++)
                {
                    int px = o.X - m + x; if (px < 0 || px >= p.W) continue;
                    float k = 1 - a[y * W + x] * strength; int i = (py * p.W + px) * 4;
                    p.B[i] = (byte)(p.B[i] * k); p.B[i + 1] = (byte)(p.B[i + 1] * k); p.B[i + 2] = (byte)(p.B[i + 2] * k);
                }
            });
        }

        static float Sample(Pix p, float x, float y, int c)
        {
            x = Math.Max(0, Math.Min(p.W - 1.001f, x)); y = Math.Max(0, Math.Min(p.H - 1.001f, y)); int ix = (int)x, iy = (int)y; float fx = x - ix, fy = y - iy;
            int i = (iy * p.W + ix) * 4 + c, r = ix + 1 < p.W ? 4 : 0, d = iy + 1 < p.H ? p.W * 4 : 0; byte[] b = p.B;
            return (b[i] * (1 - fx) + b[i + r] * fx) * (1 - fy) + (b[i + d] * (1 - fx) + b[i + d + r] * fx) * fy;
        }

        /// Liquid glass: what is behind is bent at the rim like in a thick lens, a little split into its colours, brightened, and lit from
        /// the upper left with an answering light at the lower right.
        public static void GlassOver(Pix p, Shape o, Color tint, float fill, float bevel, float bend, int frost, float gain = 1)
        {
            int m = (int)bend + frost * 3 + 4, bx = Math.Max(0, o.X - m), by = Math.Max(0, o.Y - m), bw = Math.Min(p.W, o.X + o.W + m) - bx, bh = Math.Min(p.H, o.Y + o.H + m) - by;
            if (bw < 2 || bh < 2) return;
            Pix back = new Pix(bw, bh); for (int y = 0; y < bh; y++) Buffer.BlockCopy(p.B, ((by + y) * p.W + bx) * 4, back.B, y * bw * 4, bw * 4);
            back = back.Blurred(frost);
            int W = o.W, H = o.H; float[] t = new float[W * H];
            for (int i = 0; i < t.Length; i++) { float q = Clamp(o.D[i] / bevel); t[i] = (float)Math.Sqrt(1 - (1 - q) * (1 - q)); } // a quarter circle up from the rim
            float[] hgt = Smooth(t, W, H, Math.Max(1, (int)(bevel * .12f)));
            float[] tc = { tint.B, tint.G, tint.R }; float line = Math.Max(1.1f, p.H / 1100f);
            Par.For(0, H, y =>
            {
                int py = o.Y + y; if (py < 0 || py >= p.H) return;
                for (int x = 0; x < W; x++)
                {
                    int j = y * W + x, px = o.X + x; float a = o.A[j]; if (a <= 0 || px < 0 || px >= p.W) continue;
                    float gx = (hgt[y * W + Math.Min(W - 1, x + 1)] - hgt[y * W + Math.Max(0, x - 1)]) * bevel * .5f, gy = (hgt[Math.Min(H - 1, y + 1) * W + x] - hgt[Math.Max(0, y - 1) * W + x]) * bevel * .5f;
                    float len = (float)Math.Sqrt(gx * gx + gy * gy), nx = len > 1e-4f ? gx / len : 0, ny = len > 1e-4f ? gy / len : 0, slope = Math.Min(1, len * .55f);
                    float d = o.D[j], rim = Clamp(1 - Math.Abs(d - line * .55f) / line), glow = (float)Math.Exp(-d / (bevel * .38f));
                    float lit = nx * .55f + ny * .83f, key = Math.Max(0, lit), back2 = Math.Max(0, -lit); // the slope faces away from the light's side: its height grows inwards
                    float light = rim * (.34f + .66f * key * key + .5f * back2 * back2) + glow * (.20f * key + .09f * back2), dark = glow * .10f * (1 - key);
                    int i = (py * p.W + px) * 4;
                    for (int c = 0; c < 3; c++)
                    {
                        float q = bend * slope * (1 + (c - 1) * .10f), v = Sample(back, px - bx + nx * q, py - by + ny * q, c);
                        v *= gain; v = v + (tc[c] - v) * fill; v *= 1 - dark; v += (255 - v) * Math.Min(1, light);
                        p.B[i + c] = By(p.B[i + c] + (v - p.B[i + c]) * a);
                    }
                }
            });
        }

        public static void Fill(Pix p, Shape o, Color c, float alpha)
        {
            float[] v = { c.B, c.G, c.R };
            for (int y = 0; y < o.H; y++) for (int x = 0; x < o.W; x++)
                {
                    float a = o.A[y * o.W + x] * alpha; int px = o.X + x, py = o.Y + y; if (a <= 0 || px < 0 || py < 0 || px >= p.W || py >= p.H) continue;
                    int i = (py * p.W + px) * 4; for (int k = 0; k < 3; k++) p.B[i + k] = By(p.B[i + k] + (v[k] - p.B[i + k]) * a);
                }
        }

        /// Text, its baseline at y; `where`: 0 starts at x, .5 centred, 1 ends at x.
        public static Shape Line(string text, int weight, float px, float x, float y, float where = .5f, bool arabic = false)
        {
            FontFamily f = arabic ? Faces.Arabic(weight) : Faces.Text(weight); FontStyle st = f.IsStyleAvailable(FontStyle.Regular) ? FontStyle.Regular : FontStyle.Bold;
            using (GraphicsPath g = new GraphicsPath(FillMode.Winding)) using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic))
            {
                if (arabic) sf.FormatFlags |= StringFormatFlags.DirectionRightToLeft; g.AddString(text, f, (int)st, px, PointF.Empty, sf); RectangleF b = g.GetBounds(); if (b.Width < .5f) return new Shape { A = new float[0] };
                float asc = px * f.GetCellAscent(st) / f.GetEmHeight(st), left = x - b.Width * where; Shape o = new Shape { W = (int)b.Width + 7, H = (int)b.Height + 7, X = (int)Math.Floor(left) - 3, Y = (int)Math.Floor(y - asc + b.Y) - 3 };
                using (Matrix m = new Matrix(1, 0, 0, 1, left - o.X - b.X, y - asc - o.Y)) g.Transform(m); o.A = Raster(g, o.W, o.H); return o;
            }
        }
        static void Write(Pix p, Color c, float a, string t, int weight, float px, float x, float y, float where = .5f) { Shape s = Line(t, weight, px, x, y, where); if (s.A.Length > 0) Fill(p, s, c, a); }
        static void Path(Pix p, Color c, float a, GraphicsPath g) { RectangleF b = g.GetBounds(); Shape o = new Shape { X = (int)b.X - 2, Y = (int)b.Y - 2, W = (int)b.Width + 5, H = (int)b.Height + 5 }; using (Matrix m = new Matrix(1, 0, 0, 1, -o.X, -o.Y)) g.Transform(m); o.A = Raster(g, o.W, o.H); Fill(p, o, c, a); g.Dispose(); }
        static GraphicsPath Stroke(float t, Action<GraphicsPath> d) { GraphicsPath g = new GraphicsPath(); d(g); using (Pen k = new Pen(Color.Black, t) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) g.Widen(k, null, .05f); g.FillMode = FillMode.Winding; return g; }

        // ---- the scene

        public sealed class Places { public RectangleF Date, Time, Widgets; }

        static readonly string[] Months = { "\u0645\u062D\u0631\u0645", "\u0635\u0641\u0631", "\u0631\u0628\u064A\u0639 \u0627\u0644\u0623\u0648\u0644", "\u0631\u0628\u064A\u0639 \u0627\u0644\u0622\u062E\u0631", "\u062C\u0645\u0627\u062F\u0649 \u0627\u0644\u0623\u0648\u0644\u0649", "\u062C\u0645\u0627\u062F\u0649 \u0627\u0644\u0622\u062E\u0631\u0629", "\u0631\u062C\u0628", "\u0634\u0639\u0628\u0627\u0646", "\u0631\u0645\u0636\u0627\u0646", "\u0634\u0648\u0627\u0644", "\u0630\u0648 \u0627\u0644\u0642\u0639\u062F\u0629", "\u0630\u0648 \u0627\u0644\u062D\u062C\u0629" };

        /// The whole lock screen over a wallpaper from `Base`. One unit (u) is a point of the iPhone's screenshot, 1600 high: its column of 736
        /// stands in the middle of the screen. `mask`: the subject, as large as the wallpaper, or null. `plain`: for small previews, clock only.
        public static Pix Compose(Scene s, Pix wall, float[] mask, DateTime now, Places at, bool plain = false)
        {
            Pix p = wall.Copy(); int w = p.W, h = p.H; float u = h / 1600f, x0 = w / 2f - 368 * u; bool auto = s.Ink == "auto"; Color ink = auto ? Color.White : Hex(s.Ink); float tone = (float)s.Tone;
            bool day24 = System.Globalization.CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern.Contains("H"); System.Globalization.CultureInfo inv = System.Globalization.CultureInfo.InvariantCulture; Shape c = Clock(now.ToString(day24 ? "HH:mm" : "h:mm", inv), s, w, h);
            if (s.Glass)
            {
                Shadow(p, c, .20f, Math.Max(1, h / 260), 0); float t = (float)(Scene.Cap(s) * h) * .71f * (.10f + .33f * (s.Weight - 100) / 800f);
                // `auto` keeps the colours of what is behind, only lighter, as the iPhone does
                GlassOver(p, c, ink, auto ? .08f + .34f * tone : .20f + .58f * tone, Math.Max(2.5f, t * .30f), t * .55f, Math.Max(1, h / 110), auto ? 1.42f : 1.10f);
            }
            else { Shadow(p, c, .14f, Math.Max(1, h / 130), h / 400); Fill(p, c, auto ? Color.White : Mix(Color.White, ink, .25f + .75f * tone), .97f); }
            if (s.Depth && mask != null)
            {
                // where the subject would hide most of the time the clock stays in front, as on the iPhone
                double all = 0, hid = 0; for (int y = 0; y < c.H; y += 2) for (int x = 0; x < c.W; x += 2) { float a = c.A[y * c.W + x]; int px = c.X + x, py = c.Y + y; if (a > .5f && px >= 0 && py >= 0 && px < w && py < h) { all++; hid += mask[py * w + px]; } }
                if (hid < all * .55) Par.For(Math.Max(0, c.Y - h / 20), Math.Min(h, c.Y + c.H + h / 20), y => { for (int x = 0; x < w; x++) { float a = mask[y * w + x]; if (a <= 0) continue; int i = (y * w + x) * 4; for (int k = 0; k < 3; k++) p.B[i + k] = By(p.B[i + k] + (wall.B[i + k] - p.B[i + k]) * a); } });
            }
            int pd = (int)(h * .03f) + 4; at.Time = new RectangleF(Math.Min(x0 + 40 * u, c.X + pd - 24 * u), c.Y + pd - 24 * u, Math.Max(656 * u, c.W - 2 * pd + 48 * u), c.H - 2 * pd + 48 * u); at.Date = new RectangleF(x0 + 90 * u, 148 * u, 556 * u, 56 * u); at.Widgets = new RectangleF(x0 + 40 * u, 1242 * u, 656 * u, 140 * u);
            if (plain) return p;
            // Fri 1 Jan · 23 Rajab 1448 in Arabic, which runs to the left
            string greg = now.ToString("ddd' 'd'  'MMM", inv); float by = 189 * u, fs = 40 * u; Shape[] d;
            if (s.Hijri)
            {
                System.Globalization.UmAlQuraCalendar q = new System.Globalization.UmAlQuraCalendar(); Shape a = Line(greg, 600, fs, 0, by, 0), b = Line("\u00B7", 700, fs, 0, by, 0), m = Line(q.GetDayOfMonth(now) + " " + Months[q.GetMonth(now) - 1] + "\u060C " + q.GetYear(now) + " \u0647\u0640", 600, fs * .94f, 0, by, 0, true);
                float g = 9 * u, tot = a.W + b.W + m.W + 2 * g, l = w / 2f - tot / 2; a.X = (int)l; b.X = (int)(l + a.W + g); m.X = (int)(l + a.W + b.W + 2 * g); d = new[] { a, b, m };
            }
            else d = new[] { Line(now.ToString("dddd, d MMMM", inv), 600, fs, w / 2f, by) };
            Color dc = auto ? Color.White : Mix(Color.White, ink, .6f); foreach (Shape q in d) { Shadow(p, q, .20f, Math.Max(1, h / 500), 0); Fill(p, q, dc, .96f); }
            Row(p, s, now, x0, u, day24); return p;
        }
        static Color Mix(Color a, Color b, float t) { return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t)); }

        /// The row of widgets: prayer times (two places wide), a second clock, the battery's ring.
        static void Row(Pix p, Scene s, DateTime now, float x0, float u, bool day24)
        {
            Color W = Color.White; System.Globalization.CultureInfo inv = System.Globalization.CultureInfo.InvariantCulture; Func<DateTime, string> hm = t => t.ToString(day24 ? "H:mm" : "h:mm", inv); float cy = 1312 * u, r = 53 * u; Action<float> disc = x => { Shape o = RoundRect((int)(x - r), (int)(cy - r), (int)(2 * r), (int)(2 * r), r); Fill(p, o, W, .16f); };
            if (s.Widgets.Contains("prayer"))
            {
                City c = City.Get(s.City, "Dubai"); DateTime here = TimeZoneInfo.ConvertTime(now, c.Tz); DateTime[] t = c.Prayers(here); string[] n = { "FJR", here.DayOfWeek == DayOfWeek.Friday ? "JUM" : "DHR", "ASR", "MGB", "ISH" }, full = { "Fajr", here.DayOfWeek == DayOfWeek.Friday ? "Jumuah" : "Dhuhr", "Asr", "Maghrib", "Isha" };
                int i = Array.FindIndex(t, q => q > here); DateTime nx = i < 0 ? c.Prayers(here.AddDays(1))[0] : t[i]; if (i < 0) i = 0; int min = (int)Math.Ceiling((nx - here).TotalMinutes); Write(p, W, .98f, full[i] + (min >= 60 ? " " + min / 60 + "h " + min % 60 + "m" : " " + min + " min"), 400, 27 * u, x0 + 68 * u, 1289 * u, 0);
                int hd = new System.Globalization.UmAlQuraCalendar().GetDayOfMonth(here); Shape b = RoundRect((int)(x0 + 302 * u), (int)(1262 * u), (int)(36 * u), (int)(36 * u), 18 * u); Fill(p, b, W, .16f); Write(p, W, .98f, hd.ToString(), 500, 19 * u, x0 + 320 * u, 1287 * u);
                for (int k = 0; k < 5; k++)
                {
                    float x = x0 + (91 + 56 * k) * u; Icon(p, k, x, 1312 * u, u); Write(p, W, k == i ? .98f : .78f, n[k], 400, 17 * u, x, 1343 * u); Write(p, W, .98f, hm(t[k]), 500, 17.5f * u, x, 1362 * u); if (k > 0) { RectangleF l = new RectangleF(x - 28 * u, 1302 * u, Math.Max(1, 1.2f * u), 60 * u); GraphicsPath g = new GraphicsPath(); g.AddRectangle(l); Path(p, W, .25f, g); }
                }
            }
            if (s.Widgets.Contains("world"))
            {
                float x = x0 + 450 * u; City c = City.Get(s.City2, "Mumbai"); DateTime t = TimeZoneInfo.ConvertTime(now, c.Tz); disc(x); GraphicsPath g = new GraphicsPath(FillMode.Winding);
                for (int i = 0; i < 24; i++) { double a = i * Math.PI / 12; float q = i % 2 == 0 ? 43 : 46; int j = i; g.AddPath(Stroke(1.8f * u, z => z.AddLine(x + (float)Math.Sin(a) * q * u, cy - (float)Math.Cos(a) * q * u, x + (float)Math.Sin(a) * 50 * u, cy - (float)Math.Cos(a) * 50 * u)), false); } Path(p, W, .9f, g); Write(p, W, .98f, c.Code, 600, 19 * u, x, cy - 15 * u);
                double hr = (t.Hour % 12 + t.Minute / 60.0) * Math.PI / 6, mn = t.Minute * Math.PI / 30; Path(p, W, .98f, Stroke(6 * u, z => z.AddLine(x + (float)Math.Sin(hr) * 9 * u, cy - (float)Math.Cos(hr) * 9 * u, x + (float)Math.Sin(hr) * 27 * u, cy - (float)Math.Cos(hr) * 27 * u))); Path(p, W, .98f, Stroke(4.6f * u, z => z.AddLine(x + (float)Math.Sin(mn) * 9 * u, cy - (float)Math.Cos(mn) * 9 * u, x + (float)Math.Sin(mn) * 42 * u, cy - (float)Math.Cos(mn) * 42 * u))); Path(p, W, .98f, Stroke(3 * u, z => z.AddEllipse(x - 4.5f * u, cy - 4.5f * u, 9 * u, 9 * u)));
            }
            if (s.Widgets.Contains("battery"))
            {
                float x = x0 + 614 * u, q = 46 * u, full = Battery == null ? 1 : Battery(); Path(p, W, .34f, Stroke(12 * u, z => z.AddEllipse(x - q, cy - q, 2 * q, 2 * q))); if (full > .01f) Path(p, W, .98f, Stroke(12 * u, z => z.AddArc(x - q, cy - q, 2 * q, 2 * q, -90, 359.9f * full)));
                Path(p, W, .98f, Stroke(4 * u, z => z.AddRectangle(new RectangleF(x - 17 * u, cy - 15 * u, 34 * u, 22 * u)))); Path(p, W, .98f, Stroke(4.5f * u, z => z.AddLine(x - 23 * u, cy + 14 * u, x + 23 * u, cy + 14 * u)));
            }
        }
        public static Func<float> Battery;

        static void Icon(Pix p, int k, float x, float y, float u)
        {
            GraphicsPath g = new GraphicsPath(FillMode.Winding); Action<float, float, float, int, int> sun = (cx, cy, r, from, to) => { g.AddEllipse(cx - r, cy - r, 2 * r, 2 * r); for (int i = from; i < to; i++) { double a = i * Math.PI / 4; g.AddPath(Stroke(2.2f * u, z => z.AddLine(cx + (float)Math.Cos(a) * r * 1.5f, cy + (float)Math.Sin(a) * r * 1.5f, cx + (float)Math.Cos(a) * r * 1.95f, cy + (float)Math.Sin(a) * r * 1.95f)), false); } };
            Action<float, float, float> star = (cx, cy, r) => { PointF[] q = new PointF[8]; for (int i = 0; i < 8; i++) { double a = i * Math.PI / 4 - Math.PI / 2; float d = i % 2 == 0 ? r : r * .28f; q[i] = new PointF(cx + (float)Math.Cos(a) * d, cy + (float)Math.Sin(a) * d); } g.AddPolygon(q); };
            if (k == 0) { star(x + 1 * u, y, 11 * u); star(x - 8 * u, y - 7 * u, 4.5f * u); } else if (k == 1) sun(x, y, 5.8f * u, 0, 8);
            else if (k == 2) { sun(x + 4 * u, y - 3 * u, 4.6f * u, 4, 9); g.AddEllipse(x - 12 * u, y - 1 * u, 11 * u, 11 * u); g.AddEllipse(x - 6 * u, y - 5 * u, 13 * u, 13 * u); g.AddEllipse(x + 1 * u, y, 10 * u, 10 * u); g.AddRectangle(new RectangleF(x - 6.5f * u, y + 3 * u, 13 * u, 7 * u)); }
            else if (k == 3) { g.AddPie(x - 7 * u, y - 5 * u, 14 * u, 14 * u, 180, 180); for (int i = 4; i < 9; i++) { double a = i * Math.PI / 4; g.AddPath(Stroke(2.2f * u, z => z.AddLine(x + (float)Math.Cos(a) * 9.5f * u, y + 2 * u + (float)Math.Sin(a) * 9.5f * u, x + (float)Math.Cos(a) * 12 * u, y + 2 * u + (float)Math.Sin(a) * 12 * u)), false); } g.AddPath(Stroke(2.2f * u, z => z.AddLine(x - 12 * u, y + 6 * u, x + 12 * u, y + 6 * u)), false); }
            else { GraphicsPath m = new GraphicsPath(); m.AddArc(x - 10 * u, y - 9 * u, 19 * u, 19 * u, -60, -275); m.AddArc(x - 3 * u, y - 10.5f * u, 14 * u, 14 * u, 40, 190); m.CloseFigure(); g.AddPath(m, false); star(x + 6 * u, y - 5 * u, 5 * u); }
            Path(p, Color.White, .97f, g);
        }
    }
}
