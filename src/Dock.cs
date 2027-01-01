// The Dock, its stack of downloads, and Spotlight.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using SD = System.Drawing;
using WF = System.Windows.Forms;

namespace Scenery
{
    /// The curve of a spring, for WPF's animations: fast away, a touch too far, at rest.
    sealed class SpringEase : EasingFunctionBase
    {
        readonly double d; public SpringEase() : this(.82) { } public SpringEase(double damping) { d = damping; EasingMode = EasingMode.EaseIn; }
        protected override double EaseInCore(double t) { double w = 11.5, q = w * Math.Sqrt(Math.Max(.0001, 1 - d * d)); double v = 1 - Math.Exp(-d * w * t) * (Math.Cos(q * t) + d * w / q * Math.Sin(q * t)); return t >= 1 ? 1 : v; }
        protected override Freezable CreateInstanceCore() { return new SpringEase(d); }
    }

    static class Move
    {
        public static DoubleAnimation A(double to, double ms, double damping = .82, double? from = null, double wait = 0) { DoubleAnimation a = new DoubleAnimation { To = to, Duration = TimeSpan.FromMilliseconds(ms), EasingFunction = new SpringEase(damping), BeginTime = TimeSpan.FromMilliseconds(wait) }; if (from.HasValue) a.From = from; return a; }
        public static DoubleAnimation Fade(double to, double ms, double wait = 0) { return new DoubleAnimation { To = to, Duration = TimeSpan.FromMilliseconds(ms), BeginTime = TimeSpan.FromMilliseconds(wait), EasingFunction = new CubicEase() }; }
        public static ScaleTransform Scale(UIElement e, double ox = .5, double oy = .5) { ScaleTransform s = e.RenderTransform as ScaleTransform; if (s == null || s.IsFrozen) { s = new ScaleTransform(1, 1); e.RenderTransform = s; e.RenderTransformOrigin = new Point(ox, oy); } return s; }
        public static void To(UIElement e, double v, double ms, double damping = .7) { ScaleTransform s = Scale(e); s.BeginAnimation(ScaleTransform.ScaleXProperty, A(v, ms, damping)); s.BeginAnimation(ScaleTransform.ScaleYProperty, A(v, ms, damping)); }
        /// Gives under the finger and springs back.
        public static void Press(FrameworkElement e, double to = .93) { e.PreviewMouseLeftButtonDown += (o, x) => To(e, to, 160, 1); e.PreviewMouseLeftButtonUp += (o, x) => To(e, 1, 520, .55); e.MouseLeave += (o, x) => To(e, 1, 420, .8); }
    }

    sealed class DockItem
    {
        public AppItem App; public string Name; public bool Pin, Line; public int Kind; // 0 program, 1 Apps, 2 Downloads, 3 bin
        public readonly Image Pic = new Image { Stretch = Stretch.Fill }; public readonly MatrixTransform At = new MatrixTransform(), DotAt = new MatrixTransform(); public readonly Ellipse Dot = new Ellipse { Width = 4.5, Height = 4.5, Fill = Ui.Solid(230, 255, 255, 255), Opacity = 0 }; public Border Bar; public List<IntPtr> Wins = new List<IntPtr>(); public readonly Spring In = new Spring(1) { Response = .42, Damping = .8 }; public double Jump; public DateTime Since; public bool Waiting, Going; public double X, S;
    }

