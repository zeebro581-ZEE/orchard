// The tall figures. The iPhone does not stretch a font: its tall figures have straight sides, round ends and strokes of one thickness.
// So they are drawn here as strokes, for any height. Only the main face has them; the others keep the shapes they were designed with.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Orchard
{
    public static class Digits
    {
        /// One figure as a filled outline. w, h: its whole size; t: thickness of its strokes. The box starts at 0,0.
        public static GraphicsPath Draw(char c, float w, float h, float t, bool round)
        {
            float W = w - t, H = h - t, o = t / 2, r = W / 2, k = .60f;
            List<GraphicsPath> parts = new List<GraphicsPath>(); Pen pen = new Pen(Color.Black, t) { LineJoin = round ? LineJoin.Round : LineJoin.MiterClipped, MiterLimit = 4, StartCap = round ? LineCap.Round : LineCap.Flat, EndCap = round ? LineCap.Round : LineCap.Flat };
            Func<float, float, PointF> P = (x, y) => new PointF(o + x, o + y);
            Func<float, float, float, float, float, float, GraphicsPath> Ring = (x0, y0, x1, y1, ry, rx) =>
            {
                GraphicsPath p = new GraphicsPath(); Quarter(p, P(x0, y0 + ry), P(x0 + rx, y0), true, k); Quarter(p, P(x1 - rx, y0), P(x1, y0 + ry), false, k); Quarter(p, P(x1, y1 - ry), P(x1 - rx, y1), true, k); Quarter(p, P(x0 + rx, y1), P(x0, y1 - ry), false, k); p.CloseFigure(); return p;
            };
            GraphicsPath q = new GraphicsPath(); float one = Math.Min(r, H * .36f);
            switch (c)
            {
                case '0': parts.Add(Ring(0, 0, W, H, one, r)); break;
                case '1':
                    {
                        // one slope from the top of the stem down to the left
                        float x = W; q.AddLine(P(x, -o), P(x, H + o)); parts.Add(q); GraphicsPath f = new GraphicsPath(); float u = w - t, d = u * .80f;
                        f.AddPolygon(new[] { P(x - o, -o), P(x - o + t * .35f, -o), P(x - o + t * .35f, -o + t * .8f), P(x - o, -o + t * 1.06f), P(-o, -o + d + t * 1.12f), P(-o, -o + d) }); parts.Add(Solid(f));
                        break;
                    }
                case '2':
                    {
                        // down the right side, one bend, then straight to the foot
                        float y = Math.Max(one, H * .26f), ex = -W * .05f, kx = W * .86f, ky = y + (H - y) * .215f, dx = ex - kx, dy = H - ky; q.AddLine(P(0, Math.Max(H * .285f, one + t * .1f)), P(0, one)); Quarter(q, P(0, one), P(r, 0), true, k); Quarter(q, P(r, 0), P(W, one), false, k); q.AddLine(P(W, one), P(W, y));
                        q.AddBezier(P(W, y), P(W, y + (ky - y) * .5f), P(kx - dx * .13f, ky - dy * .13f), P(kx, ky)); q.AddLine(P(kx, ky), P(ex + dx * o / dy, H + o)); parts.Add(q);
                        GraphicsPath b = new GraphicsPath(); b.AddLine(P(-o, H), P(W + o * .7f, H)); parts.Add(b); break;
                    }
                case '3':
                    {
                        float m = H * .485f, a = Math.Min(r, m / 2), b = Math.Min(r, (H - m) / 2), l = W * .36f; q.AddLine(P(0, Math.Max(H * .25f, a + t * .1f)), P(0, a)); Quarter(q, P(0, a), P(r, 0), true, k); Quarter(q, P(r, 0), P(W * .97f, a), false, k); q.AddLine(P(W * .97f, a), P(W * .97f, m - a)); Quarter(q, P(W * .97f, m - a), P(r, m), true, k); q.AddLine(P(r, m), P(l, m)); parts.Add(q);
                        GraphicsPath g = new GraphicsPath(); g.AddLine(P(l, m), P(r, m)); Quarter(g, P(r, m), P(W, m + b), false, k); g.AddLine(P(W, m + b), P(W, H - b)); Quarter(g, P(W, H - b), P(r, H), true, k); Quarter(g, P(r, H), P(0, H - b), false, k); g.AddLine(P(0, H - b), P(0, Math.Min(H * .75f, H - b - t * .1f))); parts.Add(g); break;
                    }
                case '4':
                    {
                        float x = W * .80f, y = H * .785f; q.AddLine(P(x, round ? 0 : -o), P(x, H + (round ? 0 : o))); parts.Add(q);
                        GraphicsPath b = new GraphicsPath(); b.AddLine(P(round ? 0 : -o, y), P(W + o * (round ? 0 : 1), y)); parts.Add(b);
                        // the slope keeps its thickness: measured across it, not along the line
                        GraphicsPath d = new GraphicsPath(); if (round) { d.AddLine(P(0, y), P(x, 0)); parts.Add(d); }
                        else { float top = x + o - t * 1.55f, sl = (top + o) / y, th = t * (float)Math.Sqrt(1 + sl * sl); d.AddPolygon(new[] { P(top, -o), P(x + o, -o), P(x + o, o), P(top + th, -o), P(-o + th, y), P(-o, y), P(-o, y - o) }); parts.Add(Solid(d)); }
                        break;
                    }
                case '5':
                    {
                        float m = Math.Min(H * .41f, H - 2 * Math.Min(r, H * .295f)), b = Math.Min(r, (H - m) / 2); q.AddLine(P(W * .95f + (round ? 0 : o * .5f), 0), P(W * .03f, 0)); q.AddLine(P(W * .03f, 0), P(0, Math.Max(m + b * 1.02f, H * .588f))); parts.Add(q);
                        GraphicsPath g = new GraphicsPath(); g.AddLine(P(0, m + b * 1.02f), P(0, m + b)); Quarter(g, P(0, m + b), P(r, m), true, k); Quarter(g, P(r, m), P(W, m + b), false, k); g.AddLine(P(W, m + b), P(W, H - b)); Quarter(g, P(W, H - b), P(r, H), true, k); Quarter(g, P(r, H), P(0, H - b), false, k); g.AddLine(P(0, H - b), P(0, Math.Min(H * .75f, H - b - t * .1f))); parts.Add(g); break;
                    }
                case '6':
                case '9':
                    {
                        float m = H * .385f, b = Math.Min(r, (H - m) / 2), a = Math.Min(r, H * .34f); parts.Add(Ring(0, m, W, H, b, r));
                        q.AddLine(P(0, H - b), P(0, a)); Quarter(q, P(0, a), P(r, 0), true, k); Quarter(q, P(r, 0), P(W, a), false, k); q.AddLine(P(W, a), P(W, Math.Max(H * .245f, a + t * .05f))); parts.Add(q); break;
                    }
                case '7':
                    {
                        q.AddLine(P(round ? 0 : -o, 0), P(W, 0)); parts.Add(q); GraphicsPath d = new GraphicsPath(); float e = W * .24f;
                        if (round) { d.AddBezier(P(W, 0), P(W * .92f, H * .22f), P(W * .42f, H * .55f), P(e, H)); parts.Add(d); }
                        else { float th = t * 1.05f; d.AddLine(P(W + o - th, 0), P(W + o - th, -o)); d.AddLine(P(W + o, -o), P(W + o, o * .8f)); d.AddBezier(P(W + o, o * .8f), P(W * .86f + o, H * .30f), P(W * .42f + o, H * .62f), P(e + o, H + o)); d.AddLine(P(e + o, H + o), P(e + o - th, H + o)); d.AddBezier(P(e + o - th, H + o), P(W * .42f + o - th, H * .60f), P(W * .84f + o - th, H * .30f), P(W + o - th, o * .8f)); d.CloseFigure(); parts.Add(Solid(d)); }
                        break;
                    }
                case '8': { float m = H * .475f, i = W * .035f; parts.Add(Ring(i, 0, W - i, m, Math.Min(r - i, m / 2), r - i)); parts.Add(Ring(0, m, W, H, Math.Min(r, (H - m) / 2), r)); break; }
            }
            GraphicsPath all = new GraphicsPath(FillMode.Winding);
            foreach (GraphicsPath p in parts) { if (!solid.Remove(p)) p.Widen(pen, null, .05f); all.AddPath(p, false); p.Dispose(); } pen.Dispose();
            if (c == '9') using (Matrix m = new Matrix(-1, 0, 0, -1, w, h)) all.Transform(m);
            return all;
        }
        [ThreadStatic] static HashSet<GraphicsPath> set; static HashSet<GraphicsPath> solid { get { return set ?? (set = new HashSet<GraphicsPath>()); } }
        static GraphicsPath Solid(GraphicsPath p) { p.CloseAllFigures(); solid.Add(p); return p; }
        /// A quarter of an ellipse. `up`: it leaves a upright, else level.
        static void Quarter(GraphicsPath p, PointF a, PointF b, bool up, float k)
        {
            if (up) p.AddBezier(a, new PointF(a.X, a.Y + (b.Y - a.Y) * k), new PointF(b.X + (a.X - b.X) * k, b.Y), b);
            else p.AddBezier(a, new PointF(a.X + (b.X - a.X) * k, a.Y), new PointF(b.X, b.Y + (a.Y - b.Y) * k), b);
        }

        public static float Width(char c) { return c == '1' ? .61f : c == '4' ? 1.06f : c == '7' ? .96f : c == '2' ? .945f : c == '5' || c == '3' ? .96f : 1; }
    }
}
