// The full-screen gallery: the desktop shrinks into a card among the others; Customize opens one for editing.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using SD = System.Drawing;

namespace Scenery
{
    /// A spring without overshoot by default, as the iPhone's are described: by how long it takes and how much it bounces.
    sealed class Spring
    {
        public double X, V, To, Response = .42, Damping = .9;
        public Spring(double x) { X = To = x; }
        public void Step(double dt) { double w = 2 * Math.PI / Response; for (double t = 0; t < dt; t += .002) { double h = Math.Min(.002, dt - t); V += (w * w * (To - X) - 2 * Damping * w * V) * h; X += V * h; } if (Still) { X = To; V = 0; } }
        public bool Still { get { return Math.Abs(To - X) < .0004 && Math.Abs(V) < .004; } }
        public void Jump(double x) { X = To = x; V = 0; }
    }

    static class Ui
    {
        public static FontFamily Font(int w) { return new FontFamily(new Uri(Faces.Folder + "\\"), "./#Scenery Text " + w); }
        public static readonly Brush White = Solid(255, 255, 255, 255), Soft = Solid(165, 255, 255, 255), Blue = Solid(255, 10, 132, 255), Red = Solid(255, 255, 69, 58), Yellow = Solid(255, 255, 214, 10);
        public static Brush Solid(byte a, byte r, byte g, byte b) { SolidColorBrush s = new SolidColorBrush(Color.FromArgb(a, r, g, b)); s.Freeze(); return s; }
        public static TextBlock Text(string t, double size, int w, Brush b = null) { return new TextBlock { Text = t, FontFamily = Font(w), FontSize = size, Foreground = b ?? White, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center }; }

        /// The lit edge of a piece of glass.
        public static Brush Rim() { LinearGradientBrush b = new LinearGradientBrush { StartPoint = new Point(.1, 0), EndPoint = new Point(.9, 1) }; b.GradientStops.Add(new GradientStop(Color.FromArgb(190, 255, 255, 255), 0)); b.GradientStops.Add(new GradientStop(Color.FromArgb(40, 255, 255, 255), .4)); b.GradientStops.Add(new GradientStop(Color.FromArgb(30, 255, 255, 255), .62)); b.GradientStops.Add(new GradientStop(Color.FromArgb(125, 255, 255, 255), 1)); b.Freeze(); return b; }

        public static Path Icon(string d, double size, Brush b, double line = 2.2) { return new Path { Data = Geometry.Parse(d), Width = size, Height = size, Stretch = Stretch.Uniform, Stroke = b, StrokeThickness = line, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; }
    }

    /// A button or panel of glass. `Back` is what is behind it, already bent (see Gallery.Bake).
    sealed class Glass : ContentControl
    {
        readonly Border back = new Border(), tint = new Border(), rim = new Border { BorderThickness = new Thickness(1.1), BorderBrush = Ui.Rim() }; readonly ScaleTransform sc = new ScaleTransform(1, 1); public Action Click; public int Mark; bool down; public readonly double R; readonly Grid g = new Grid();
        public Glass(UIElement inside, double r, Action click, string name = null)
        {
            R = r; Click = click; Focusable = click != null; FocusVisualStyle = null; back.CornerRadius = tint.CornerRadius = rim.CornerRadius = new CornerRadius(r); tint.Background = Ui.Solid(46, 255, 255, 255);
            g.Children.Add(back); g.Children.Add(tint); g.Children.Add(inside); g.Children.Add(rim); rim.IsHitTestVisible = false; AddVisualChild(g); AddLogicalChild(g); RenderTransform = sc; RenderTransformOrigin = new Point(.5, .5);
            if (name != null) System.Windows.Automation.AutomationProperties.SetName(this, name); Cursor = click != null ? Cursors.Hand : Cursors.Arrow;
            GotKeyboardFocus += (o, e) => { if (Click != null && InputManager.Current.MostRecentInputDevice is KeyboardDevice) { rim.BorderBrush = Ui.White; rim.BorderThickness = new Thickness(2.5); } }; LostKeyboardFocus += (o, e) => { rim.BorderBrush = Ui.Rim(); rim.BorderThickness = new Thickness(1.1); };
        }
        protected override int VisualChildrenCount { get { return 1; } }
        protected override Visual GetVisualChild(int i) { return g; }
        protected override Size MeasureOverride(Size s) { g.Measure(s); return g.DesiredSize; }
        protected override Size ArrangeOverride(Size s) { g.Arrange(new Rect(s)); return s; }
        public Brush Tint { set { tint.Background = value; } }
        public Brush Back { set { back.Background = value; } }
        void To(double v) { System.Windows.Media.Animation.DoubleAnimation a = new System.Windows.Media.Animation.DoubleAnimation(v, TimeSpan.FromMilliseconds(v == 1 ? 320 : 110)) { EasingFunction = new System.Windows.Media.Animation.BackEase { Amplitude = v == 1 ? .5 : 0, EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut } }; sc.BeginAnimation(ScaleTransform.ScaleXProperty, a); sc.BeginAnimation(ScaleTransform.ScaleYProperty, a); }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { e.Handled = true; if (Click == null) return; down = true; CaptureMouse(); To(1.07); }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { e.Handled = true; if (!down) return; down = false; ReleaseMouseCapture(); To(1); if (new Rect(RenderSize).Contains(e.GetPosition(this))) Click(); }
        protected override void OnKeyDown(KeyEventArgs e) { if (Click != null && (e.Key == Key.Enter || e.Key == Key.Space)) { e.Handled = true; Click(); } else base.OnKeyDown(e); }
    }

    sealed class Card
    {
        public Scene S; public Rectangle Face = new Rectangle { Cursor = Cursors.Hand }; public ImageBrush Fill = new ImageBrush { Stretch = Stretch.Fill }; public TransformGroup T = new TransformGroup(); public ScaleTransform Sc = new ScaleTransform(); public TranslateTransform Tr = new TranslateTransform();
        public Renderer.Places At = new Renderer.Places(); public double PW = 1; public Spring Up = new Spring(0); public int Asked, Shown, Want; public bool Sharp;
        public Card(Scene s) { S = s; Face.Fill = Fill; T.Children.Add(Sc); T.Children.Add(Tr); Face.RenderTransform = T; RenderOptions.SetBitmapScalingMode(Fill, BitmapScalingMode.Linear); }
    }

    public sealed class Gallery : Window
    {
        readonly Store store; readonly Painter painter; readonly Canvas root = new Canvas { ClipToBounds = true, Background = Brushes.Black }, cards = new Canvas(), over = new Canvas(), page = new Canvas();
        readonly List<Card> list = new List<Card>(); readonly Spring zoom = new Spring(0) { Response = .46, Damping = .86 }, pos = new Spring(0) { Response = .44, Damping = .88 }, edit = new Spring(0) { Response = .46, Damping = .92 }; double W, H, Z, px = 1; int cur; TimeSpan last; bool running, leaving;
        readonly Grid bar = new Grid(), top = new Grid(), foot = new Grid(), sheetHost = new Grid(); readonly StackPanel dots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; Glass custom, plus, focus, bin, cancel, done; TextBlock title, filterName; StackPanel filterDots;
        readonly Rectangle boxDate = Box(), boxTime = Box(), boxPills = Box(); readonly Ellipse grip = new Ellipse { Width = 18, Height = 18, Fill = Ui.White, Cursor = Cursors.SizeNS }; Scene before; bool isNew; Glass sheet; string sheetName; readonly TextBlock addText = Ui.Text("+  Add Widgets", 15, 600); readonly DispatcherTimer settle = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) };
        static readonly string[] Filters = { "Natural", "Black & White", "Duotone", "Color Wash" };
        public static readonly string[][] Sky = { new[] { "#FF9A5A", "#5B2A86" }, new[] { "#7FD4FF", "#123A8C" }, new[] { "#F6C1D0", "#8A3B6B" }, new[] { "#B9E4C9", "#1F5B4E" }, new[] { "#F2D48A", "#9C4A1A" }, new[] { "#C9C4FF", "#33307A" }, new[] { "#3A3F4A", "#08090C" }, new[] { "#FF6B5E", "#4A0F1F" } };

        static Rectangle Box() { return new Rectangle { Stroke = Ui.Solid(150, 255, 255, 255), StrokeThickness = 1.5, RadiusX = 14, RadiusY = 14, Fill = Brushes.Transparent, Cursor = Cursors.Hand }; }