    sealed class MacDock : MacWindow
    {
        const double Base = 50, Gap = 5, Side = 11, Foot = 6, Big = 1.62, Tall = 190; public const double Room = 78; readonly List<DockItem> items = new List<DockItem>(); readonly Border glass = new Border { CornerRadius = new CornerRadius(22), Background = Ui.Solid(90, 130, 140, 165) }, tip = new Border { CornerRadius = new CornerRadius(11), Opacity = 0, IsHitTestVisible = false, BorderBrush = Ui.Solid(60, 255, 255, 255), BorderThickness = new Thickness(.8) }; readonly TextBlock tipText = M.T("", 13, 500);
        readonly Border catcher = new Border { Background = M.Hit }; readonly DispatcherTimer gone = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
        readonly Spring on = new Spring(0) { Response = .24, Damping = 1 }, rise = new Spring(1) { Response = .55, Damping = .84 }; double mouse; bool inside, running; TimeSpan last; DockItem over, pressed; readonly DispatcherTimer look = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) }; double glassW; int turn; bool busy; long bin = -1; readonly double W;

        public MacDock(Mac m) : base(m, 0, SystemParameters.PrimaryScreenHeight - Tall, SystemParameters.PrimaryScreenWidth, Tall)
        {
            W = Width; Topmost = true; UseLayoutRounding = false; C.Children.Add(catcher); C.Children.Add(glass); tip.Child = tipText; tip.Padding = new Thickness(11, 5, 11, 6); tip.Background = M.Night ? Ui.Solid(215, 44, 46, 56) : Ui.Solid(225, 245, 245, 248); tipText.Foreground = M.Ink; C.Children.Add(tip); glass.Effect = new DropShadowEffect { BlurRadius = 22, ShadowDepth = 3, Direction = 270, Opacity = .25 };
            MouseMove += (o, e) => { mouse = e.GetPosition(C).X; if (!inside) { inside = true; on.To = 1; gone.Start(); } Aim(); Kick(); }; gone.Tick += (o, e) => { Win.POINT p; Win.GetCursorPos(out p); double x = p.X / M.Px - X, y = p.Y / M.Px - Top, l = Canvas.GetLeft(glass); if (Of.Open_ is MacMenu || y > Tall - Foot - Base * Big - 22 && y < Tall + 2 && x > l - 6 && x < l + glass.Width + 6) return; gone.Stop(); inside = false; on.To = 0; over = null; Tip(); Kick(); };
            MouseLeftButtonDown += (o, e) => { pressed = Hit(e.GetPosition(C)); if (pressed != null) pressed.Pic.Opacity = .62; }; MouseLeftButtonUp += (o, e) => { DockItem i = pressed; pressed = null; if (i == null) return; i.Pic.Opacity = 1; if (Hit(e.GetPosition(C)) == i) Go(i); }; MouseRightButtonUp += (o, e) => { DockItem i = Hit(e.GetPosition(C)); if (i != null) Menu(i); };
            look.Tick += (o, e) => Look(); look.Start(); Closed += (o, e) => { look.Stop(); gone.Stop(); edge.Stop(); CompositionTarget.Rendering -= Frame; if (reserved) MacSys.Release(H); };
        }
        bool reserved; const int Said = 0x8000 + 78; readonly DispatcherTimer edge = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) }; DateTime used = DateTime.Now, touched = DateTime.MaxValue; bool away;
        /// Goes down some seconds after it was last used, and comes when the pointer rests on the screen's foot.
        public void Hiding(bool on_) { if (on_) { if (reserved) { MacSys.Release(H); reserved = false; } used = DateTime.Now; edge.Start(); } else { edge.Stop(); Down(false); if (!reserved && Mac.Away == 0) Hold(); } }
        void Down(bool d) { if (away == d) return; away = d; rise.Response = d ? .46 : .40; rise.Damping = d ? 1 : .80; rise.To = d ? 1 : 0; if (!d) used = DateTime.Now; Kick(); }
        void Edge()
        {
            Win.POINT p; Win.GetCursorPos(out p); SD.Rectangle b = WF.Screen.PrimaryScreen.Bounds; bool foot = p.Y >= b.Bottom - 2 && p.X >= b.Left && p.X < b.Right; DateTime n = DateTime.Now; if (!away) { if (inside || foot || Of.Open_ is MacMenu || Of.Open_ is MacStack || items.Any(i => i.Waiting)) used = n; else if ((n - used).TotalSeconds > 2.6) Down(true); touched = DateTime.MaxValue; return; }
            if (!foot) touched = DateTime.MaxValue; else if (touched == DateTime.MaxValue) touched = n; else if ((n - touched).TotalMilliseconds > 110) { touched = DateTime.MaxValue; Topmost = false; Topmost = true; Down(false); }
        }
        public void Reserve() { edge.Tick += (o, e) => Edge(); HwndSource.FromHwnd(H).AddHook((IntPtr h, int msg, IntPtr w, IntPtr l, ref bool done) => { if (msg == Said && (int)w == 2) Visibility = l != IntPtr.Zero ? Visibility.Hidden : Visibility.Visible; return IntPtr.Zero; }); Hiding(Of.S.HideDock); }
        void Hold() { MacSys.Reserve(H, WF.Screen.PrimaryScreen.Bounds, (int)Math.Round(Room * M.Px), Said, 3); reserved = true; }

        public void Fill_()
        {
            items.Clear(); Make(new DockItem { Name = "Finder", Pin = true, App = new AppItem { Id = "Microsoft.Windows.Explorer", Name = "Finder", Exe = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe") } }, Face()); Make(new DockItem { Name = "Apps", Pin = true, Kind = 1 }, Grid_());
            foreach (string id in Of.S.Dock) { AppItem a = Shell.Find(id); if (a != null) Make(new DockItem { App = a, Name = a.Name, Pin = true }, null); } Make(new DockItem { Line = true, Pin = true }, null); Make(new DockItem { Name = "Downloads", Pin = true, Kind = 2 }, Folder()); Make(new DockItem { Name = "Bin", Pin = true, Kind = 3 }, BinPic(false)); rise.Jump(1); away = false; rise.To = 0; used = DateTime.Now; Look(); Kick();
        }
        void Make(DockItem i, ImageSource s, int at = -1)
        {
            if (at < 0) items.Add(i); else items.Insert(at, i); if (i.Line) { i.Bar = new Border { Width = 1, Height = Base * .86, Background = Ui.Solid(85, 255, 255, 255) }; C.Children.Insert(2, i.Bar); return; } i.Pic.Width = i.Pic.Height = Base; i.Pic.RenderTransform = i.At; i.Dot.RenderTransform = i.DotAt; C.Children.Insert(2, i.Pic); C.Children.Insert(2, i.Dot); RenderOptions.SetBitmapScalingMode(i.Pic, BitmapScalingMode.Linear); System.Windows.Automation.AutomationProperties.SetName(i.Pic, i.Name); i.Pic.Source = s; if (s == null) { string l = i.App.Launch; Task.Run(() => Shell.Smaller(Shell.Icon(l), 128)).ContinueWith(t => Dispatcher.BeginInvoke((Action)(() => { if (t.IsFaulted) App.I.Log(t.Exception); else i.Pic.Source = t.Result; }))); }
        }

        // pictures of the Dock's own places, drawn here
        static ImageSource Draw(Action<DrawingContext> d, double big = 1) { DrawingVisual v = new DrawingVisual(); using (DrawingContext c = v.RenderOpen()) { c.PushTransform(new ScaleTransform(big, big, 96, 96)); d(c); c.Pop(); } RenderTargetBitmap b = new RenderTargetBitmap(128, 128, 64, 64, PixelFormats.Pbgra32); b.Render(v); b.Freeze(); return b; }
        static readonly Geometry Tile = Shell.Outline();
        static Brush Grad(string a, string b) { return new LinearGradientBrush((Color)ColorConverter.ConvertFromString(a), (Color)ColorConverter.ConvertFromString(b), 90); }
        internal static ImageSource Mine(string n) { try { string f = System.IO.Path.Combine(App.DataDir(), "icons", n + ".png"); if (!File.Exists(f)) return null; using (SD.Bitmap b = new SD.Bitmap(f)) using (SD.Bitmap c = new SD.Bitmap(b)) return Shell.Smaller(Shell.Bits(new SD.Bitmap(c)), 128); } catch (Exception e) { App.I.Log(e); return null; } }
        static ImageSource Face() { return Mine("finder") ?? Draw(c => { c.PushClip(Tile); c.DrawRectangle(Grad("#F4F8FF", "#D9E6F8"), null, new Rect(0, 0, 192, 192)); c.DrawGeometry(Grad("#35B6FF", "#0A6CF5"), null, Geometry.Parse("M0,0 L106,0 C92,40 86,78 86,112 L108,112 C108,140 112,166 120,192 L0,192 Z")); c.Pop(); Pen k = new Pen(new SolidColorBrush(Color.FromRgb(18, 38, 74)), 8) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; c.DrawLine(k, new Point(58, 66), new Point(58, 84)); c.DrawLine(k, new Point(134, 66), new Point(134, 84)); c.DrawGeometry(null, k, Geometry.Parse("M44,122 C66,150 126,150 148,122")); c.DrawGeometry(null, new Pen(Ui.Solid(90, 255, 255, 255), 1.6), Tile); }); }
        static ImageSource Grid_() { return Mine("apps") ?? Draw(c => { c.DrawGeometry(Grad("#FDFDFE", "#DEE1E8"), new Pen(Ui.Solid(90, 255, 255, 255), 1.6), Tile); string[] k = { "#FF5B52", "#FF9F2E", "#FFCF33", "#35C759", "#32ADE6", "#0A7BFF", "#5E5CE6", "#BF5AF2", "#FF3B77" }; for (int i = 0; i < 9; i++) c.DrawRoundedRectangle((Brush)new BrushConverter().ConvertFromString(k[i]), null, new Rect(43 + i % 3 * 39, 43 + i / 3 * 39, 28, 28), 8, 8); }); }
        static ImageSource Folder() { return Mine("downloads") ?? Draw(c => { c.DrawGeometry(Grad("#5FB9F2", "#3A98DE"), null, Geometry.Parse("M16,52 A12,12 0 0 1 28,40 L72,40 L86,54 L164,54 A12,12 0 0 1 176,66 L176,150 L16,150 Z")); c.DrawRoundedRectangle(Grad("#8AD3FA", "#56B2EE"), null, new Rect(12, 66, 168, 94), 13, 13); Pen p = new Pen(Ui.Solid(150, 30, 110, 180), 8) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; c.DrawLine(p, new Point(96, 88), new Point(96, 132)); c.DrawGeometry(null, p, Geometry.Parse("M78,116 L96,134 L114,116")); }, 1.06); }
        static ImageSource BinPic(bool full) { return Mine(full ? "bin-full" : "bin-empty") ?? Draw(c => { if (full) { c.DrawEllipse(Ui.Solid(255, 245, 245, 247), null, new Point(78, 40), 26, 20); c.DrawEllipse(Ui.Solid(255, 228, 231, 238), null, new Point(114, 38), 24, 19); } c.DrawGeometry(Grad("#D9FFFFFF", "#A8C9CDD6"), new Pen(Ui.Solid(190, 255, 255, 255), 2.5), Geometry.Parse("M40,44 L152,44 L139,160 A12,12 0 0 1 127,170 L65,170 A12,12 0 0 1 53,160 Z")); Pen l = new Pen(Ui.Solid(95, 120, 126, 140), 3.4); for (int i = 0; i < 6; i++) c.DrawLine(l, new Point(58 + i * 15.2, 60), new Point(65 + i * 12.4, 156)); c.DrawRoundedRectangle(Grad("#F5FFFFFF", "#D5D5D9E2"), null, new Rect(34, 36, 124, 11), 5.5, 5.5); }, 1.14); }

        // ---- what runs

        /// Now rather than at the next turn: another program came to the front.
        public void Soon() { look.Stop(); look.Start(); Look(); }
        void Look()
        {
            if (busy) return; busy = true; Task.Run(() => { List<Shell.Open> w = Shell.Windows(); List<AppItem> k = Shell.Apps(); return new { W = w, K = k, B = Shell.InBin }; }).ContinueWith(t => Dispatcher.BeginInvoke((Action)(() =>
            {
                busy = false; if (t.IsFaulted) { App.I.Log(t.Exception); return; } if ((t.Result.B > 0) != (bin > 0) || bin < 0) { bin = t.Result.B; DockItem b = items.FirstOrDefault(i => i.Kind == 3); if (b != null) b.Pic.Source = BinPic(bin > 0); } bool moved = false; Dictionary<DockItem, List<IntPtr>> now = items.ToDictionary(i => i, i => new List<IntPtr>());
                foreach (Shell.Open w in t.Result.W)
                {
                    string exe = w.Exe ?? "", name = System.IO.Path.GetFileName(exe).ToLowerInvariant(); DockItem d = items.FirstOrDefault(i => i.App != null && !i.Going && (w.Id != null && w.Id.Equals(i.App.Id, StringComparison.OrdinalIgnoreCase) || name == "explorer.exe" && i.Name == "Finder" || name == "rustyfiles.exe" && i.Name == "Finder")) ?? items.FirstOrDefault(i => i.App != null && !i.Going && exe.Length > 0 && name != "applicationframehost.exe" && exe.Equals(i.App.Exe, StringComparison.OrdinalIgnoreCase));
                    if (d == null) { AppItem a = t.Result.K.FirstOrDefault(q => w.Id != null && q.Id.Equals(w.Id, StringComparison.OrdinalIgnoreCase)) ?? t.Result.K.FirstOrDefault(q => exe.Length > 0 && exe.Equals(q.Exe, StringComparison.OrdinalIgnoreCase)); if (a == null) { if (exe.Length == 0) continue; a = new AppItem { Id = "exe:" + exe, Exe = exe, Name = MacSys.Name(w.H) }; } d = new DockItem { App = a, Name = a.Name }; d.In.Jump(0); d.In.To = 1; Make(d, null, items.FindIndex(i => i.Line)); now[d] = new List<IntPtr>(); moved = true; } now[d].Add(w.H);
                }
                foreach (DockItem i in items.ToArray()) { if (i.Line || i.Going) continue; List<IntPtr> n; i.Wins = now.TryGetValue(i, out n) ? n : new List<IntPtr>(); double to = i.Wins.Count > 0 ? 1 : 0; if (i.Dot.Tag == null || (double)i.Dot.Tag != to) { i.Dot.Tag = to; i.Dot.BeginAnimation(OpacityProperty, Move.Fade(to, 260)); } if (i.Wins.Count > 0 && i.Waiting && (DateTime.Now - i.Since).TotalMilliseconds > 700) i.Waiting = false; if (!i.Pin && i.Wins.Count == 0 && !i.Waiting) { i.Going = true; i.In.To = 0; moved = true; } } if (moved) Kick();
            })));
        }

        void Go(DockItem i)
        {
            Of.Shut(); if (i.Kind == 1) { Of.Spotlight(true); return; } if (i.Kind == 2) { Of.Show(new MacStack(Of, i.X + i.S / 2)); return; } if (i.Kind == 3) { MacSys.Run("shell:RecycleBinFolder"); return; } if (i.Wins.Count > 0) { Front(i.Wins); return; }
            i.Waiting = true; i.Since = DateTime.Now; Kick(); MacSys.Run(i.App.Launch);
        }
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern void SwitchToThisWindow(IntPtr h, bool alt);
        static void Front(List<IntPtr> w) { IntPtr h = w.FirstOrDefault(q => !MacSys.IsIconic(q)); if (h == IntPtr.Zero) h = w[0]; if (MacSys.IsIconic(h)) MacSys.ShowWindow(h, 9); if (!Win.SetForegroundWindow(h)) SwitchToThisWindow(h, true); }

        void Menu(DockItem i)
        {
            if (i.Line) return; List<Mi> l = new List<Mi>(); Of.Shut(); over = null; Tip();
            if (i.Kind == 3) { l.Add(new Mi("Open", null, () => MacSys.Run("shell:RecycleBinFolder"))); l.Add(Mi.L); l.Add(new Mi("Empty Bin\u2026", null, bin > 0 ? (Action)Shell.EmptyBin : null)); } else if (i.Kind == 2) l.Add(new Mi("Open \u201CDownloads\u201D", null, () => MacSys.Run("shell:Downloads"))); else if (i.Kind == 1) l.Add(new Mi("Open Apps", null, () => Of.Spotlight(true)));
            else
            {
                foreach (IntPtr w in i.Wins.Take(8)) { IntPtr h = w; string t = MacSys.Title(h); l.Add(new Mi(t.Length > 44 ? t.Substring(0, 43) + "\u2026" : t, null, () => Front(new List<IntPtr> { h }))); } if (i.Wins.Count > 0) l.Add(Mi.L); bool fd = i.Name == "Finder"; if (!fd && !i.App.Id.StartsWith("exe:") || i.Pin && !fd) l.Add(new Mi(i.Pin ? "Remove from Dock" : "Keep in Dock", null, () => { if (i.Pin) Of.S.Dock.Remove(i.App.Id); else Of.S.Dock.Add(i.App.Id); i.Pin = !i.Pin; Of.Save(); Look(); }));
                if (!string.IsNullOrEmpty(i.App.Exe) && File.Exists(i.App.Exe) && !fd) l.Add(new Mi("Show in Finder", null, () => MacSys.Run("explorer.exe", "/select,\"" + i.App.Exe + "\""))); l.Add(new Mi("New Window", null, () => MacSys.Run(i.App.Launch))); if (i.Wins.Count > 0) { l.Add(Mi.L); l.Add(new Mi("Hide", null, () => { foreach (IntPtr h in i.Wins) MacSys.ShowWindow(h, 6); })); if (!fd) l.Add(new Mi("Quit", null, () => { foreach (IntPtr h in i.Wins) MacSys.PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); })); }
            }
            l.Add(Mi.L); l.Add(new Mi(Of.S.HideDock ? "Turn Hiding Off" : "Turn Hiding On", null, () => { Of.S.HideDock = !Of.S.HideDock; Of.Save(); Hiding(Of.S.HideDock); }));
            Of.Show(new MacMenu(Of, i.X + i.S / 2 - 90, Top + Tall - Foot - Base * Big - 26, l, 180, true));
        }

        // ---- the wave

        DockItem Hit(Point p) { return p.Y < Tall - Foot - Base * (1 + (Big - 1) * on.X) - 14 ? null : items.FirstOrDefault(i => !i.Line && p.X >= i.X - Gap / 2 && p.X < i.X + i.S + Gap / 2); }
        void Aim() { DockItem i = Hit(new Point(mouse, Tall - 20)); if (i == over) return; over = i; Tip(); }
        void Tip() { if (over != null) { tipText.Text = over.Name; tip.BeginAnimation(OpacityProperty, Move.Fade(1, 90)); } else tip.BeginAnimation(OpacityProperty, Move.Fade(0, 140)); }
        void Kick() { if (running) return; running = true; last = TimeSpan.Zero; CompositionTarget.Rendering += Frame; }
        void Frame(object o, EventArgs e)
        {
            TimeSpan t = ((RenderingEventArgs)e).RenderingTime; if (t == last) return; double dt = last == TimeSpan.Zero ? 1 / 60.0 : Math.Min(.05, (t - last).TotalSeconds); last = t; on.Step(dt); rise.Step(dt); bool jump = false; foreach (DockItem i in items.ToArray()) { i.In.Step(dt); if (i.Going && i.In.X < .02) { items.Remove(i); C.Children.Remove(i.Pic); C.Children.Remove(i.Dot); continue; } double s = (DateTime.Now - i.Since).TotalSeconds; if (i.Waiting && s > 12) i.Waiting = false; if (i.Waiting || i.Jump > .5) { double q = s % .74 / .74, h = 4 * q * (1 - q) * Base * .62; if (!i.Waiting && h > i.Jump + .01) h = 0; i.Jump = h; jump = true; } else i.Jump = 0; }
            Place(); if (on.Still && rise.Still && !jump && items.All(i => i.In.Still) && (!inside || true)) { CompositionTarget.Rendering -= Frame; running = false; }
        }
        /// Where a point of the Dock at rest is while the wave is on. One smooth curve for everything: the nearer to the pointer, the more room is
        /// made, always away from it. So nothing can ever step back while the pointer goes on.
        double Wave(double u) { const double R = (Base + Gap) * 2.7; double d = u - mouse, a = Math.Min(R, Math.Abs(d)); return u + Math.Sign(d) * on.X * (Big - 1) * (a / 2 + R / (2 * Math.PI) * Math.Sin(Math.PI * a / R)); }
        void Place()
        {
            double rest = 2 * Side - Gap; foreach (DockItem i in items) rest += ((i.Line ? 9 : Base) + Gap) * i.In.X; double left = (W - rest) / 2, x = left + Side, down = rise.X * 122, y0 = Tall - Foot - 8 + down;
            foreach (DockItem i in items)
            {
                double w = (i.Line ? 9 : Base) * i.In.X; i.X = Wave(x); i.S = Wave(x + w) - i.X; x += w + Gap * i.In.X; if (i.Line) { Canvas.SetLeft(i.Bar, i.X + i.S / 2); Canvas.SetTop(i.Bar, y0 - Base * .93); continue; }
                double k = Math.Max(.001, i.S / Base); i.At.Matrix = new Matrix(k, 0, 0, k, i.X, y0 - i.S - i.Jump); i.DotAt.Matrix = new Matrix(1, 0, 0, 1, i.X + i.S / 2 - 2.25, y0 + .5);
            }
            double gl = Wave(left), gw = Wave(left + rest) - gl, gh = Base + 16; glass.Width = Math.Max(0, gw); glass.Height = gh; Canvas.SetLeft(glass, gl); Canvas.SetTop(glass, Tall - Foot - gh + 1 + down); if (Math.Abs(glassW - rest) > 2 && items.All(i => i.In.Still)) { glassW = rest; Glass_(); }
            bool wide = on.X > .02; catcher.Visibility = wide ? Visibility.Visible : Visibility.Hidden; if (wide) { catcher.Width = glass.Width; catcher.Height = Base * Big + Foot + 20; Canvas.SetLeft(catcher, gl); Canvas.SetTop(catcher, Tall - catcher.Height); }
            if (over != null) { tip.Measure(new Size(500, 60)); Canvas.SetLeft(tip, over.X + over.S / 2 - tip.DesiredSize.Width / 2); Canvas.SetTop(tip, y0 - over.S - tip.DesiredSize.Height - 9 - over.Jump); }
        }
        public void Glass_() { Pix p = Of.Wall; if (p == null || glassW < 10) return; int me = ++turn; double w = glassW, x = (W - w) / 2, h = Base + 16, y = Top + Tall - Foot - h + 1; Task.Run(() => M.Glass(x, y, w, h, new[] { new Rect(0, 0, w, h) }, new[] { 22.0 }, p, SD.Color.FromArgb(150, 158, 178), .30f, 1.04f)[0]).ContinueWith(t => Dispatcher.BeginInvoke((Action)(() => { if (t.IsFaulted) App.I.Log(t.Exception); else if (me == turn) glass.Background = t.Result; }))); }
        internal void Test(double x, bool go) { mouse = x; inside = go; on.To = go ? 1 : 0; Aim(); Kick(); } internal int Count { get { return items.Count; } } internal double[] Spots() { return items.Where(i => !i.Line).Select(i => i.At.Matrix.OffsetX + i.S / 2).ToArray(); } internal double XOf(string n) { DockItem i = items.First(q => q.Name == n); return i.X + i.S / 2; }
    }

    /// The downloads, opened out of the Dock as a grid.
    sealed class MacStack : MacWindow
    {
        public MacStack(Mac m, double cx) : base(m, 0, 0, 10, 10)
        {
            Topmost = true; FileInfo[] f = new FileInfo[0]; string d = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"); try { f = new DirectoryInfo(d).GetFiles().Where(q => (q.Attributes & FileAttributes.Hidden) == 0 && ((int)q.Attributes & 0x441000) == 0).OrderByDescending(q => q.LastWriteTime).Take(15).ToArray(); } catch (Exception) { }
            int cols = 5, rows = Math.Max(1, (f.Length + cols - 1) / cols); double w = cols * 104 + 28, h = rows * 112 + 62; Width = w + 48; Height = h + 48; Left = Math.Max(8, Math.Min(SystemParameters.PrimaryScreenWidth - Width - 8, cx - Width / 2)) + Mac.Away; Top = SystemParameters.PrimaryScreenHeight - MacDock.Room - h - 34; From = new Point((cx - X) / Width, 1); Plate(w, h, 26, .50f); TextBlock t = M.T("Downloads", 15, 700); M.Put(C, t, 44, 40);
            for (int i = 0; i < f.Length; i++)
            {
                FileInfo q = f[i]; StackPanel s = new StackPanel { Width = 100, Height = 108, Background = M.Hit }; Image g = new Image { Width = 62, Height = 62, Stretch = Stretch.Uniform, Margin = new Thickness(0, 6, 0, 6) }; s.Children.Add(g); TextBlock n = M.T(q.Name, 11.5, 500); n.HorizontalAlignment = HorizontalAlignment.Center; n.TextAlignment = TextAlignment.Center; n.TextWrapping = TextWrapping.Wrap; n.MaxHeight = 30; n.MaxWidth = 94; n.TextTrimming = TextTrimming.CharacterEllipsis; s.Children.Add(n); Move.Press(s); s.MouseLeftButtonUp += (o, e) => { Of.Shut(); MacSys.Run(q.FullName); }; M.Put(C, s, 38 + i % cols * 104, 66 + i / cols * 112); s.Opacity = 0; s.BeginAnimation(OpacityProperty, Move.Fade(1, 240, 40 + i * 14)); string p = q.FullName; Task.Run(() => { using (SD.Bitmap b = Shell.Picture(p, 128, true)) return b == null ? null : Shell.Bits(b); }).ContinueWith(r => Dispatcher.BeginInvoke((Action)(() => { if (!r.IsFaulted) g.Source = r.Result; })));
            }
            if (f.Length == 0) M.Put(C, M.T("Nothing here yet", 13, 500, M.Dim), 44, 96); Border b0 = new Border { Background = M.Hit, Padding = new Thickness(8, 3, 8, 3), Child = M.T("Open in Finder", 12.5, 600, M.Dim) }; b0.MouseLeftButtonUp += (o, e) => { Of.Shut(); MacSys.Run(d); }; M.Right(C, b0, 38, 38); C.Width = Width;
        }
    }

    // ---- Spotlight

    sealed class MacSpot : MacWindow
    {
        sealed class Found { public string Title, Sub, Launch; public int Sign; public Action Do; public bool File; }
        readonly TextBox box = new TextBox(); readonly StackPanel list = new StackPanel(); readonly WrapPanel grid = new WrapPanel(); readonly ScrollViewer view; readonly Border field, body; readonly List<Border> tabs = new List<Border>(); readonly TextBlock hint; List<Found> found = new List<Found>(); readonly List<Border> rows = new List<Border>(); int at, turn, tab = -1; readonly DispatcherTimer wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(110) }; double tall; const double Wf = 680, Hf = 58;
        public MacSpot(Mac m, bool apps) : base(m, SystemParameters.PrimaryScreenWidth / 2 - 510, SystemParameters.PrimaryScreenHeight * .17, 1020, 700)
        {
            Takes = true; Topmost = true; From = new Point(.5, .12); double x = 42; ImageBrush[] g = M.Glass(X, Top, 1020, 700, new[] { new Rect(x, 24, Wf, Hf), new Rect(x, 24 + Hf + 10, Wf + 254, 560) }, new[] { Hf / 2, 28.0 }, null, M.Night ? SD.Color.FromArgb(40, 42, 52) : SD.Color.FromArgb(244, 245, 248), M.Night ? .50f : .58f);
            field = new Border { Width = Wf, Height = Hf, CornerRadius = new CornerRadius(Hf / 2), Background = g[0], Effect = new DropShadowEffect { BlurRadius = 34, ShadowDepth = 8, Direction = 270, Opacity = .34 } }; M.Put(C, field, x, 24); ImageBrush bg = g[1]; bg = bg.Clone(); bg.Stretch = Stretch.None; bg.AlignmentX = AlignmentX.Left; bg.AlignmentY = AlignmentY.Top; double px = M.Px; bg.Stretch = Stretch.Fill; bg.ViewportUnits = BrushMappingMode.Absolute; bg.Viewport = new Rect(0, 0, Wf + 254, 560);
            body = new Border { Width = Wf, Height = 0, CornerRadius = new CornerRadius(28), Background = bg, BorderBrush = Ui.Rim(), BorderThickness = new Thickness(1), Opacity = 0, Effect = new DropShadowEffect { BlurRadius = 34, ShadowDepth = 8, Direction = 270, Opacity = .34 } }; M.Put(C, body, x, 24 + Hf + 10); view = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false, Padding = new Thickness(10), Content = list }; body.Child = view;
            M.Put(C, M.G(0xE721, 20, M.Ink), x + 21, 43); hint = M.T("Spotlight Search", 22, 400, M.Ink2); hint.IsHitTestVisible = false; M.Put(C, hint, x + 56, 38); box.Width = Wf - 80; box.Height = 40; box.VerticalContentAlignment = VerticalAlignment.Center; box.Background = Brushes.Transparent; box.BorderThickness = new Thickness(0); box.Foreground = box.CaretBrush = M.Ink; box.FontFamily = Ui.Font(400); box.FontSize = 22; M.Put(C, box, x + 53, 33);
            int[] sg = { 0xE71D, 0xE8B7, 0xE945, 0xE77F }; string[] nm = { "Apps", "Files", "Actions", "Clipboard" }; for (int i = 0; i < 4; i++) { int k = i; Border b = new Border { Width = Hf - 2, Height = Hf - 2, CornerRadius = new CornerRadius(Hf / 2), Background = M.Night ? Ui.Solid(165, 58, 61, 74) : Ui.Solid(190, 245, 246, 250), BorderBrush = Ui.Rim(), BorderThickness = new Thickness(1), Child = M.G(sg[i], 21, M.Ink), ToolTip = nm[i] }; System.Windows.Automation.AutomationProperties.SetName(b, nm[i]); Move.Press(b); b.MouseLeftButtonUp += (o, e) => Tab(k); tabs.Add(b); M.Put(C, b, x + Wf + 10 + i * 64, 25); b.Opacity = 0; b.BeginAnimation(OpacityProperty, Move.Fade(1, 240, 90 + i * 35)); ScaleTransform s = Move.Scale(b); s.BeginAnimation(ScaleTransform.ScaleXProperty, Move.A(1, 560, .7, .5, 90 + i * 35)); s.BeginAnimation(ScaleTransform.ScaleYProperty, Move.A(1, 560, .7, .5, 90 + i * 35)); }
            box.TextChanged += (o, e) => { hint.Visibility = box.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden; wait.Stop(); wait.Start(); }; wait.Tick += (o, e) => { wait.Stop(); Search(); }; PreviewKeyDown += Keys_; Loaded += (o, e) => { box.Focus(); if (apps) Tab(0); else Task.Run(() => Shell.Apps()); }; Deactivated += (o, e) => { if (Of.Open_ == this) Of.Shut(); }; Closed += (o, e) => wait.Stop();
        }
        void Tab(int k) { if (k == 3) { Of.Shut(); MacSys.Keys("win+v"); return; } tab = tab == k ? -1 : k; for (int i = 0; i < 4; i++) tabs[i].Background = i == tab ? M.Blue : M.Night ? Ui.Solid(165, 58, 61, 74) : Ui.Solid(190, 245, 246, 250); for (int i = 0; i < 4; i++) ((TextBlock)tabs[i].Child).Foreground = i == tab ? M.White : M.Ink; hint.Text = tab < 0 ? "Spotlight Search" : new[] { "Search Apps", "Search Files", "Search Actions" }[tab]; box.Focus(); Search(); }
        void Grow(double h) { if (Math.Abs(h - tall) < .5) return; bool first = tall == 0; tall = h; body.BeginAnimation(HeightProperty, Move.A(h, 420, .86)); if (first || h == 0) body.BeginAnimation(OpacityProperty, Move.Fade(h > 0 ? 1 : 0, 150)); }

        IEnumerable<Found> Actions()
        {
            Func<string, string, int, Action, Found> a = (t, s, g, d) => new Found { Title = t, Sub = s, Sign = g, Do = d }; yield return a("Lock Screen", "System", 0xE72E, App.I.LockNow); yield return a(MacSys.Dark ? "Turn Dark Mode Off" : "Turn Dark Mode On", "Appearance", 0xE793, () => { bool d = !MacSys.Dark; Task.Run(() => MacSys.SetDark(d)); }); yield return a("Take a Screenshot", "Screenshot", 0xE722, () => MacSys.Run("ms-screenclip:")); yield return a("Add Reminder", "Reminders", 0xE73E, () => Of.Tap("reminders")); yield return a("New Note", "Notes", 0xE70F, () => Of.Tap("notes")); yield return a("Edit Widgets", "Desktop", 0xF246, Of.Edit); yield return a("Change Wallpaper", "Scenery", 0xEB9F, App.I.Open); yield return a("Show Desktop", "Desktop", 0xE7C4, () => MacSys.Keys("win+d")); yield return a("Sleep", "System", 0xE708, () => WF.Application.SetSuspendState(WF.PowerState.Suspend, false, false)); yield return a("System Settings", "Settings", 0xE713, () => MacSys.Run("ms-settings:")); yield return a("Play or Pause", "Music", 0xE768, () => Task.Run(() => MacSys.Media(0)));
        }
        static string Sum(string s) { if (s.Length < 3 || !s.Any(char.IsDigit) || !s.All(c => char.IsDigit(c) || " .+-*/()%".IndexOf(c) >= 0) || !s.Trim().TrimStart('-').Any(c => "+-*/%".IndexOf(c) >= 0)) return null; try { using (System.Data.DataTable t = new System.Data.DataTable()) { double v = Convert.ToDouble(t.Compute(System.Text.RegularExpressions.Regex.Replace(s, @"(?<![\d.])(\d+)(?![\d.])", "$1.0"), null)); return double.IsNaN(v) || double.IsInfinity(v) ? null : v.ToString("0.##########", System.Globalization.CultureInfo.InvariantCulture); } } catch (Exception) { return null; } }
        static int Fits(string name, string q) { int i = name.IndexOf(q, StringComparison.CurrentCultureIgnoreCase); return i == 0 ? 0 : i > 0 && !char.IsLetterOrDigit(name[i - 1]) ? 1 : i > 0 ? 2 : -1; }

        void Search()
        {
            string q = box.Text.Trim(); int me = ++turn, t = tab; if (q.Length == 0 && t < 0) { found.Clear(); rows.Clear(); list.Children.Clear(); body.BeginAnimation(WidthProperty, null); body.Width = Wf; Grow(0); return; } if (q.Length == 0 && t == 1) { found.Clear(); list.Children.Clear(); Grow(0); return; }
            Task.Run(() => { List<Found> l = new List<Found>(); if (t == 0 || t < 0) l.AddRange(Shell.Apps().Select(a => new { A = a, F = q.Length == 0 ? 0 : Fits(a.Name, q) }).Where(a => a.F >= 0).OrderBy(a => a.F).ThenBy(a => q.Length == 0 ? 0 : a.A.Name.Length).Take(t == 0 ? 400 : 5).Select(a => new Found { Title = a.A.Name, Sub = "App", Launch = a.A.Launch })); return l; }).ContinueWith(r => Dispatcher.BeginInvoke((Action)(() =>
            {
                if (me != turn) return; if (r.IsFaulted) { App.I.Log(r.Exception); return; } List<Found> l = r.Result; string sum = t < 0 ? Sum(q) : null; if (sum != null) l.Insert(0, new Found { Title = sum, Sub = q + " =  (Enter copies it)", Sign = 0xE8EF, Do = () => { try { Clipboard.SetText(sum); } catch (Exception) { } } }); if (t == 2 || t < 0) l.AddRange(Actions().Where(a => q.Length == 0 || Fits(a.Title, q) >= 0).Take(t == 2 ? 20 : 3)); if (t < 0) l.Add(new Found { Title = "Search the web for \u201C" + q + "\u201D", Sub = "Opens your browser", Sign = 0xE774, Do = () => MacSys.Run("https://www.google.com/search?q=" + Uri.EscapeDataString(q)) }); Show_(l, t == 0);
                if (t == 1 || t < 0 && q.Length > 1) Task.Run(() => Shell.Files(q, t == 1 ? 24 : 5)).ContinueWith(f => Dispatcher.BeginInvoke((Action)(() => { if (me != turn || f.IsFaulted) return; List<Found> z = f.Result.Select(p => new Found { Title = System.IO.Path.GetFileName(p), Sub = System.IO.Path.GetDirectoryName(p), Launch = p, File = true }).ToList(); int web = l.Count - 1; if (t < 0 && web >= 0) l.InsertRange(web, z); else l.AddRange(z); if (z.Count > 0) Show_(l, false); })));
            })));
        }

        void Show_(List<Found> l, bool tiles)
        {
            found = l; rows.Clear(); list.Children.Clear(); at = 0; double w = tiles ? Wf + 254 : Wf; body.BeginAnimation(WidthProperty, Move.A(w, 380, .9)); WrapPanel wrap = tiles ? new WrapPanel() : null; if (tiles) list.Children.Add(wrap); if (view.VerticalOffset > 0) view.ScrollToTop(); int n = 0;
            foreach (Found f in l)
            {
                Found it = f; int k = n++; Border b = new Border { CornerRadius = new CornerRadius(tiles ? 18 : 14), Background = M.Hit }; FrameworkElement sign; if (f.Launch != null) { Image g = new Image { Width = tiles ? 66 : 34, Height = tiles ? 66 : 34, Stretch = Stretch.Uniform }; sign = g; string u = f.Launch; bool file = f.File; Task.Run(() => { if (!file) return Shell.Icon(u); using (SD.Bitmap z = Shell.Picture(u, 96, true)) return z == null ? null : Shell.Bits(z); }).ContinueWith(r => Dispatcher.BeginInvoke((Action)(() => { if (r.IsFaulted) return; g.Source = r.Result; g.Opacity = 0; g.BeginAnimation(OpacityProperty, Move.Fade(1, 160)); }))); } else sign = new Border { Width = 32, Height = 32, CornerRadius = new CornerRadius(9), Background = Grad_(f.Sign), Child = M.G(f.Sign, 17) };
                if (tiles) { b.Width = 110; b.Height = 112; StackPanel s = new StackPanel { Margin = new Thickness(0, 9, 0, 0) }; s.Children.Add(sign); TextBlock t = M.T(f.Title, 12, 500, M.Ink); t.HorizontalAlignment = HorizontalAlignment.Center; t.MaxWidth = 100; t.TextTrimming = TextTrimming.CharacterEllipsis; t.Margin = new Thickness(0, 5, 0, 0); s.Children.Add(t); b.Child = s; wrap.Children.Add(b); }
                else { b.Height = 48; Grid g = new Grid(); sign.HorizontalAlignment = HorizontalAlignment.Left; sign.Margin = new Thickness(11, 0, 0, 0); g.Children.Add(sign); StackPanel s = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(56, 0, 12, 0) }; TextBlock a = M.T(f.Title, 14, 600, M.Ink), c = M.T(f.Sub, 11.5, 500, M.Ink2); foreach (TextBlock z in new[] { a, c }) { z.MaxWidth = 580; z.TextTrimming = TextTrimming.CharacterEllipsis; s.Children.Add(z); } c.Margin = new Thickness(0, 2, 0, 0); g.Children.Add(s); b.Child = g; list.Children.Add(b); }
                b.MouseMove += (o, e) => { if (at != k) { at = k; Mark(false); } }; b.MouseLeftButtonUp += (o, e) => Open_(it); rows.Add(b);
            }
            Mark(false); Grow(l.Count == 0 ? 0 : tiles ? Math.Min(520, Math.Ceiling(l.Count / 8.0) * 112 + 22) : Math.Min(510, l.Count * 48 + 22));
        }
        static Brush Grad_(int s) { string[] k = { "#5E5CE6", "#0A7BFF", "#34C759", "#FF9500", "#FF375F", "#8E8E93" }; Color c = (Color)ColorConverter.ConvertFromString(k[s % k.Length]); return new LinearGradientBrush(Color.FromRgb((byte)Math.Min(255, c.R + 34), (byte)Math.Min(255, c.G + 34), (byte)Math.Min(255, c.B + 34)), c, 90); }
        void Mark(bool show) { for (int i = 0; i < rows.Count; i++) rows[i].Background = i == at ? (M.Night ? Ui.Solid(44, 255, 255, 255) : Ui.Solid(28, 0, 0, 0)) : M.Hit; if (show && at < rows.Count) rows[at].BringIntoView(); }
        void Open_(Found f) { Of.Shut(); if (f.Do != null) Dispatcher.BeginInvoke(DispatcherPriority.Background, f.Do); else MacSys.Run(f.Launch); }
        void Keys_(object o, KeyEventArgs e)
        {
            int cols = tab == 0 ? 8 : 1; if (e.Key == Key.Escape) { e.Handled = true; if (box.Text.Length > 0) box.Text = ""; else if (tab >= 0) Tab(tab); else Of.Shut(); } else if (e.Key == Key.Down || e.Key == Key.Up) { e.Handled = true; at = Math.Max(0, Math.Min(rows.Count - 1, at + (e.Key == Key.Down ? cols : -cols))); Mark(true); } else if (cols > 1 && (e.Key == Key.Left || e.Key == Key.Right) && box.Text.Length == 0) { e.Handled = true; at = Math.Max(0, Math.Min(rows.Count - 1, at + (e.Key == Key.Right ? 1 : -1))); Mark(true); } else if (e.Key == Key.Enter && at < found.Count) { e.Handled = true; Open_(found[at]); } else if ((Keyboard.Modifiers & ModifierKeys.Control) != 0 && e.Key >= Key.D1 && e.Key <= Key.D4) { e.Handled = true; Tab(e.Key - Key.D1); }
        }
        internal void Type(string s) { box.Text = s; } internal int Hits { get { return found.Count; } }
    }
}