        public Gallery(Store s, int slide = 0)
        {
            store = s; quick = slide; System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.SustainedLowLatency; Closed += (o, e) => System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.Interactive; painter = new Painter(s); Title = "Scenery"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; Background = Brushes.Black; WindowStartupLocation = WindowStartupLocation.Manual; UseLayoutRounding = true;
            W = SystemParameters.PrimaryScreenWidth; H = SystemParameters.PrimaryScreenHeight; Left = 0; Top = 0; Width = W; Height = H; px = System.Windows.Forms.Screen.PrimaryScreen.Bounds.Width / W; Content = root;
            root.Children.Add(cards); root.Children.Add(over); root.Children.Add(page); page.Width = W; page.Height = H; page.Background = Brushes.Black; page.Visibility = Visibility.Hidden; Z = H / 1600;
            foreach (Scene x in s.S.Scenes) Insert(list.Count, x); cur = Math.Max(0, s.S.Scenes.FindIndex(x => x.Id == s.Active.Id)); pos.Jump(cur); Chrome();
            settle.Tick += (o, e) => { settle.Stop(); Bake(); };
            Loaded += (o, e) => { if (Rehearsal) { Renderer.Places w1; BitmapSource b1 = App.I.Shown(out w1); if (b1 != null) { Now.Fill.ImageSource = b1; zoom.Jump(1); Place(); } return; } Renderer.Places w0; BitmapSource b0 = App.I.Shown(out w0); if (b0 != null) { Now.Fill.ImageSource = b0; Now.At = w0; Now.PW = b0.PixelWidth; Now.Sharp = true; Place(); Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, (Action)Begin); } else Ask(list[cur], true); if (quick == 0) foreach (Card c in list.ToArray()) Find_(c); };
            SourceInitialized += (o, e) => System.Windows.Interop.HwndSource.FromHwnd(new System.Windows.Interop.WindowInteropHelper(this).Handle).AddHook(Hook);
            Closed += (o, e) => { CompositionTarget.Rendering -= Frame; Task.Run((Action)painter.Free); };
            root.MouseWheel += Wheel; root.MouseLeftButtonDown += Down; root.MouseMove += Move; root.MouseLeftButtonUp += Up; root.LostMouseCapture += (o, e) => drag = 0; PreviewKeyDown += Keys_;
        }

        // ---- pictures

        /// Draw a card again, off this thread. Only the newest wish counts. `sharp`: every pixel of the screen, else half.
        void Ask(Card c, bool sharp)
        {
            if (running && c.Fill.ImageSource != null && drag == 0) { c.Want = Math.Max(c.Want, sharp ? 2 : 1); return; } c.Want = 0; // drawn once things are at rest
            int me = ++c.Asked; Scene s = c.S.Copy(); double k = sharp ? px : Math.Min(px, 1) * .72; int pw = (int)Math.Round(W * k), ph = (int)Math.Round(H * k); Renderer.Places at = new Renderer.Places();
            Task.Run(() =>
            {
                if (me != c.Asked) return null; // a newer wish is already waiting
                Pix p = painter.Draw(s, pw, ph, at); BitmapSource b = BitmapSource.Create(pw, ph, 96, 96, PixelFormats.Bgr32, null, p.B, pw * 4); b.Freeze(); return b;
            }).ContinueWith(t => Dispatcher.BeginInvoke((Action)(() =>
            {
                if (t.IsFaulted) { App.I.Log(t.Exception); return; }
                if (t.Result == null || me < c.Shown) return; c.Shown = me; c.Fill.ImageSource = t.Result; c.At = at; c.PW = pw; c.Sharp = sharp;
                if (!sharp && list.Contains(c)) App.I.Kept[s.Id] = new KeyValuePair<BitmapSource, Renderer.Places>(t.Result, at);
                if (!opened && c == Now) Begin(); else if (quick != 0 && !away) Away(); else if (c == Now && !running) { Place(); settle.Stop(); settle.Start(); }
            })));
        }
        /// The first picture is there: start to move, and have the neighbours drawn.
        void Begin()
        {
            opened = true; foreach (Card o in list.OrderBy(x => Math.Abs(list.IndexOf(x) - cur)).Where(x => x != Now)) { KeyValuePair<BitmapSource, Renderer.Places> k; if (o.Fill.ImageSource == null && App.I.Kept.TryGetValue(o.S.Id, out k)) { o.Fill.ImageSource = k.Key; o.At = k.Value; o.PW = k.Key.PixelWidth; } Ask(o, false); }
            if (quick != 0) { Place(); Away(); return; } zoom.To = 1; Kick();
        }
        /// A swipe on the desktop: draw back a little, slide over, and come forward again.
        void Away() { int i = cur + quick; if (away || i < 0 || i >= list.Count || list[i].Fill.ImageSource == null) return; away = true; zoom.Response = .34; pos.Response = .40; zoom.To = .26; Go(i); }
        int quick; bool away; internal bool Rehearsal;
        bool opened; Card Now { get { return list[cur]; } }

        void Insert(int i, Scene s)
        {
            Card c = new Card(s); c.Face.Width = W; c.Face.Height = H; list.Insert(i, c); cards.Children.Add(c.Face); System.Windows.Automation.AutomationProperties.SetName(c.Face, "Wallpaper");
        }

        /// Bend what is behind every piece of glass on show. Cut from the card's own picture and worked out beside this thread, so nothing stops.
        void Bake()
        {
            if (leaving || !IsLoaded) return; List<Glass> all = new List<Glass>(); Find(over, all); Card c = Now; BitmapSource src = c.Fill.ImageSource as BitmapSource; if (all.Count == 0 || src == null) return; double k = src.PixelWidth / (W * c.Sc.ScaleX);
            foreach (Glass one in all)
            {
                Glass g = one; if (g.Parent is StackPanel && g != sheet && sheet != null) continue; Point a = g.TranslatePoint(new Point(), root); if (g == sheet) a = new Point(Canvas.GetLeft(sheetHost).Equals(double.NaN) ? (W - g.ActualWidth) / 2 : a.X, Canvas.GetTop(sheetHost));
                bool big = g == sheet; int m = (int)((big ? 90 : 34) * k), x = (int)((a.X - c.Tr.X) * k), y = (int)((a.Y - c.Tr.Y) * k), w = (int)(g.ActualWidth * k), h = (int)(g.ActualHeight * k); if (w < 4 || h < 4 || x < 0 || y < 0 || x + w > src.PixelWidth || y + h > src.PixelHeight) continue;
                int cx = Math.Max(0, x - m), cy = Math.Max(0, y - m), cw = Math.Min(src.PixelWidth, x + w + m) - cx, ch = Math.Min(src.PixelHeight, y + h + m) - cy, mark = ++g.Mark; float r = (float)(g.R * k), q = (float)k;
                Task.Run(() =>
                {
                    Pix p = new Pix(cw, ch); src.CopyPixels(new Int32Rect(cx, cy, cw, ch), p.B, cw * 4, 0); Renderer.GlassOver(p, Renderer.RoundRect(x - cx, y - cy, w, h, r), big ? SD.Color.FromArgb(118, 118, 120) : SD.Color.White, big ? .46f : .05f, q * (big ? 16 : Math.Min(14, h / q * .3f)), q * (big ? 30 : 18), (int)(q * (big ? 14 : 4)));
                    byte[] o = new byte[w * h * 4]; for (int j = 0; j < h; j++) Buffer.BlockCopy(p.B, ((y - cy + j) * cw + x - cx) * 4, o, j * w * 4, w * 4); BitmapSource f = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, o, w * 4); f.Freeze(); return f;
                }).ContinueWith(t => Dispatcher.BeginInvoke((Action)(() => { if (t.IsFaulted) App.I.Log(t.Exception); else if (mark == g.Mark) g.Back = new ImageBrush(t.Result) { Stretch = Stretch.Fill }; })));
            }
        }
        static void Find(DependencyObject o, List<Glass> to) { for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) { DependencyObject c = VisualTreeHelper.GetChild(o, i); UIElement u = c as UIElement; if (u != null && (!u.IsVisible || u.Opacity < .05)) continue; Glass g = c as Glass; if (g != null) to.Add(g); else Find(c, to); } }

        // ---- motion

        void Kick() { if (running) return; running = true; last = TimeSpan.Zero; CompositionTarget.Rendering += Frame; }

        void Frame(object o, EventArgs e)
        {
            TimeSpan t = ((RenderingEventArgs)e).RenderingTime; double dt = last == TimeSpan.Zero ? 1 / 60.0 : Math.Min(.05, (t - last).TotalSeconds); if (last != TimeSpan.Zero && t == last) return; last = t;
            zoom.Step(dt); pos.Step(dt); edit.Step(dt); foreach (Card c in list) c.Up.Step(dt); Place();
            if (away && !leaving && Math.Abs(pos.To - pos.X) < .30) Choose();
            if (leaving && zoom.X < .003 && pos.Still) { CompositionTarget.Rendering -= Frame; App.I.Refresh(() => Close()); return; }
            if (zoom.Still && pos.Still && edit.Still && list.All(c => c.Up.Still)) { CompositionTarget.Rendering -= Frame; running = false; foreach (Card c in list.Where(x => x.Want > 0).OrderByDescending(x => x == Now).ToArray()) Ask(c, c.Want == 2); settle.Stop(); settle.Start(); }
        }

        const double Small = .70, Editing = 1;
        double Scale { get { double z = 1 + (Small - 1) * zoom.X; return z + (Editing - Small) * edit.X * zoom.X; } }

        void Place()
        {
            double s = Scale, step = W * Small + H * .028 + (W * .5) * edit.X, lift = 0;
            for (int i = 0; i < list.Count; i++)
            {
                Card c = list[i]; double d = i - pos.X, k = s, x = W / 2 + d * (step + (1 - zoom.X) * W * .45) - W * k / 2, y = H / 2 + lift - H * k / 2 + c.Up.X;
                bool on = x < W && x + W * k > 0; c.Face.Visibility = on ? Visibility.Visible : Visibility.Hidden; if (!on) continue;
                c.Sc.ScaleX = c.Sc.ScaleY = k; c.Tr.X = x; c.Tr.Y = y; c.Face.RadiusX = c.Face.RadiusY = H * .056 * zoom.X * (1 - edit.X) / k; c.Face.Opacity = Math.Abs(d) < .5 ? 1 : 1 - edit.X * .7; Panel.SetZIndex(c.Face, i == cur ? 2 : 1);
            }
            double g = Math.Max(0, zoom.X * 1.6 - .6) * (1 - edit.X), v = Math.Max(0, edit.X * 1.6 - .6) * zoom.X; bar.Opacity = g; bar.IsHitTestVisible = g > .6; bar.Visibility = g > .01 ? Visibility.Visible : Visibility.Hidden;
            top.Opacity = foot.Opacity = v; top.Visibility = foot.Visibility = v > .01 ? Visibility.Visible : Visibility.Hidden; top.IsHitTestVisible = foot.IsHitTestVisible = v > .6;
            bin.Opacity = Math.Min(1, Math.Max(0, -Now.Up.X / 70 - .3)); bin.Visibility = bin.Opacity > .02 ? Visibility.Visible : Visibility.Hidden; Canvas.SetTop(bin, H * .5 + H * s / 2 - 84);
            title.Text = Now.S.Kind == "shuffle" ? "PHOTO SHUFFLE" : Now.S.Kind == "colour" ? "COLOR" : Now.S.Kind == "silk" ? "SILK" : Now.S.Kind == "glow" ? "GLOW" : Now.S.Kind.ToUpperInvariant(); Boxes(v);
        }

        void Boxes(double v)
        {
            Card c = Now; double k = c.Sc.ScaleX * W / c.PW; System.Drawing.RectangleF[] r = { c.At.Date, c.At.Time, c.At.Widgets }; Rectangle[] b = { boxDate, boxTime, boxPills };
            for (int i = 0; i < 3; i++) { b[i].Visibility = v > .01 && !brushing ? Visibility.Visible : Visibility.Hidden; b[i].Opacity = v; if (r[i].Width < 1) continue; b[i].Width = r[i].Width * k; b[i].Height = r[i].Height * k; Canvas.SetLeft(b[i], c.Tr.X + r[i].X * k); Canvas.SetTop(b[i], c.Tr.Y + r[i].Y * k); }
            addText.Visibility = Now.S.Widgets.Count == 0 ? boxPills.Visibility : Visibility.Hidden; addText.Opacity = v * .9; if (!double.IsNaN(boxPills.Width)) { addText.Width = boxPills.Width; Canvas.SetLeft(addText, Canvas.GetLeft(boxPills)); Canvas.SetTop(addText, Canvas.GetTop(boxPills) + boxPills.Height / 2 - 9); }
            double th = Math.Max(1.5, 5 * Z); boxTime.Stroke = Ui.Solid(sheetName == "font" ? (byte)105 : (byte)85, 255, 255, 255); boxTime.StrokeThickness = th; boxDate.StrokeThickness = boxPills.StrokeThickness = th * .7; foreach (Rectangle q in b) q.RadiusX = q.RadiusY = 28 * Z; boxDate.Opacity = boxPills.Opacity = sheetName == "font" ? 0 : v; foot.Opacity = sheetName != null ? 0 : v; grip.Visibility = Scene.Stretches(c.S) ? boxTime.Visibility : Visibility.Hidden; grip.Opacity = v; Canvas.SetLeft(grip, Canvas.GetLeft(boxTime) + boxTime.Width - 12); Canvas.SetTop(grip, Canvas.GetTop(boxTime) + boxTime.Height - 12);
        }

        // ---- buttons

        static Brush Dark() { LinearGradientBrush b = new LinearGradientBrush(Color.FromRgb(22, 22, 23), Color.FromRgb(40, 40, 42), 90); b.Freeze(); return b; }
        static Grid Pad(UIElement e, double w, double h) { Grid g = new Grid { MinWidth = w, Height = h }; g.Children.Add(e); return g; }
        static TextBlock Label(string t, double side) { TextBlock b = Ui.Text(t, 17, 600); b.Margin = new Thickness(side, 0, side, 0); return b; }

        void Chrome()
        {
            bar.Width = W; bar.Height = H; over.Children.Add(bar); bar.Background = null;
            double q = H / 1280; title = Ui.Text("", 21.5 * q, 500); title.VerticalAlignment = VerticalAlignment.Top; title.Margin = new Thickness(0, 129 * q, 0, 0); bar.Children.Add(title); Brush dark = Dark();
            Grid ct = new Grid { Width = 273 * q, Height = 82 * q }; ct.Children.Add(Ui.Text("Customize", 23.5 * q, 600)); custom = new Glass(ct, 41 * q, Edit, "Customize") { Tint = dark }; custom.HorizontalAlignment = HorizontalAlignment.Center; custom.VerticalAlignment = VerticalAlignment.Top; custom.Margin = new Thickness(0, 1149 * q, 0, 0); bar.Children.Add(custom);
            Grid pt = new Grid { Width = 82 * q, Height = 82 * q }; pt.Children.Add(Ui.Icon("M0,8 L16,8 M8,0 L8,16", 24 * q, Ui.White, 3.6 * q)); plus = new Glass(pt, 41 * q, Add, "Add wallpaper") { Tint = dark }; plus.HorizontalAlignment = HorizontalAlignment.Left; plus.VerticalAlignment = VerticalAlignment.Top; plus.Margin = new Thickness(W / 2 + (136.5 + 26) * q, 1149 * q, 0, 0); bar.Children.Add(plus);
            dots.VerticalAlignment = VerticalAlignment.Top; dots.Margin = new Thickness(0, 1118 * q - 12, 0, 0); dots.Height = 24; bar.Children.Add(dots);
            StackPanel fp = new StackPanel { Orientation = Orientation.Horizontal, Height = 50 * q, Width = 122 * q }; FrameworkElement ln = Ui.Icon("M7,10 L10,7 M6,7.5 L3.2,10.3 A2.6,2.6 0 0 0 6.8,13.9 L9.6,11.1 M7.4,5.9 L10.2,3.1 A2.6,2.6 0 0 1 13.9,6.8 L11.1,9.6", 17 * q, Ui.White, 1.9 * q); ln.Margin = new Thickness(20 * q, 0, 8 * q, 0); fp.Children.Add(ln); fp.Children.Add(Ui.Text("Focus", 19 * q, 600));
            focus = new Glass(fp, 25 * q, () => { try { System.Diagnostics.Process.Start("ms-settings:focus"); } catch (Exception e) { App.I.Log(e); } Choose(); }, "Focus") { Tint = Ui.Solid(40, 255, 255, 255) }; focus.HorizontalAlignment = HorizontalAlignment.Center; focus.VerticalAlignment = VerticalAlignment.Top; focus.Margin = new Thickness(0, 985 * q, 0, 0); bar.Children.Add(focus);
            bin = new Glass(Pad(Ui.Icon("M2,4 L16,4 M6.5,4 L6.5,1.5 L11.5,1.5 L11.5,4 M3.5,4 L4.5,18 L13.5,18 L14.5,4 M7.3,7.5 L7.6,14.5 M10.7,7.5 L10.4,14.5", 24, Ui.White), 60, 60), 30, Delete, "Delete this wallpaper") { Tint = Ui.Solid(225, 255, 69, 58) }; Canvas.SetLeft(bin, W / 2 - 30); over.Children.Insert(0, bin);

            top.Width = W; over.Children.Add(top); cancel = new Glass(Pad(Label("Cancel", 22), 0, 44), 22, () => Leave(false)); cancel.HorizontalAlignment = HorizontalAlignment.Left; done = new Glass(Pad(Label("Done", 24), 0, 44), 22, () => Leave(true)) ; done.HorizontalAlignment = HorizontalAlignment.Right;
            cancel.Margin = done.Margin = new Thickness(44, 34, 44, 0); top.Children.Add(cancel); top.Children.Add(done);
            addText.IsHitTestVisible = false; over.Children.Add(addText); foreach (Rectangle r in new[] { boxDate, boxTime, boxPills }) over.Children.Add(r); over.Children.Add(grip);
            boxDate.MouseLeftButtonDown += (o, e) => { e.Handled = true; Font(); }; boxTime.MouseLeftButtonDown += (o, e) => { e.Handled = true; Font(); }; boxPills.MouseLeftButtonDown += (o, e) => { e.Handled = true; Pills(); };
            double g0 = 0, s0 = 1; grip.MouseLeftButtonDown += (o, e) => { e.Handled = true; g0 = e.GetPosition(root).Y; s0 = Now.S.Stretch; grip.CaptureMouse(); };
            grip.MouseMove += (o, e) => { if (!grip.IsMouseCaptured) return; Now.S.Stretch = Math.Max(1, Math.Min(Math.Min(4, .60 / Now.S.Size), s0 + (e.GetPosition(root).Y - g0) / (H * Now.S.Size * Scale))); Ask(Now, false); };
            grip.MouseLeftButtonUp += (o, e) => { grip.ReleaseMouseCapture(); Ask(Now, true); };

            foot.Width = W; foot.Height = 70; Canvas.SetTop(foot, H - 84); over.Children.Add(foot);
            Glass pic = new Glass(Pad(Ui.Icon("M1,3 L21,3 L21,18 L1,18 Z M1,14.5 L7,9 L12.5,14.5 L15.5,11.8 L21,16.5 M14.6,7.6 A1.5,1.5 0 1 0 14.7,7.6", 23, Ui.White, 2), 50, 50), 25, Replace, "Choose photo"), more = new Glass(Pad(Ui.Icon("M1,1 L1.01,1 M8,1 L8.01,1 M15,1 L15.01,1", 20, Ui.White, 4.2), 50, 50), 25, More, "More options");
            pic.HorizontalAlignment = HorizontalAlignment.Left; more.HorizontalAlignment = HorizontalAlignment.Right; pic.VerticalAlignment = more.VerticalAlignment = VerticalAlignment.Center; pic.Margin = more.Margin = new Thickness(44, 0, 44, 0); foot.Children.Add(pic); foot.Children.Add(more);
            StackPanel f = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; filterName = Ui.Text("", 15, 600); filterDots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; f.Children.Add(filterName); f.Children.Add(filterDots); foot.Children.Add(f);
            over.Children.Add(sheetHost); Dots(); FilterText();
        }

        static Ellipse Dot(bool on, Action a) { Ellipse e = new Ellipse { Width = 8, Height = 8, Margin = new Thickness(5, 8, 5, 8), Fill = on ? Ui.White : Ui.Solid(90, 255, 255, 255), Cursor = Cursors.Hand }; e.MouseLeftButtonDown += (o, x) => { x.Handled = true; a(); }; return e; }
        void Dots()
        {
            // ten at most; those at an end that goes on are smaller
            dots.Children.Clear(); int n = list.Count, from = Math.Max(0, Math.Min(cur - 5, n - 12)), to = Math.Min(n, from + 12); double q = H / 1280;
            for (int i = from; i < to; i++) { int k = i; double z = (i == from && from > 0) || (i == to - 1 && to < n) ? 5 : (i == from + 1 && from > 0) || (i == to - 2 && to < n) ? 8 : 10.5; Ellipse e = Dot(i == cur, () => Go(k)); e.Width = e.Height = z * q; e.Margin = new Thickness((24.4 - z) / 2 * q, 0, (24.4 - z) / 2 * q, 0); e.VerticalAlignment = VerticalAlignment.Center; dots.Children.Add(e); }
        }
        void FilterText() { filterName.Text = Filters[Now.S.Filter]; filterDots.Children.Clear(); for (int i = 0; i < 4; i++) { int k = i; filterDots.Children.Add(Dot(i == Now.S.Filter, () => Filter(k))); } }
        void Filter(int k) { if (Now.S.Kind != "photo" && k > 1) k = 0; Now.S.Filter = (k + 4) % 4; if (Now.S.Filter == 2 && Now.S.ColorA == "#3A6EA5") { Now.S.ColorA = "#E8A33D"; Now.S.ColorB = "#15202B"; } FilterText(); Ask(Now, true); settle.Stop(); settle.Interval = TimeSpan.FromMilliseconds(450); settle.Start(); }

        void Go(int i)
        {
            i = Math.Max(0, Math.Min(list.Count - 1, i)); Now.Up.To = 0; bool moved = i != cur; cur = i; pos.To = i;
            if (moved) { Dots(); if (!Now.Sharp) Ask(Now, true); } Kick();
        }

        /// Put the chosen one on the desktop and grow it back to the whole screen.
        void Choose() { if (leaving || edit.To > 0) return; leaving = true; Now.Up.To = 0; if (store.S.Active != Now.S.Id || !store.S.On) { store.S.Active = Now.S.Id; store.S.On = true; store.Save(); } zoom.To = 0; zoom.Response = .40; zoom.Damping = 1; Kick(); }

        void Delete()
        {
            if (list.Count == 1) { Now.Up.To = 0; Kick(); return; }
            Ask_("Delete This Wallpaper?", "Its picture in Scenery is removed. Your original photo is not touched.", "Delete", () =>
            {
                Card c = Now; cards.Children.Remove(c.Face); list.Remove(c); store.S.Scenes.Remove(c.S); cur = Math.Min(cur, list.Count - 1); if (store.S.Active == c.S.Id) { store.S.Active = Now.S.Id; App.I.Refresh(); } store.Save(); pos.Jump(cur + .6); pos.To = cur; Dots(); if (!Now.Sharp) Ask(Now, true); Kick();
            });
        }

        // ---- editing

        void Edit() { if (edit.To > 0 || leaving) return; bool ar0 = Now.S.Digits == "arabic"; Task.Run(() => { foreach (string f in Faces.Ids) Sample(f, ar0); }); before = Now.S.Copy(); edit.To = 1; Now.Up.To = 0; FilterText(); if (!Now.Sharp) Ask(Now, true); Kick(); }

        void Leave(bool keep)
        {
            if (edit.To < .5) return; if (brushing) { Brush_(false, keep); return; } CloseSheet();
            if (!keep && isNew) { Card c = Now; cards.Children.Remove(c.Face); list.Remove(c); cur = Math.Max(0, cur - 1); isNew = false; edit.To = 0; Dots(); pos.To = cur; Kick(); return; }
            if (!keep) { Now.S = before; if (!running) Ask(Now, true); else Now.Want = 2; }
            else { store.S.Scenes = list.Select(c => c.S).ToList(); store.Save(); if (Now.S.Id == store.S.Active) App.I.Refresh(); }
            isNew = false; edit.To = 0; Kick();
        }

        void New(Scene s) { CloseSheet(); ClosePage(); Insert(cur + 1, s); Go(cur + 1); isNew = true; Ask(Now, true); Edit(); Find_(Now); }

        static string Pick()
        {
            Microsoft.Win32.OpenFileDialog d = new Microsoft.Win32.OpenFileDialog { Title = "Choose a photo", Filter = "Photos|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.tif;*.tiff", InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures) };
            return d.ShowDialog(App.I.Window) == true ? d.FileName : null;
        }
        string Photo() { string f = Pick(); if (f == null) return null; try { return store.Import(f); } catch (Exception e) { App.I.Log(e); Ask_("Couldn\u2019t Open This Photo", "Choose a JPEG, PNG, BMP, GIF or TIFF picture.", null, null); return null; } }
        void Replace() { string n = Photo(); if (n == null) return; Scene s = Now.S; s.Kind = "photo"; s.Image = n; s.Mask = null; s.Zoom = 1; s.PanX = s.PanY = 0; Ask(Now, true); Find_(Now); }
        void Find_(Card c)
        {
            Scene s = c.S; if (s.Kind == "shuffle") { Shuffle(c, 0); return; } string img = s.Image; if (s.Kind != "photo" || s.Mask != null) return;
            App.I.FindSubject(img, m => { if (m == null || c.S.Image != img) return; c.S.Mask = m; if (before != null && before.Id == c.S.Id && before.Image == img) before.Mask = m; if (IsLoaded) Ask(c, true); else if (c.S.Id == store.S.Active) App.I.Refresh(); if (store.S.Scenes.Contains(c.S)) store.Save(); });
        }
        void Shuffle(Card c, int i) { Scene s = c.S; if (i >= s.Photos.Count) { if (store.S.Scenes.Contains(s)) store.Save(); if (IsLoaded) Ask(c, true); return; } while (s.Masks.Count <= i) s.Masks.Add(null); if (s.Masks[i] != null) { Shuffle(c, i + 1); return; } App.I.FindSubject(s.Photos[i], m => { s.Masks[i] = m; Shuffle(c, i + 1); }); }

        // ---- sheets

        void Show(string name, string head, UIElement inside, double w, double round = 34)
        {
            sheetHost.Children.Clear(); sheetName = name; if (head == null) { Put(new Glass(inside, round, null) { Width = w }); return; } StackPanel p = new StackPanel { Margin = new Thickness(26, 18, 26, 24) }; Grid h = new Grid { Height = 40, Margin = new Thickness(0, 0, 0, 12) };
            TextBlock t = Ui.Text(head, 18, 600); h.Children.Add(t); Grid x = new Grid { Width = 32, Height = 32, HorizontalAlignment = HorizontalAlignment.Right, Cursor = Cursors.Hand, Background = Brushes.Transparent }; x.Children.Add(new Ellipse { Fill = Ui.Solid(50, 255, 255, 255) }); x.Children.Add(Ui.Icon("M0,0 L10,10 M10,0 L0,10", 11, Ui.White, 2.2)); x.MouseLeftButtonDown += (o, e) => { e.Handled = true; CloseSheet(); }; h.Children.Add(x);
            p.Children.Add(h); p.Children.Add(inside); Put(new Glass(p, 34, null) { Width = w });
        }
        void Put(Glass g)
        {
            sheet = g; g.Tint = Ui.Solid(12, 255, 255, 255); g.Back = Ui.Solid(235, 90, 90, 92); sheetHost.Children.Add(sheet); sheetHost.Width = W; sheet.HorizontalAlignment = HorizontalAlignment.Center;
            sheet.Measure(new Size(W, H)); double y = H - sheet.DesiredSize.Height - 15 * Z; Canvas.SetTop(sheetHost, y); TranslateTransform m = new TranslateTransform(0, 0); sheetHost.RenderTransform = m; UpdateLayout(); Bake(); Boxes(edit.X);
            m.BeginAnimation(TranslateTransform.YProperty, new System.Windows.Media.Animation.DoubleAnimation(H - y, 0, TimeSpan.FromMilliseconds(420)) { EasingFunction = new System.Windows.Media.Animation.QuinticEase() });
        }
        void CloseSheet() { sheetHost.Children.Clear(); sheet = null; sheetName = null; Boxes(edit.X * zoom.X); }

        static Border Tile(UIElement e, double w, double h, bool on, Action a) { Border b = new Border { Width = w, Height = h, CornerRadius = new CornerRadius(16), Background = Ui.Solid(on ? (byte)70 : (byte)28, 255, 255, 255), BorderBrush = on ? Ui.White : Brushes.Transparent, BorderThickness = new Thickness(2), Margin = new Thickness(5), Child = e, Cursor = Cursors.Hand }; b.MouseLeftButtonDown += (o, x) => { x.Handled = true; a(); }; return b; }

        static readonly Dictionary<string, ImageSource> samples = new Dictionary<string, ImageSource>();
        static ImageSource Sample(string face, bool arabic)
        {
            lock (samples) { ImageSource have; if (samples.TryGetValue(face + arabic, out have)) return have; }
            Scene s = new Scene { Face = face, Weight = 560, Size = .34, Stretch = 1, Digits = arabic ? "arabic" : "latin" }; Shape c = Renderer.Clock("12", s, 400, 190); byte[] b = new byte[c.W * c.H * 4]; for (int i = 0; i < c.A.Length; i++) { byte v = (byte)(c.A[i] * 255); b[i * 4] = b[i * 4 + 1] = b[i * 4 + 2] = b[i * 4 + 3] = v; }
            BitmapSource r = BitmapSource.Create(c.W, c.H, 96, 96, PixelFormats.Pbgra32, null, b, c.W * 4); r.Freeze(); lock (samples) samples[face + arabic] = r; return r;
        }

        static void At(Canvas c, UIElement e, double x, double y) { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); c.Children.Add(e); }

        /// Font & Color, in the iPhone screenshot's own measures: a panel of 708 by 755 points of a picture 1600 high.
        void Font()
        {
            if (sheetName == "font") return; Canvas c = new Canvas { Width = 708, Height = 755, ClipToBounds = true }; double ox = 14, oy = 830;
            Grid globe = new Grid { Width = 60, Height = 60, Background = Brushes.Transparent, Cursor = Cursors.Hand }; globe.Children.Add(Ui.Icon("M0,17 A17,17 0 1 1 34,17 A17,17 0 1 1 0,17 M0,17 L34,17 M17,0 L17,34 M17,0 C5,8 5,26 17,34 M17,0 C29,8 29,26 17,34 M3,8 C10,12 24,12 31,8 M3,26 C10,22 24,22 31,26", 36, Ui.White, 2.6)); At(c, globe, 82 - ox - 30, 898 - oy - 30); System.Windows.Automation.AutomationProperties.SetName(globe, "Numerals");
            TextBlock t = Ui.Text("Font & Color", 28, 500); t.Width = 708; At(c, t, 0, 898 - oy - 18);
            Canvas style = new Canvas { Width = 60, Height = 60, Background = Brushes.Transparent, Cursor = Cursors.Hand }; System.Windows.Automation.AutomationProperties.SetName(style, "Tall or short clock"); At(style, new Border { Width = 36, Height = 10, CornerRadius = new CornerRadius(5), BorderBrush = Ui.White, BorderThickness = new Thickness(2.6) }, 12, 12); At(style, new Border { Width = 36, Height = 18, CornerRadius = new CornerRadius(5), Background = Ui.White }, 12, 27); At(c, style, 654 - ox - 30, 896 - oy - 29);
            StackPanel faces = new StackPanel { Orientation = Orientation.Horizontal }, colours = new StackPanel { Orientation = Orientation.Horizontal }; ScrollViewer fs = Side(faces, 708, 130), cs = Side(colours, 708, 90); At(c, fs, 0, 1021 - oy - 65); At(c, cs, 0, 1288 - oy - 45);
            Action fill = null; fill = () =>
            {
                faces.Children.Clear(); bool ar = Now.S.Digits == "arabic"; style.Visibility = Scene.Stretches(Now.S) ? Visibility.Visible : Visibility.Hidden; Boxes(edit.X * zoom.X); foreach (string id in Faces.Ids)
                {
                    string k = id; Border b = new Border { Width = 140, Height = 114, CornerRadius = new CornerRadius(20), BorderThickness = new Thickness(5), BorderBrush = Now.S.Face == k ? Ui.Solid(75, 255, 255, 255) : Brushes.Transparent, Background = Brushes.Transparent, Margin = new Thickness(k == "sf" ? 63 : 32, 0, 0, 0), Cursor = Cursors.Hand, Child = new Image { Source = Sample(k, ar), Stretch = Stretch.None } }; System.Windows.Automation.AutomationProperties.SetName(b, k);
                    b.MouseLeftButtonUp += (o, e) => { if (slid) return; Now.S.Face = k; fill(); Ask(Now, true); }; faces.Children.Add(b);
                }
                colours.Children.Clear(); foreach (string ink in new[] { "auto", "#FFFFFF", "#8FE4FC", "#B0CDFF", "#DCCBFD", "#E296FC", "#F7A9C4", "#FF9F9A", "#FFC38A", "#FFE58A", "#C5EE95", "#8FE8C4", "#1C1C1E" })
                {
                    string k = ink; bool on = Now.S.Ink == k; Grid g = new Grid { Width = 80, Height = 80, Background = Brushes.Transparent, Margin = new Thickness(k == "auto" ? 54 : 24, 0, 0, 0), Cursor = Cursors.Hand }; double n = on ? 54 : 62; g.Children.Add(new Ellipse { Width = n, Height = n, Fill = k == "auto" ? (Brush)new LinearGradientBrush(Color.FromRgb(98, 152, 186), Color.FromRgb(164, 205, 150), 55) : (Brush)new BrushConverter().ConvertFromString(k), Stroke = k == "#FFFFFF" || k == "#1C1C1E" ? Ui.Solid(110, 90, 90, 90) : null, StrokeThickness = 1 }); if (on) g.Children.Add(new Ellipse { Width = 78, Height = 78, Stroke = Ui.White, StrokeThickness = 5 });
                    g.MouseLeftButtonUp += (o, e) => { if (slid) return; Now.S.Ink = k; fill(); Ask(Now, true); }; colours.Children.Add(g);
                }
            }; fill();
            globe.MouseLeftButtonDown += (o, e) => { e.Handled = true; Now.S.Digits = Now.S.Digits == "arabic" ? "latin" : "arabic"; fill(); Ask(Now, true); };
            style.MouseLeftButtonDown += (o, e) => { e.Handled = true; bool tall = Now.S.Stretch > 1.12; Now.S.Stretch = tall ? 1 : 2.77; Now.S.Size = tall ? .103 : .1455; Ask(Now, true); };
            Slide w = new Slide(100, 900, Now.S.Weight, v => { Now.S.Weight = (int)v; Ask(Now, false); }, () => Ask(Now, true)) { Width = 590, Height = 60 }; System.Windows.Automation.AutomationProperties.SetName(w, "Weight"); At(c, w, 73 - ox, 1136 - oy - 30); At(c, new Rectangle { Width = 622, Height = 1.5, Fill = Ui.Solid(38, 255, 255, 255) }, 57 - ox, 1207 - oy);
            Slide n2 = new Slide(0, 1, Now.S.Tone, v => { Now.S.Tone = v; Ask(Now, false); }, () => Ask(Now, true), true) { Width = 590, Height = 60 }; System.Windows.Automation.AutomationProperties.SetName(n2, "Color strength"); At(c, n2, 73 - ox, 1399 - oy - 30);
            Segments g2 = new Segments(new[] { "Glass", "Solid" }, Now.S.Glass ? 0 : 1, i => { Now.S.Glass = i == 0; Ask(Now, true); }) { Width = 460, Height = 72 }; At(c, g2, 138 - ox, 1511 - oy - 36);
            c.LayoutTransform = new ScaleTransform(Z, Z); Show("font", null, c, 708 * Z, 105 * Z);
        }
        bool slid;
        /// A strip that is pushed sideways with the mouse or its wheel, without bars.
        ScrollViewer Side(UIElement e, double w, double h)
        {
            ScrollViewer v = new ScrollViewer { Width = w, Height = h, Content = e, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false, Background = Brushes.Transparent }; double x0 = 0, o0 = 0; bool d = false;
            v.PreviewMouseLeftButtonDown += (o, a) => { d = true; slid = false; x0 = a.GetPosition(v).X; o0 = v.HorizontalOffset; }; v.PreviewMouseMove += (o, a) => { if (!d || a.LeftButton != MouseButtonState.Pressed) { d = false; return; } double m = a.GetPosition(v).X - x0; if (Math.Abs(m) > 6) slid = true; if (slid) v.ScrollToHorizontalOffset(o0 - m); }; v.PreviewMouseLeftButtonUp += (o, a) => d = false; v.MouseLeftButtonDown += (o, a) => a.Handled = true; v.MouseLeftButtonUp += (o, a) => a.Handled = true;
            v.PreviewMouseWheel += (o, a) => { if (v.ScrollableWidth < 1) return; a.Handled = true; v.ScrollToHorizontalOffset(v.HorizontalOffset - a.Delta * .8); }; strips.RemoveAll(q => !q.IsLoaded && strips.Count > 4); strips.Add(v); return v;
        }

        static Grid Line(string a, string b, UIElement right) { Grid g = new Grid { MinHeight = 54 }; StackPanel s = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; TextBlock t = Ui.Text(a, 16, 500); t.HorizontalAlignment = HorizontalAlignment.Left; s.Children.Add(t); if (b != null) { TextBlock u = Ui.Text(b, 13, 400, Ui.Soft); u.HorizontalAlignment = HorizontalAlignment.Left; u.Margin = new Thickness(0, 3, 0, 0); s.Children.Add(u); } g.Children.Add(s); ((FrameworkElement)right).HorizontalAlignment = HorizontalAlignment.Right; ((FrameworkElement)right).VerticalAlignment = VerticalAlignment.Center; g.Children.Add(right); return g; }

        void Pills()
        {
            if (sheetName == "pills") return; StackPanel p = new StackPanel(); string[] id = { "prayer", "world", "battery" }, name = { "Prayer Times", "World Clock", "Battery" }, say = { "Worked out on this computer for the city below", "The time in another city", "How full this laptop is" };
            for (int i = 0; i < 3; i++) { string k = id[i]; p.Children.Add(Line(name[i], say[i], new Switch(Now.S.Widgets.Contains(k), v => { if (v) Now.S.Widgets.Add(k); else Now.S.Widgets.Remove(k); Ask(Now, true); }))); }
            p.Children.Add(Line("Prayer City", null, Cities(() => Now.S.City, v => Now.S.City = v))); p.Children.Add(Line("Clock City", null, Cities(() => Now.S.City2, v => Now.S.City2 = v))); p.Children.Add(Line("Hijri Date", "Beside the date at the top", new Switch(Now.S.Hijri, v => { Now.S.Hijri = v; Ask(Now, true); }))); Show("pills", "Widgets", p, 500);
        }
        UIElement Cities(Func<string> get, Action<string> set)
        {
            StackPanel s = new StackPanel { Orientation = Orientation.Horizontal }; TextBlock t = Ui.Text(get(), 16, 500); t.Width = 110; Action<int> go = d => { int i = Array.FindIndex(City.All, c => c.Name == get()); i = (i + d + City.All.Length) % City.All.Length; set(City.All[i].Name); t.Text = get(); Ask(Now, true); };
            s.Children.Add(new Glass(Pad(Ui.Icon("M6,0 L0,6 L6,12", 12, Ui.White), 34, 34), 17, () => go(-1), "Previous city")); s.Children.Add(t); s.Children.Add(new Glass(Pad(Ui.Icon("M0,0 L6,6 L0,12", 12, Ui.White), 34, 34), 17, () => go(1), "Next city")); return s;
        }

        void More()
        {
            StackPanel p = new StackPanel(); Scene s = Now.S; bool photo = s.Kind == "photo";
            if (photo) { p.Children.Add(Line("Depth Effect", s.Mask == null ? "No subject was found; paint it yourself below" : "The subject stands in front of the clock", new Switch(s.Depth && s.Mask != null, v => { s.Depth = v; if (v && s.Mask == null) Brush_(true, true); else Ask(Now, true); }))); p.Children.Add(Line(s.Mask == null ? "Choose the Subject" : "Change the Subject", "If the automatic one is not right, paint over it", new Glass(Pad(Label("Paint", 18), 0, 36), 18, () => Brush_(true, true)))); }
            p.Children.Add(Line("Blur", "Soften the wallpaper behind the clock", new Switch(s.Blur, v => { s.Blur = v; Ask(Now, true); })));
            p.Children.Add(Line("Clock Size", null, new Slide(.08, .30, s.Size, v => { s.Size = v; s.Stretch = Math.Min(s.Stretch, Math.Max(1, .60 / v)); Ask(Now, false); }, () => Ask(Now, true)) { Width = 220 }));
            if (s.Kind == "emoji") { TextBox eb = new TextBox { Text = s.Emoji, Width = 220, FontSize = 22, FontFamily = new FontFamily("Segoe UI Emoji"), Background = Ui.Solid(40, 255, 255, 255), Foreground = Ui.White, BorderThickness = new Thickness(0), Padding = new Thickness(8, 4, 8, 4), CaretBrush = Ui.White }; eb.TextChanged += (o, e) => { s.Emoji = eb.Text; Ask(Now, true); }; p.Children.Add(Line("Emoji", "Win + . opens the emoji panel", eb)); }
            if ((!photo && s.Kind != "shuffle") || s.Filter > 1) { StackPanel c = new StackPanel { Orientation = Orientation.Horizontal }; foreach (string[] q in Sky) { string[] k = q; c.Children.Add(Round(k, 32, () => { s.ColorA = k[0]; s.ColorB = k[1]; Ask(Now, true); })); } p.Children.Add(Line("Color", null, c)); }
            Show("more", "Wallpaper", p, 540);
        }

        static Ellipse Round(string[] c, double n, Action a) { Ellipse e = new Ellipse { Width = n, Height = n, Margin = new Thickness(4), Cursor = Cursors.Hand, Stroke = Ui.Solid(80, 255, 255, 255), Fill = new LinearGradientBrush((Color)ColorConverter.ConvertFromString(c[0]), (Color)ColorConverter.ConvertFromString(c[1]), 90) }; e.MouseLeftButtonDown += (o, x) => { x.Handled = true; a(); }; return e; }

        /// Add New Wallpaper: the black page of the screenshots, its measures kept, as wide as the screen.
        void Add()
        {
            if (page.IsVisible) return; double M = Math.Max(70, W * .07); page.Children.Clear(); StackPanel p = new StackPanel { Width = W }; ScrollViewer v = new ScrollViewer { Width = W, Height = H, Content = p, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false }; page.Children.Add(v); int tag = ++pageTurn;
            StackPanel icons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(M, 162 * Z, 0, 0) }; p.Children.Add(icons);
            icons.Children.Add(Big("Photos", Petals(), () => { string n = Photo(); if (n != null) New(new Scene { Image = n }); })); icons.Children.Add(Big("Photo Shuffle", Cards(), Many)); icons.Children.Add(Big("Playground", Orb(), () => { Random r = new Random(); string[] q = Sky[r.Next(Sky.Length)]; New(new Scene { Kind = "silk", ColorA = q[0], ColorB = q[1], Seed = r.Next(1, 99999) }); }));
            Canvas em = new Canvas { Width = 130, Height = 130 }; foreach (object[] q in new[] { new object[] { "\U0001F3BE", 22.0, 14.0, 46 }, new object[] { "\U0001F600", 54.0, 58.0, 62 } }) At(em, new Image { Source = Bits(Art.Emoji((string)q[0], (int)q[3] * 2)), Width = (int)q[3], Height = (int)q[3] }, (double)q[1], (double)q[2]); icons.Children.Add(Big("Emoji", em, () => New(new Scene { Kind = "emoji", Emoji = "\U0001F33A\U0001F600\U0001F3BE", ColorA = "#3A3F4A", ColorB = "#101216" })));
            Ellipse wheel = new Ellipse { Width = 92, Height = 92, Fill = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromRgb(40, 220, 190), 0), new GradientStop(Color.FromRgb(60, 120, 255), .4), new GradientStop(Color.FromRgb(190, 80, 255), .7), new GradientStop(Color.FromRgb(255, 90, 130), 1) }, 60) }; icons.Children.Add(Big("Color", wheel, () => New(new Scene { Kind = "colour", ColorA = Sky[1][0], ColorB = Sky[1][1] })));
            List<KeyValuePair<Image, Scene>> todo = new List<KeyValuePair<Image, Scene>>(); string[] mine = Pictures(); if (mine.Length > 0) { Head(p, M, "Featured", null); WrapPanel w = new WrapPanel { Margin = new Thickness(M - 15 * Z, 0, M - 30 * Z, 0) }; p.Children.Add(w); foreach (string f in mine) { string file = f; Image i = new Image(); w.Children.Add(Poster(i, System.IO.Path.GetFileNameWithoutExtension(f), () => { try { New(new Scene { Image = store.Import(file) }); } catch (Exception e) { App.I.Log(e); } })); Task.Run(() => Thumb(file)).ContinueWith(t => Dispatcher.BeginInvoke((Action)(() => { if (!t.IsFaulted && tag == pageTurn) i.Source = t.Result; }))); } }
            Group(p, M, "Silk", "This wallpaper has a playful contrast of shadow and light that changes with the time of day. It can also be customized with the color of your choice.", new[] { new Scene { Kind = "silk", ColorA = "#5A5FD0", ColorB = "#3F5F9E", Seed = 7 }, new Scene { Kind = "silk", ColorA = "#7A8CF0", ColorB = "#2E4E96", Seed = 21 }, new Scene { Kind = "silk", ColorA = "#F0605A", ColorB = "#7A2340", Seed = 7 } }, todo);
            Group(p, M, "Glow", "Panels with a soft edge of light.", new[] { new Scene { Kind = "glow", ColorA = "#F08A9A", ColorB = "#3A1A20" }, new Scene { Kind = "glow", ColorA = "#8AB4F0", ColorB = "#141E33" }, new Scene { Kind = "glow", ColorA = "#F0C98A", ColorB = "#33230F" } }, todo);
            Group(p, M, "Color", null, Sky.Take(3).Select(c => new Scene { Kind = "colour", ColorA = c[0], ColorB = c[1] }).ToArray(), todo); p.Children.Add(new Border { Height = 120 * Z });
            Grid cn = new Grid { Width = 124 * Z, Height = 50 * Z }; cn.Children.Add(Ui.Text("Cancel", 27 * Z, 600)); Glass x = new Glass(cn, 25 * Z, ClosePage, "Cancel") { Tint = Dark() }; At(page, x, M + 27 * Z, 36 * Z);
            page.Visibility = Visibility.Visible; TranslateTransform m = new TranslateTransform(0, H); page.RenderTransform = m; m.BeginAnimation(TranslateTransform.YProperty, new System.Windows.Media.Animation.DoubleAnimation(H, 0, TimeSpan.FromMilliseconds(430)) { EasingFunction = new System.Windows.Media.Animation.QuinticEase() });
            int tw = (int)(460 * Z * 1.5), th = (int)(300 * Z * 1.5); Task.Run(() => { Painter q = new Painter(store); foreach (KeyValuePair<Image, Scene> t in todo) { if (tag != pageTurn) break; Pix b = q.Draw(t.Value, tw, th, new Renderer.Places(), true); BitmapSource r = BitmapSource.Create(tw, th, 96, 96, PixelFormats.Bgr32, null, b.B, tw * 4); r.Freeze(); Image i = t.Key; Dispatcher.BeginInvoke((Action)(() => i.Source = r)); } q.Free(); });
        }
        int pageTurn; void ClosePage() { pageTurn++; if (!page.IsVisible) return; page.Visibility = Visibility.Hidden; page.Children.Clear(); }

        void Many()
        {
            Microsoft.Win32.OpenFileDialog d = new Microsoft.Win32.OpenFileDialog { Title = "Choose photos to shuffle", Multiselect = true, Filter = "Photos|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.tif;*.tiff", InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures) }; if (d.ShowDialog(App.I.Window) != true) return;
            Scene s = new Scene { Kind = "shuffle" }; foreach (string f in d.FileNames.Take(50)) try { s.Photos.Add(store.Import(f)); } catch (Exception e) { App.I.Log(e); } if (s.Photos.Count > 0) New(s);
        }

        /// The newest large pictures of the user's own Pictures folder.
        static string[] Pictures()
        {
            try { string r = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures); return new[] { r }.Concat(System.IO.Directory.GetDirectories(r)).SelectMany(d => { try { return new System.IO.DirectoryInfo(d).GetFiles(); } catch (Exception) { return new System.IO.FileInfo[0]; } }).Where(f => f.Length > 250000 && new[] { ".jpg", ".jpeg", ".png" }.Contains(f.Extension.ToLowerInvariant()) && ((int)f.Attributes & 0x441000) == 0 && f.DirectoryName.IndexOf("screenshot", StringComparison.OrdinalIgnoreCase) < 0).OrderByDescending(f => f.LastWriteTimeUtc).Take(6).Select(f => f.FullName).ToArray(); } catch (Exception) { return new string[0]; }
        }
        BitmapSource Thumb(string file)
        {
            int w = (int)(460 * Z * 1.5), h = (int)(300 * Z * 1.5); using (SD.Bitmap b = new SD.Bitmap(file)) { Scene s = new Scene(); float[] a; Pix p = Renderer.Compose(s, Renderer.Base(s, b, w, h, out a), null, DateTime.Now, new Renderer.Places(), true); BitmapSource r = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, p.B, w * 4); r.Freeze(); return r; }
        }
        static BitmapSource Bits(SD.Bitmap b) { using (b) { Pix p = Pix.From(b); BitmapSource r = BitmapSource.Create(p.W, p.H, 96, 96, PixelFormats.Bgra32, null, p.B, p.W * 4); r.Freeze(); return r; } }

        void Head(StackPanel p, double M, string t, string say) { TextBlock h = Ui.Text(t, 37 * Z, 700); h.HorizontalAlignment = HorizontalAlignment.Left; h.Margin = new Thickness(M, 64 * Z, 0, 14 * Z); p.Children.Add(h); if (say != null) { TextBlock s = Ui.Text(say, 25 * Z, 400, Ui.Solid(225, 255, 255, 255)); s.HorizontalAlignment = HorizontalAlignment.Left; s.TextAlignment = TextAlignment.Left; s.TextWrapping = TextWrapping.Wrap; s.LineHeight = 44 * Z; s.MaxWidth = 1100 * Z; s.Margin = new Thickness(M, 0, M, 12 * Z); p.Children.Add(s); } }
        void Group(StackPanel p, double M, string t, string say, Scene[] all, List<KeyValuePair<Image, Scene>> todo) { Head(p, M, t, say); WrapPanel w = new WrapPanel { Margin = new Thickness(M - 15 * Z, 0, 0, 0) }; foreach (Scene s in all) { Scene q = s; Image i = new Image(); w.Children.Add(Poster(i, null, () => New(q.Copy()))); todo.Add(new KeyValuePair<Image, Scene>(i, q)); } p.Children.Add(w); }
        UIElement Poster(Image i, string name, Action go)
        {
            double w = 460 * Z, h = 300 * Z; i.Width = w; i.Height = h; i.Stretch = Stretch.UniformToFill; i.Clip = new RectangleGeometry(new Rect(0, 0, w, h), 48 * Z, 48 * Z); Grid g = new Grid(); g.Children.Add(new Border { Width = w, Height = h, CornerRadius = new CornerRadius(48 * Z), Background = Ui.Solid(255, 28, 28, 30) }); g.Children.Add(i); g.Children.Add(new Border { Width = w, Height = h, CornerRadius = new CornerRadius(48 * Z), BorderBrush = Ui.Solid(46, 255, 255, 255), BorderThickness = new Thickness(1.2) });
            StackPanel s = new StackPanel { Margin = new Thickness(15 * Z, 0, 15 * Z, 22 * Z), Cursor = Cursors.Hand, Background = Brushes.Transparent }; s.Children.Add(g); if (name != null) { TextBlock t = Ui.Text(name, 23 * Z, 500); t.MaxWidth = w; t.TextTrimming = TextTrimming.CharacterEllipsis; t.Margin = new Thickness(0, 14 * Z, 0, 0); s.Children.Add(t); } s.MouseLeftButtonUp += (o, e) => { e.Handled = true; go(); }; return s;
        }
        UIElement Big(string name, UIElement inside, Action go)
        {
            Grid g = new Grid { Width = 130, Height = 130 }; g.Children.Add(inside); Viewbox b = new Viewbox { Width = 130 * Z, Height = 130 * Z, Child = g }; Glass c = new Glass(b, 65 * Z, go, name) { Tint = Ui.Solid(255, 22, 22, 24), HorizontalAlignment = HorizontalAlignment.Center }; StackPanel s = new StackPanel { Width = 161 * Z }; s.Margin = new Thickness(-15 * Z, 0, 15 * Z, 0); s.Children.Add(c); TextBlock t = Ui.Text(name, 23 * Z, 500); t.Margin = new Thickness(0, 14 * Z, 0, 0); s.Children.Add(t); return s;
        }
        static UIElement Petals() { Canvas c = new Canvas { Width = 130, Height = 130 }; string[] k = { "#F2A33A", "#EFCF3E", "#A9CB4B", "#4DB77A", "#3E9BD6", "#6F7BD0", "#B06AB8", "#E8605A" }; for (int i = 0; i < 8; i++) c.Children.Add(new Rectangle { Width = 27, Height = 42, RadiusX = 13.5, RadiusY = 13.5, Fill = (Brush)new BrushConverter().ConvertFromString(k[i]), Opacity = .86, RenderTransform = new TransformGroup { Children = { new TranslateTransform(51.5, 17), new RotateTransform(i * 45, 65, 65) } } }); return c; }
        static UIElement Cards() { Canvas c = new Canvas { Width = 130, Height = 130 }; At(c, new Border { Width = 50, Height = 30, CornerRadius = new CornerRadius(7), Background = Ui.Solid(90, 255, 150, 145) }, 40, 19); At(c, new Border { Width = 62, Height = 30, CornerRadius = new CornerRadius(8), Background = Ui.Solid(150, 255, 160, 155) }, 34, 27); At(c, new Border { Width = 78, Height = 56, CornerRadius = new CornerRadius(9), Background = Ui.Solid(255, 255, 178, 172), Child = Ui.Icon("M0,3 L6,3 L16,17 L24,17 M20,13 L24,17 L20,21 M0,17 L6,17 L16,3 L24,3 M20,-1 L24,3 L20,7", 42, Brushes.Black, 4.4) }, 26, 36); return c; }
        static UIElement Orb() { Canvas c = new Canvas { Width = 130, Height = 130 }; At(c, new Ellipse { Width = 92, Height = 84, Fill = new RadialGradientBrush(Color.FromRgb(20, 26, 60), Color.FromRgb(70, 80, 190)) { RadiusX = .62, RadiusY = .62 }, Stroke = new LinearGradientBrush(Color.FromRgb(255, 190, 120), Color.FromRgb(120, 170, 255), 70), StrokeThickness = 3 }, 19, 21); c.Children.Add(new Path { Data = Geometry.Parse("M24,82 L50,54 L68,74 L80,62 L106,84 C96,108 36,110 24,82 Z"), Fill = Ui.Solid(150, 190, 200, 235) }); At(c, new Ellipse { Width = 15, Height = 15, Fill = Ui.White }, 51, 38); At(c, new Ellipse { Width = 32, Height = 32, Fill = Ui.Solid(170, 150, 165, 235), Stroke = Ui.Solid(200, 210, 220, 255), StrokeThickness = 2 }, 20, 80); return c; }

        void Ask_(string head, string text, string yes, Action act)
        {
            StackPanel p = new StackPanel(); TextBlock t = Ui.Text(text, 15, 400, Ui.Soft); t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(0, 0, 0, 20); p.Children.Add(t); StackPanel b = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            b.Children.Add(new Glass(Pad(Label(yes == null ? "OK" : "Cancel", 28), 0, 46), 23, () => { CloseSheet(); Now.Up.To = 0; Kick(); }) { Margin = new Thickness(6) }); if (yes != null) b.Children.Add(new Glass(Pad(Label(yes, 28), 0, 46), 23, () => { CloseSheet(); act(); }) { Margin = new Thickness(6), Tint = Ui.Solid(225, 255, 69, 58) }); p.Children.Add(b); Show("ask", head, p, 420);
        }

        // ---- painting the subject

        bool brushing; float[] rough; int rw, rh; Image paint; WriteableBitmap paintPix; Point lastDab; Glass hint;
        void Brush_(bool on, bool keep)
        {
            if (on)
            {
                CloseSheet(); brushing = true; rw = 480; using (SD.Bitmap b = new SD.Bitmap(store.Path_(Now.S.Image))) rh = Math.Max(1, rw * b.Height / b.Width); rough = new float[rw * rh]; paintPix = new WriteableBitmap(rw, rh, 96, 96, PixelFormats.Pbgra32, null);
                paint = new Image { Source = paintPix, IsHitTestVisible = false, Stretch = Stretch.Fill }; SD.RectangleF r = Where(); paint.Width = r.Width; paint.Height = r.Height; Canvas.SetLeft(paint, r.X); Canvas.SetTop(paint, r.Y); paint.Clip = new RectangleGeometry(new Rect(Now.Tr.X - r.X, Now.Tr.Y - r.Y, W * Now.Sc.ScaleX, H * Now.Sc.ScaleX), 34, 34); cards.Children.Add(paint); Panel.SetZIndex(paint, 5); foot.Visibility = Visibility.Hidden;
                hint = new Glass(Pad(Label("Paint over what stands in front. Right button erases. Then press Done.", 24), 0, 48), 24, null); over.Children.Add(hint); hint.Measure(new Size(W, H)); Canvas.SetLeft(hint, (W - hint.DesiredSize.Width) / 2); Canvas.SetTop(hint, H - 82); Boxes(0); UpdateLayout(); Bake(); return;
            }
            brushing = false; cards.Children.Remove(paint); over.Children.Remove(hint); foot.Visibility = Visibility.Visible; Card c = Now; Scene s = c.S;
            if (keep && rough.Any(v => v > 0))
            {
                float[] q = rough; int a = rw, b = rh; string n = Guid.NewGuid().ToString("N").Substring(0, 12) + ".png", img = store.Path_(s.Image);
                Task.Run(() => { using (SD.Bitmap p = new SD.Bitmap(img)) using (SD.Bitmap m = Cut.Snap(p, q, a, b)) m.Save(store.Path_(n), SD.Imaging.ImageFormat.Png); }).ContinueWith(t => Dispatcher.BeginInvoke((Action)(() => { if (t.IsFaulted) { App.I.Log(t.Exception); return; } s.Mask = n; s.Depth = true; Ask(c, true); })));
            }
            else if (s.Mask == null) s.Depth = true;
            Kick();
        }
        /// Where the whole photo lies on the screen now, including what the card cuts off.
        SD.RectangleF Where() { int iw = rw, ih = rh; SD.RectangleF r = Renderer.Cover(Now.S, iw, ih, (int)W, (int)H); float k = (float)Now.Sc.ScaleX; return new SD.RectangleF((float)Now.Tr.X + r.X * k, (float)Now.Tr.Y + r.Y * k, r.Width * k, r.Height * k); }
        void Dab(Point p, bool erase)
        {
            SD.RectangleF r = Where(); double n = Math.Max(1, Math.Max(Math.Abs(p.X - lastDab.X), Math.Abs(p.Y - lastDab.Y)) / 4), rad = 15 * rw / r.Width;
            for (int i = 0; i <= n; i++) { double x = (lastDab.X + (p.X - lastDab.X) * i / n - r.X) * rw / r.Width, y = (lastDab.Y + (p.Y - lastDab.Y) * i / n - r.Y) * rh / r.Height; for (int v = (int)(y - rad); v <= y + rad; v++) for (int u = (int)(x - rad); u <= x + rad; u++) if (u >= 0 && v >= 0 && u < rw && v < rh && (u - x) * (u - x) + (v - y) * (v - y) <= rad * rad) rough[v * rw + u] = erase ? 0 : 1; }
            lastDab = p; byte[] b = new byte[rw * rh * 4]; for (int i = 0; i < rough.Length; i++) if (rough[i] > 0) { b[i * 4] = 125; b[i * 4 + 1] = 65; b[i * 4 + 2] = 5; b[i * 4 + 3] = 125; } paintPix.WritePixels(new Int32Rect(0, 0, rw, rh), b, rw * 4, 0);
        }

        // ---- mouse and keys

        int drag; Point from; double p0, x0, y0, moved; double wheel; // drag: 1 swipe, 2 lift, 3 move the photo, 4 paint
        void Down(object o, MouseButtonEventArgs e)
        {
            if (leaving || zoom.X < .6 || page.IsVisible) return; from = e.GetPosition(root); moved = 0;
            if (sheet != null && sheetName != "ask") { CloseSheet(); if (edit.To < .5) return; } if (sheet != null) return;
            if (brushing) { drag = 4; lastDab = from; Dab(from, false); } else if (edit.To > .5) { drag = 3; x0 = Now.S.PanX; y0 = Now.S.PanY; } else { drag = 9; p0 = pos.X; } root.CaptureMouse();
        }
        protected override void OnMouseRightButtonDown(MouseButtonEventArgs e) { if (brushing) lastDab = e.GetPosition(root); }
        void Move(object o, MouseEventArgs e)
        {
            Point p = e.GetPosition(root); double dx = p.X - from.X, dy = p.Y - from.Y; if (brushing && e.RightButton == MouseButtonState.Pressed) { Dab(p, true); return; } if (drag == 0) return; moved = Math.Max(moved, Math.Abs(dx) + Math.Abs(dy));
            if (drag == 9 && moved > 8) drag = Math.Abs(dx) > Math.Abs(dy) ? 1 : 2;
            if (drag == 1) { double x = p0 - dx / (W * Small + H * .028); if (x < 0) x *= .35; if (x > list.Count - 1) x = list.Count - 1 + (x - list.Count + 1) * .35; Track(x); pos.Jump(x); Kick(); }
            else if (drag == 2) { Now.Up.Jump(dy < 0 ? Math.Max(-190, dy) : dy * .15); Kick(); }
            else if (drag == 3 && Now.S.Kind == "photo" && moved > 5) { SD.Size q = Photo_(); SD.RectangleF r = Renderer.Cover(Now.S, q.Width, q.Height, (int)W, (int)H); double k = Scale, mx = (r.Width - W) / 2, my = (r.Height - H) / 2; if (mx > 1) Now.S.PanX = Math.Max(-1, Math.Min(1, x0 - dx / k / mx)); if (my > 1) Now.S.PanY = Math.Max(-1, Math.Min(1, y0 - dy / k / my)); Ask(Now, false); }
            else if (drag == 4) Dab(p, false);
        }
        string sizeOf; SD.Size size; SD.Size Photo_() { if (sizeOf != Now.S.Image) { BitmapFrame f = BitmapFrame.Create(new Uri(store.Path_(Now.S.Image)), BitmapCreateOptions.DelayCreation, BitmapCacheOption.None); size = new SD.Size(f.PixelWidth, f.PixelHeight); sizeOf = Now.S.Image; } return size; }
        void Up(object o, MouseButtonEventArgs e)
        {
            int d = drag; double dx = e.GetPosition(root).X - from.X; drag = 0; root.ReleaseMouseCapture();
            if (d == 1) { double v = Speed(); int n = (int)Math.Round(pos.X + v * .12); if (n == cur && Math.Abs(dx) > 60) n = cur + (dx < 0 ? 1 : -1); pos.V = v; Go(Math.Max(cur - 1, Math.Min(cur + 1, n))); } else if (d == 2) { Now.Up.To = Now.Up.X < -75 ? -110 : 0; Kick(); } else if (d == 3 && moved > 5) Ask(Now, true);
            else if (d == 9) { if (Now.Up.To < 0) { Now.Up.To = 0; Kick(); return; } for (int i = 0; i < list.Count; i++) { Card c = list[i]; if (new Rect(c.Tr.X, c.Tr.Y, W * c.Sc.ScaleX, H * c.Sc.ScaleX).Contains(from)) { if (i == cur) Choose(); else Go(i); return; } } }
        }
        readonly Queue<KeyValuePair<double, double>> trail = new Queue<KeyValuePair<double, double>>(); static double Clock_() { return System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency; }
        void Track(double x) { double t = Clock_(); trail.Enqueue(new KeyValuePair<double, double>(t, x)); while (trail.Count > 2 && t - trail.Peek().Key > .09) trail.Dequeue(); }
        double Speed() { if (trail.Count < 2) { trail.Clear(); return 0; } KeyValuePair<double, double> a = trail.Peek(), b = trail.Last(); double now = Clock_(); trail.Clear(); return now - b.Key > .08 || b.Key - a.Key < .004 ? 0 : Math.Max(-9, Math.Min(9, (b.Value - a.Value) / (b.Key - a.Key))); }

        // Two fingers on the touchpad arrive as fine wheel turns, followed by Windows' own run-out. The card follows the fingers; once it is
        // clear where they go, the spring takes over and the rest of the run-out is let go by.
        int axis; bool spent; double at0, lastTurn, lastSize, sum; readonly DispatcherTimer rest = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(70) }; bool restSet;
        IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool done) { if (msg == 0x20E) { done = true; Turn((short)((long)w >> 16), 0, false); } return IntPtr.Zero; }
        void Wheel(object o, MouseWheelEventArgs e)
        {
            if (brushing || leaving || page.IsVisible) return; bool pinch = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
            if (pinch || e.Delta % 120 != 0 || (axis == 2 && Clock_() - lastTurn < .15)) { Turn(0, e.Delta, pinch); return; }
            if (sheet != null) return; if (edit.To > .5) { Zoom_(Math.Pow(1.0012, e.Delta)); return; } wheel += e.Delta; if (Math.Abs(wheel) >= 100) { Go(cur - Math.Sign(wheel)); wheel = 0; }
        }
        void Zoom_(double by) { if (Now.S.Kind != "photo" && Now.S.Kind != "shuffle") return; Now.S.Zoom = Math.Max(1, Math.Min(4, Now.S.Zoom * by)); Ask(Now, false); Later(); }
        void Later() { settle.Stop(); sharp.Stop(); sharp.Tick -= Sharpen; sharp.Tick += Sharpen; sharp.Start(); }

        internal void Turn(int dx, int dy, bool pinch)
        {
            if (leaving || brushing || page.IsVisible || zoom.X < .5 || drag != 0) return; double now = Clock_(), size = Math.Abs(dx) + Math.Abs(dy); bool fresh = now - lastTurn > .11 || (spent && now - lastTurn > .02 && size > lastSize * 2.2 && size > 24); lastTurn = now; lastSize = size;
            if (!restSet) { restSet = true; rest.Tick += (o, e) => { rest.Stop(); if (!spent) Rest(); axis = 0; spent = false; }; } rest.Stop(); rest.Start();
            if (fresh) { axis = 0; spent = false; sum = 0; } if (axis == 0) { axis = pinch ? 3 : dx != 0 ? 1 : 2; at0 = axis == 2 ? Now.Up.X : pos.X; trail.Clear(); } if (spent) return;
            if (sheet != null) { if (axis == 1 && sheetName == "font") foreach (ScrollViewer v in strips) if (v.IsMouseOver) v.ScrollToHorizontalOffset(v.HorizontalOffset + dx * .9); return; }
            bool ed = edit.To > .5; sum += axis == 1 ? dx : dy;
            if (axis == 3) { if (ed) Zoom_(Math.Pow(1.004, dy)); else if (sum > 90) { spent = true; Choose(); } return; }
            if (ed)
            {
                if (axis == 1 && Now.S.Zoom < 1.02) { if (Math.Abs(sum) > 130) { spent = true; Filter(Now.S.Filter + Math.Sign(sum)); } return; }
                if (Now.S.Kind != "photo") return; SD.Size q = Photo_(); SD.RectangleF r = Renderer.Cover(Now.S, q.Width, q.Height, (int)W, (int)H); double mx = (r.Width - W) / 2, my = (r.Height - H) / 2; if (mx > 1) Now.S.PanX = Math.Max(-1, Math.Min(1, Now.S.PanX + dx * .8 / mx)); if (my > 1) Now.S.PanY = Math.Max(-1, Math.Min(1, Now.S.PanY - dy * .8 / my)); Ask(Now, false); Later(); return;
            }
            if (axis == 2) { Now.Up.Jump(Math.Max(-170, Math.Min(0, at0 + sum * .8))); Kick(); return; }
            double go = sum * 1.55 / (W * Small), x = at0 + go; if (x < 0) x *= .3; if (x > list.Count - 1) x = list.Count - 1 + (x - list.Count + 1) * .3; Track(x); pos.Jump(x); Kick();
            if (Math.Abs(go) > .42) { spent = true; double v = Speed(); pos.V = v; Go(cur + Math.Sign(go)); }
        }
        /// The fingers stopped before it was clear: a short push counts, a touch goes back.
        void Rest()
        {
            if (sheet != null || edit.To > .5) return; if (axis == 2) { Now.Up.To = Now.Up.X < -70 ? -110 : 0; Kick(); } else if (axis == 1) { double go = pos.X - at0; pos.V = Speed(); Go(Math.Abs(go) > .10 ? cur + Math.Sign(go) : cur); }
        }
        readonly List<ScrollViewer> strips = new List<ScrollViewer>();
        readonly DispatcherTimer sharp = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) }; void Sharpen(object o, EventArgs e) { sharp.Stop(); Ask(Now, true); }
        void Keys_(object o, KeyEventArgs e)
        {
            if (leaving) return; if (page.IsVisible) { if (e.Key == Key.Escape) { ClosePage(); e.Handled = true; } return; } if (e.OriginalSource is TextBox && e.Key != Key.Escape) return; bool ed = edit.To > .5; e.Handled = true;
            if (e.Key == Key.Escape) { if (sheet != null) { CloseSheet(); Now.Up.To = 0; Kick(); } else if (ed) Leave(false); else { cur = Math.Max(0, list.FindIndex(c => c.S.Id == store.S.Active)); pos.To = cur; Choose(); } }
            else if (sheet != null || brushing) e.Handled = false; else if (e.Key == Key.Left || e.Key == Key.Right) { int d = e.Key == Key.Left ? -1 : 1; if (ed) Filter(Now.S.Filter + d); else Go(cur + d); }
            else if (e.Key == Key.Delete && !ed) { Now.Up.To = -110; Kick(); Delete(); } else if (e.Key == Key.Enter && !(Keyboard.FocusedElement is Glass)) { if (ed) Leave(true); else Choose(); } else e.Handled = false;
        }

        // ---- for the tests
        internal string State { get { return cur + "/" + list.Count + " edit=" + edit.To + " sheet=" + sheetName + " still=" + !running + " opened=" + opened; } }
        internal void Do(string a) { if (a == "edit") Edit(); else if (a == "font") Font(); else if (a == "more") More(); else if (a == "pills") Pills(); else if (a == "add") Add(); else if (a == "next") Go(cur + 1); else if (a == "done") Leave(true); else if (a == "cancel") Leave(false); else if (a == "choose") Choose(); else if (a == "lift") { Now.Up.To = -110; Kick(); } else if (a == "brush") Brush_(true, true); else if (a == "close") { CloseSheet(); ClosePage(); } else if (a == "scroll") ((ScrollViewer)page.Children[0]).ScrollToVerticalOffset(H * .8); }
        internal Scene Current { get { return Now.S; } } internal void Redraw() { Ask(Now, true); }
        internal void Stroke(Point a, Point b) { lastDab = a; Dab(b, false); }
    }

    sealed class Slide : FrameworkElement
    {
        readonly double a, b; double v; readonly Action<double> move; readonly Action end; readonly bool even;
        public Slide(double min, double max, double now, Action<double> m, Action e, bool flat = false) { a = min; b = max; v = now; move = m; end = e; even = flat; Height = 34; Focusable = true; Cursor = Cursors.Hand; FocusVisualStyle = null; }
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, h = ActualHeight, y = h / 2, kw = h * 1.1, kh = h * .70, x = kw / 2 + (w - kw) * (v - a) / (b - a); d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));
            if (even) d.DrawRoundedRectangle(new LinearGradientBrush(Color.FromArgb(95, 255, 255, 255), Colors.White, 0), null, new Rect(0, y - h * .085, w, h * .17), h * .085, h * .085);
            else { double t = h * .2; StreamGeometry g = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) { c.BeginFigure(new Point(0, y - h * .04), true, true); c.LineTo(new Point(w - t, y - t), true, true); c.ArcTo(new Point(w - t, y + t), new Size(t, t), 0, false, SweepDirection.Clockwise, true, true); c.LineTo(new Point(0, y + h * .04), true, true); } d.DrawGeometry(Ui.Solid(62, 255, 255, 255), null, g); }
            d.DrawRoundedRectangle(Ui.White, IsKeyboardFocused ? new Pen(Ui.Blue, 3) : null, new Rect(x - kw / 2, y - kh / 2, kw, kh), kh / 2, kh / 2);
        }
        void Set(double n) { v = Math.Max(a, Math.Min(b, n)); InvalidateVisual(); move(v); }
        void At(MouseEventArgs e) { Set(a + (e.GetPosition(this).X - ActualHeight * .55) / (ActualWidth - ActualHeight * 1.1) * (b - a)); }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { e.Handled = true; CaptureMouse(); At(e); }
        protected override void OnMouseMove(MouseEventArgs e) { if (IsMouseCaptured) At(e); }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { e.Handled = true; if (!IsMouseCaptured) return; ReleaseMouseCapture(); end(); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.Key == Key.Left || e.Key == Key.Right) { e.Handled = true; Set(v + (e.Key == Key.Left ? -1 : 1) * (b - a) / 16); end(); } }
        protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e) { InvalidateVisual(); } protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e) { InvalidateVisual(); }
    }

    sealed class Switch : Border
    {
        public Switch(bool on, Action<bool> set)
        {
            Width = 52; Height = 32; CornerRadius = new CornerRadius(16); Cursor = Cursors.Hand; Ellipse k = new Ellipse { Width = 27, Height = 27, Fill = Ui.White, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(2.5) }; TranslateTransform t = new TranslateTransform(on ? 20 : 0, 0); k.RenderTransform = t; Child = k; Brush green = Ui.Solid(255, 48, 209, 88), off = Ui.Solid(60, 255, 255, 255); Background = on ? green : off;
            MouseLeftButtonDown += (o, e) => { e.Handled = true; on = !on; Background = on ? green : off; t.BeginAnimation(TranslateTransform.XProperty, new System.Windows.Media.Animation.DoubleAnimation(on ? 20 : 0, TimeSpan.FromMilliseconds(220)) { EasingFunction = new System.Windows.Media.Animation.CubicEase() }); set(on); };
        }
    }

    sealed class Segments : Border
    {
        public Segments(string[] names, int at, Action<int> set)
        {
            UniformGrid g = new UniformGrid { Rows = 1 }; Child = g; Brush on = Ui.Solid(34, 255, 255, 255);
            for (int i = 0; i < names.Length; i++) { int k = i; Border b = new Border { CornerRadius = new CornerRadius(36), Child = Ui.Text(names[i], 25, 500, i == at ? Ui.White : Ui.Soft), Cursor = Cursors.Hand, Background = i == at ? on : Brushes.Transparent }; b.MouseLeftButtonDown += (o, e) => { e.Handled = true; foreach (Border c in g.Children) { c.Background = Brushes.Transparent; ((TextBlock)c.Child).Foreground = Ui.Soft; } b.Background = on; ((TextBlock)b.Child).Foreground = Ui.White; set(k); }; g.Children.Add(b); }
        }
    }
}
