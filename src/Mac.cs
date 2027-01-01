// The Mac desktop: a menu bar, menus, Control Center, the day's panel and widgets, after macOS 26 and 27. Measures are those of a Mac's
// screen in points. Everything on it works on Windows itself; where Windows lets no program in, it opens Windows' own page.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using SD = System.Drawing;
using Path = System.Windows.Shapes.Path;
using WF = System.Windows.Forms;

namespace Scenery
{
    public sealed class WidgetSpot
    {
        public string Kind { get; set; } public double X { get; set; } public double Y { get; set; } public string Size { get; set; } // S, M or L
        public string City { get; set; } public string Text { get; set; } public string Date { get; set; } public string Base { get; set; } public int Hue { get; set; }
        public List<string> Photos { get; set; } public string Folder { get; set; } public int Every { get; set; } public bool Mix { get; set; } public bool Whole { get; set; }
        public WidgetSpot() { Every = 600; Photos = new List<string>(); }
    }
    public sealed class Todo { public string Text { get; set; } public bool Done { get; set; } }
    public sealed class Note { public string Text { get; set; } public DateTime When { get; set; } }
    public sealed class MacState
    { public bool Clear, Own; public double[] At; public int[] Tune;
        public bool On { get; set; } public List<WidgetSpot> Widgets { get; set; } public List<Todo> Todos { get; set; } public List<Note> Notes { get; set; } public string City { get; set; } public bool Placed { get; set; } public List<string> Dock { get; set; } public bool Docked { get; set; } public bool HideDock { get; set; } public Dictionary<string, double> Used { get; set; } public string UsedDay { get; set; }
        public MacState() { Widgets = new List<WidgetSpot>(); Todos = new List<Todo>(); Notes = new List<Note>(); City = "Dubai"; HideDock = true; Dock = new List<string>(); Used = new Dictionary<string, double>(); }
    }

    static class M
    {
        public static readonly Brush White = Ui.White, Dim = Ui.Solid(170, 255, 255, 255), Faint = Ui.Solid(105, 255, 255, 255), Hit = Ui.Solid(1, 0, 0, 0); public static Brush Blue { get { return Look.Accent; } }
        public static bool Night { get { return Look.Dark; } }
        public static Brush Ink { get { return Night ? White : Ui.Solid(235, 0, 0, 0); } }
        public static Brush Ink2 { get { return Night ? Ui.Solid(130, 255, 255, 255) : Ui.Solid(115, 0, 0, 0); } }
        public static TextBlock T(string s, double size, int weight, Brush b = null) { TextBlock t = Ui.Text(s, size, weight, b); t.HorizontalAlignment = HorizontalAlignment.Left; t.TextAlignment = TextAlignment.Left; return t; }
        /// A sign from Windows' own icon font.
        public static TextBlock G(int c, double size, Brush b = null) { return new TextBlock { Text = ((char)c).ToString(), FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = size, Foreground = b ?? White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; }
        public static void Put(Canvas c, UIElement e, double x, double y) { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); c.Children.Add(e); }
        public static void Right(Canvas c, FrameworkElement e, double right, double y) { Canvas.SetRight(e, right); Canvas.SetTop(e, y); c.Children.Add(e); }
        public static void Mid(Canvas c, TextBlock e, double x, double y, double w) { e.Width = w; e.TextAlignment = TextAlignment.Center; Put(c, e, x - w / 2, y); }
        public static double Px { get { return WF.Screen.PrimaryScreen.Bounds.Width / SystemParameters.PrimaryScreenWidth; } }

        /// Liquid glass for pieces of a window at x, y (points): what lies behind them, bent and frosted. `from` is the desktop's picture, or null for the screen as it is now.
        public static ImageBrush[] Glass(double x, double y, double w, double h, Rect[] pieces, double[] round, Pix from, SD.Color tint, float fill, float gain = 1.05f)
        {
            double k = Px; int m = (int)(34 * k), ox = (int)Math.Round(x * k) - m, oy = (int)Math.Round(y * k) - m, pw = (int)Math.Ceiling(w * k) + 2 * m, ph = (int)Math.Ceiling(h * k) + 2 * m; SD.Rectangle s = WF.Screen.PrimaryScreen.Bounds; Pix p;
            if (from == null) using (SD.Bitmap b = new SD.Bitmap(pw, ph)) { using (SD.Graphics g = SD.Graphics.FromImage(b)) { g.Clear(SD.Color.Black); g.CopyFromScreen(s.X + ox, s.Y + oy, 0, 0, new SD.Size(pw, ph)); } p = Pix.From(b); }
            else { p = new Pix(pw, ph); for (int j = 0; j < ph; j++) { int sy = Math.Max(0, Math.Min(from.H - 1, oy + j)); for (int i = 0; i < pw; i++) { int sx = Math.Max(0, Math.Min(from.W - 1, ox + i)); Buffer.BlockCopy(from.B, (sy * from.W + sx) * 4, p.B, (j * pw + i) * 4, 4); } } }
            ImageBrush[] r = new ImageBrush[pieces.Length]; float q = (float)k;
            for (int n = 0; n < pieces.Length; n++)
            {
                int gx = m + (int)Math.Round(pieces[n].X * k), gy = m + (int)Math.Round(pieces[n].Y * k), gw = (int)Math.Round(pieces[n].Width * k), gh = (int)Math.Round(pieces[n].Height * k); Renderer.GlassOver(p, Renderer.RoundRect(gx, gy, gw, gh, (float)(round[n] * k)), tint, fill, 11 * q, 17 * q, (int)(7 * q), gain);
                byte[] o = new byte[gw * gh * 4]; for (int j = 0; j < gh; j++) Buffer.BlockCopy(p.B, ((gy + j) * pw + gx) * 4, o, j * gw * 4, gw * 4); BitmapSource f = BitmapSource.Create(gw, gh, 96, 96, PixelFormats.Bgr32, null, o, gw * 4); f.Freeze(); r[n] = new ImageBrush(f) { Stretch = Stretch.Fill }; r[n].Freeze();
            }
            return r;
        }

        static readonly Dictionary<string, Geometry> parsed = new Dictionary<string, Geometry>();
        public static Path Shape(string d, double w, double h, Brush fill, Brush line = null, double t = 1.6) { Geometry g; if (!parsed.TryGetValue(d, out g)) parsed[d] = g = Geometry.Parse(d); return new Path { Data = g, Width = w, Height = h, Stretch = Stretch.Uniform, Fill = fill, Stroke = line, StrokeThickness = t, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; }
        /// Three dots in a row, the middle one swelling like an icon of the Dock: what stands at the left of the menu bar, unless there is an icons\\menu.png of the user's own.
        public const string Dots = "M3,8.2 A2.6,2.6 0 1 0 3.01,8.2 Z M10.6,4.2 A4.6,4.6 0 1 0 10.61,4.2 Z M18.2,8.2 A2.6,2.6 0 1 0 18.21,8.2 Z";
        public const string Switches = "M5,1 L15,1 A4,4 0 0 1 15,9 L5,9 A4,4 0 0 1 5,1 Z M5,3.4 A1.6,1.6 0 1 0 5.01,3.4 Z M5,11 L15,11 A4,4 0 0 1 15,19 L5,19 A4,4 0 0 1 5,11 Z M15,13.4 A1.6,1.6 0 1 0 15.01,13.4 Z";

        public static FrameworkElement Battery(double level, bool plugged, Brush b)
        {
            Canvas c = new Canvas { Width = 27, Height = 13, VerticalAlignment = VerticalAlignment.Center }; Put(c, new Border { Width = 23.5, Height = 12, CornerRadius = new CornerRadius(3.8), BorderBrush = b, BorderThickness = new Thickness(1), Opacity = .55 }, 0, .5); Put(c, new Border { Width = 1.6, Height = 4.4, CornerRadius = new CornerRadius(0, 1.5, 1.5, 0), Background = b, Opacity = .55 }, 24.6, 4.3);
            Put(c, new Border { Width = Math.Max(2, 19.5 * level), Height = 8, CornerRadius = new CornerRadius(2), Background = level < .2 && !plugged ? Ui.Red : b }, 2, 2.5); if (plugged) Put(c, Shape("M6,0 L0,7 L4,7 L3,12 L9,5 L5,5 Z", 9, 11, b, M.Night ? Brushes.Black : Brushes.Gray, .6), 7.5, 1); return c;
        }
        public static double Level { get { float f = WF.SystemInformation.PowerStatus.BatteryLifePercent; return f < 0 || f > 1 ? 1 : f; } }
        public static bool Plugged { get { return WF.SystemInformation.PowerStatus.PowerLineStatus == WF.PowerLineStatus.Online; } }
    }

    /// A window of the Mac desktop: no frame, never takes the focus from the program in front.
    class MacWindow : Window
    {
        public readonly Mac Of; public readonly Canvas C = new Canvas(); public Point From = new Point(.5, 0); public double Small = .90; protected bool Takes; bool leaving;
        public MacWindow(Mac m, double x, double y, double w, double h)
        {
            Of = m; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; ResizeMode = ResizeMode.NoResize; ShowActivated = false; WindowStartupLocation = WindowStartupLocation.Manual; Title = "Scenery"; Left = x + Mac.Away; Top = y; Width = w; Height = h; Content = C; UseLayoutRounding = true;
            SourceInitialized += (o, e) => { IntPtr q = H; MacSys.SetWindowLong(q, -20, MacSys.GetWindowLong(q, -20) | (Takes ? 0 : 0x08000000) | 0x80); };
        }
        public IntPtr H { get { return new WindowInteropHelper(this).Handle; } }
        public double X { get { return Left - Mac.Away; } }
        /// Grows out of `From`, as if it had been there all along, only smaller.
        public void Come(double ms = 110)
        {
            if (Takes) ShowActivated = true; ScaleTransform s = Move.Scale(C); C.RenderTransformOrigin = new Point(0, 0); s.CenterX = From.X * Width; s.CenterY = From.Y * Height; C.Opacity = 0; Show(); if (Takes) Activate(); C.BeginAnimation(OpacityProperty, Move.Fade(1, ms)); if (Small < 1) { s.BeginAnimation(ScaleTransform.ScaleXProperty, Move.A(1, 430, .80, Small)); s.BeginAnimation(ScaleTransform.ScaleYProperty, Move.A(1, 430, .80, Small)); }
        }
        public void Leave(double ms = 150)
        {
            if (leaving) return; leaving = true; IsHitTestVisible = false; if (Mac.Away != 0) { Close(); return; } DoubleAnimation a = Move.Fade(0, ms); a.Completed += (o, e) => Close(); ScaleTransform s = Move.Scale(C); s.BeginAnimation(ScaleTransform.ScaleXProperty, Move.Fade(.97, ms)); s.BeginAnimation(ScaleTransform.ScaleYProperty, Move.Fade(.97, ms)); C.BeginAnimation(OpacityProperty, a);
        }
        /// One plate of glass for the whole window, 24 in from its edges.
        protected void Plate(double w, double h, double r, double fill) { ImageBrush g = M.Glass(X + 24, Top + 24, w, h, new[] { new Rect(0, 0, w, h) }, new[] { r }, null, SD.Color.FromArgb(70, 76, 94), (float)fill)[0]; M.Put(C, new Border { Width = w, Height = h, CornerRadius = new CornerRadius(r), Background = Ui.Solid(255, 60, 62, 72), Effect = new DropShadowEffect { BlurRadius = 28, ShadowDepth = 7, Direction = 270, Opacity = .36 } }, 24, 24); M.Put(C, new Border { Width = w, Height = h, CornerRadius = new CornerRadius(r), Background = g }, 24, 24); }
        public bool Has(Win.POINT p) { Win.RECT r; Win.GetWindowRect(H, out r); return p.X >= r.L && p.X < r.R && p.Y >= r.T && p.Y < r.B; }
    }

    // ---- menus

    sealed class Mi
    {
        public string Text, Key; public Action Do; public bool Line, Head, Off, Check; public int Sign { get { int c; return Text != null && Signs.TryGetValue(Text.TrimEnd('\u2026'), out c) ? c : 0; } }
        static readonly Dictionary<string, int> Signs = new Dictionary<string, int> { { "About This PC", 0xE946 }, { "System Settings", 0xE713 }, { "App Store", 0xE719 }, { "Wallpapers", 0xEB9F }, { "Edit Widgets", 0xF246 }, { "Force Quit", 0xE711 }, { "Sleep", 0xE708 }, { "Restart", 0xE72C }, { "Shut Down", 0xE7E8 }, { "Lock Screen", 0xE72E }, { "Log Out", 0xF3B1 }, { "New", 0xE710 }, { "New Finder Window", 0xE78B }, { "Open", 0xE838 }, { "Save", 0xE74E }, { "Save As", 0xE792 }, { "Print", 0xE749 }, { "Close Window", 0xE8BB }, { "Undo", 0xE7A7 }, { "Redo", 0xE7A6 }, { "Cut", 0xE8C6 }, { "Copy", 0xE8C8 }, { "Paste", 0xE77F }, { "Select All", 0xE8B3 }, { "Find", 0xE721 }, { "Emoji & Symbols", 0xE76E }, { "Zoom In", 0xE8A3 }, { "Zoom Out", 0xE71F }, { "Actual Size", 0xE9A6 }, { "Full Screen", 0xE740 }, { "Home", 0xE80F }, { "Desktop", 0xE7F4 }, { "Documents", 0xE8A5 }, { "Downloads", 0xE896 }, { "Pictures", 0xE91B }, { "Music", 0xE8D6 }, { "Computer", 0xE7F8 }, { "Bin", 0xE74D }, { "Minimize", 0xE921 }, { "Zoom", 0xE922 }, { "Left Half", 0xE90C }, { "Right Half", 0xE90D }, { "Show Desktop", 0xE7C4 }, { "Remove Widget", 0xE738 }, { "Battery Settings", 0xE713 }, { "Get Help with Windows", 0xE897 }, { "Keep in Dock", 0xE718 }, { "Remove from Dock", 0xE77A }, { "Show in Finder", 0xE838 }, { "New Window", 0xE78B }, { "Hide", 0xE921 }, { "Hide Others", 0xE921 }, { "Quit", 0xE711 }, { "Empty Bin", 0xE74D } };
        public static Mi L { get { return new Mi { Line = true }; } }
        public Mi() { } public Mi(string t, string k, Action a) { Text = t; Key = k; Do = a; Off = a == null; }
    }

    sealed class MacMenu : MacWindow
    {
        bool done;
        public MacMenu(Mac m, double x, double y, List<Mi> items, double min = 0, bool above = false) : base(m, x - 24, y, 10, 10)
        {
            Brush ink = M.Ink, ink2 = M.Ink2; double w = Math.Max(min, items.Where(i => !i.Line).Select(i => Wide(i.Text, 600) + (i.Key != null ? 34 + Wide(i.Key, 500) : 18) + (items.Any(q => q.Check) ? 20 : 0)).DefaultIfEmpty(100).Max() + 24), h = 10; w = Math.Min(360, Math.Max(150, w)); bool room = items.Any(q => q.Check), signs = items.Any(q => q.Sign != 0); if (signs) w = Math.Min(360, w + 24); double inset = (room ? 27 : 9) + (signs ? 23 : 0);
            foreach (Mi i in items) h += i.Line ? 11 : 24; From = new Point(.12, 0); if (above) { Top = y - h - 8; From = new Point(.5, 1); } Small = .94; Width = w + 48; Height = h + 40; if (Left - Mac.Away + Width > SystemParameters.PrimaryScreenWidth) Left = SystemParameters.PrimaryScreenWidth - Width + 18 + Mac.Away; bool night = M.Night;
            ImageBrush g = M.Glass(X + 24, Top + 4, w, h, new[] { new Rect(0, 0, w, h) }, new[] { 13.0 }, null, night ? SD.Color.FromArgb(38, 38, 46) : SD.Color.FromArgb(244, 244, 246), night ? .58f : .62f)[0];
            M.Put(C, new Border { Width = w, Height = h, CornerRadius = new CornerRadius(13), Background = Ui.Solid(255, 60, 60, 60), Effect = new DropShadowEffect { BlurRadius = 22, ShadowDepth = 6, Direction = 270, Opacity = .38 } }, 24, 4); M.Put(C, new Border { Width = w, Height = h, CornerRadius = new CornerRadius(13), Background = g }, 24, 4); double t = 9;
            foreach (Mi i in items)
            {
                if (i.Line) { M.Put(C, new Border { Width = w - 24, Height = 1, Background = night ? Ui.Solid(38, 255, 255, 255) : Ui.Solid(34, 0, 0, 0) }, 36, t + 5); t += 11; continue; }
                Mi it = i; Grid r = new Grid { Width = w - 10, Height = 24 }; Border b = new Border { CornerRadius = new CornerRadius(8), Background = M.Hit }; r.Children.Add(b); TextBlock a = M.T(i.Text, 13, i.Head ? 600 : 500, i.Head || i.Off ? ink2 : ink); a.Margin = new Thickness(i.Head ? 9 : inset, 0, 0, 0); a.MaxWidth = w - inset - 14; TextBlock sg = null; if (i.Sign != 0) { sg = M.G(i.Sign, 13.5, i.Off ? ink2 : ink); sg.HorizontalAlignment = HorizontalAlignment.Left; sg.Margin = new Thickness(room ? 27 : 9, 0, 0, 0); r.Children.Add(sg); } a.TextTrimming = TextTrimming.CharacterEllipsis; r.Children.Add(a); TextBlock k = M.T(i.Key ?? "", 13, 500, ink2); k.HorizontalAlignment = HorizontalAlignment.Right; k.Margin = new Thickness(0, 0, 9, 0); r.Children.Add(k); if (i.Check) { FrameworkElement c = M.Shape("M0,5 L4,9 L11,0", 9, 8, null, ink, 1.8); c.HorizontalAlignment = HorizontalAlignment.Left; c.Margin = new Thickness(9, 0, 0, 0); r.Children.Add(c); }
                if (!i.Head && !i.Off) { r.MouseEnter += (o, e) => { b.Background = M.Blue; a.Foreground = k.Foreground = M.White; if (sg != null) sg.Foreground = M.White; }; r.MouseLeave += (o, e) => { b.Background = M.Hit; a.Foreground = ink; k.Foreground = ink2; if (sg != null) sg.Foreground = ink; }; r.MouseLeftButtonUp += (o, e) => { e.Handled = true; if (done) return; done = true; int n = 0; DispatcherTimer bl = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(55) }; b.Background = M.Hit; bl.Tick += (q, z) => { if (n++ == 0) { b.Background = M.Blue; return; } bl.Stop(); Of.Shut(); Dispatcher.BeginInvoke(DispatcherPriority.Background, it.Do); }; bl.Start(); }; }
                M.Put(C, r, 29, t); t += 24;
            }
            Topmost = true;
        }
        static double Wide(string s, int w) { TextBlock t = M.T(s ?? "", 13, w); t.Measure(new Size(900, 90)); return t.DesiredSize.Width; }
    }

    // ---- the bar

    sealed class MacBar : MacWindow
    {
        public const double Tall = 30; readonly StackPanel left = new StackPanel { Orientation = Orientation.Horizontal, Height = Tall }, right = new StackPanel { Orientation = Orientation.Horizontal, Height = Tall }; public IntPtr Front; string app = "Finder"; public string Name_ { get { return app; } } readonly List<KeyValuePair<Border, Func<List<Mi>>>> heads = new List<KeyValuePair<Border, Func<List<Mi>>>>(); Border open; TextBlock clock; bool lightWall; readonly DispatcherTimer tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) }; string last = "";
        public MacBar(Mac m) : base(m, 0, 0, SystemParameters.PrimaryScreenWidth, Tall)
        {
            Topmost = true; C.Background = M.Hit; left.Margin = new Thickness(10, 0, 0, 0); C.Children.Add(left); Canvas.SetRight(right, 10); C.Children.Add(right); C.Width = Width; C.Height = Tall; Draw(); tick.Tick += (o, e) => Beat(); tick.Start(); Closed += (o, e) => { tick.Stop(); if (reserved) MacSys.Release(H); };
        }
        bool reserved; const int Said = 0x8000 + 77;
        public void Reserve() { HwndSource.FromHwnd(H).AddHook(Hook); MacSys.Reserve(H, WF.Screen.PrimaryScreen.Bounds, (int)Math.Round(Tall * M.Px), Said); reserved = true; }
        IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool done) { if (msg == Said && (int)w == 2) Visibility = l != IntPtr.Zero ? Visibility.Hidden : Visibility.Visible; return IntPtr.Zero; } // something fills the screen

        public void Light(bool light) { if (light == lightWall) return; lightWall = light; Draw(); }
        public void App_(IntPtr h, string name) { Front = h; if (name == app) return; app = name; Draw(); }
        Brush Ink_ { get { return lightWall ? Brushes.Black : M.White; } }

        Border Item(UIElement e, double side, Action<Border> click)
        {
            Border b = new Border { Height = 22, CornerRadius = new CornerRadius(11), Padding = new Thickness(side, 0, side, 0), Background = M.Hit, Child = e, VerticalAlignment = VerticalAlignment.Center }; FrameworkElement f = e as FrameworkElement; if (f != null && !lightWall) f.Effect = new DropShadowEffect { BlurRadius = 5, ShadowDepth = 0, Opacity = .45 };
            b.MouseLeftButtonDown += (o, x) => { x.Handled = true; if (open == b) { Of.Shut(); return; } Of.Shut(); Lit(b); click(b); }; return b;
        }
        void Lit(Border b) { if (open != null) Tint(open, 0, 180); open = b; if (b != null) Tint(b, lightWall ? 40 : 62, 70); }
        void Tint(Border b, int a, double ms) { Color to = lightWall ? Color.FromArgb((byte)Math.Max(1, a), 0, 0, 0) : Color.FromArgb((byte)Math.Max(1, a), 255, 255, 255); SolidColorBrush s = b.Background as SolidColorBrush; if (s == null || s.IsFrozen) b.Background = s = new SolidColorBrush(Color.FromArgb(1, to.R, to.G, to.B)); s.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(to, TimeSpan.FromMilliseconds(ms))); }
        public void Unlit() { Lit(null); }
        double Of_(Border b) { return b.TranslatePoint(new Point(), C).X; }

        void Head(UIElement e, double side, Func<List<Mi>> menu) { Border b = Item(e, side, q => Of.Show(new MacMenu(Of, Of_(q), Tall, menu()))); b.MouseEnter += (o, x) => { if (open != null && open != b && heads.Any(h => h.Key == open)) { Of.Shut(); Lit(b); Of.Show(new MacMenu(Of, Of_(b), Tall, menu())); } }; heads.Add(new KeyValuePair<Border, Func<List<Mi>>>(b, menu)); left.Children.Add(b); }

        static FrameworkElement Mark(Brush k) { ImageSource own = MacDock.Mine("menu"); if (own == null) return M.Shape(M.Dots, 19, 11, k); return new Border { Width = 16, Height = 16, Background = k, OpacityMask = new ImageBrush(own) { Stretch = Stretch.Uniform } }; }
        public void Draw()
        {
            open = null; heads.Clear(); left.Children.Clear(); right.Children.Clear(); Brush k = Ink_; Head(Mark(k), 11, Of.Fruit); Head(M.T(app, 13.5, 700, k), 10, () => Of.AppMenu(Front, app)); foreach (string s in new[] { "File", "Edit", "View", "Go", "Window", "Help" }) { string n = s; Head(M.T(n, 13.5, 500, k), 10, () => Of.Menu(n, Front, app)); }
            if (Of.Playing != null && Of.Playing.Playing) { StackPanel np = new StackPanel { Orientation = Orientation.Horizontal }; np.Children.Add(Bars(k)); TextBlock nt = M.T(Of.Playing.Title, 12.5, 500, k); nt.MaxWidth = 150; nt.TextTrimming = TextTrimming.CharacterEllipsis; nt.Margin = new Thickness(7, 0, 0, 0); np.Children.Add(nt); right.Children.Add(Item(np, 8, b => Of.Show(new MacControl(Of)))); }
            double v = MacSys.Volume; if (v >= 0 && v < .005) right.Children.Add(Item(M.G(0xE74F, 14, k), 8, b => { MacSys.Volume = .3; Draw(); }));
            StackPanel bt = new StackPanel { Orientation = Orientation.Horizontal }; TextBlock pc = M.T(Math.Round(M.Level * 100) + "%", 12, 500, k); pc.Margin = new Thickness(0, 0, 6, 0); bt.Children.Add(pc); bt.Children.Add(M.Battery(M.Level, M.Plugged, k)); right.Children.Add(Item(bt, 8, b => Of.Show(new MacMenu(Of, Of_(b), Tall, Of.Power()))));
            right.Children.Add(Item(M.G(MacSys.Online ? 0xE701 : 0xEB5E, 15, k), 8, b => { Of.Shut(); MacSys.Run("ms-availablenetworks:"); })); right.Children.Add(Item(M.G(0xE721, 13.5, k), 8, b => { Of.Shut(); Of.Spotlight(false); })); Path sw = M.Shape(M.Switches, 15, 15, k); right.Children.Add(Item(sw, 8, b => Of.Show(new MacControl(Of))));
            clock = M.T("", 13.5, 500, k); Border ck = Item(clock, 9, b => Of.Show(new MacDay(Of))); right.Children.Add(ck); Time(); last = Now_();
        }
        /// Three bars that dance while something plays.
        static UIElement Bars(Brush k) { StackPanel s = new StackPanel { Orientation = Orientation.Horizontal, Height = 12, VerticalAlignment = VerticalAlignment.Center }; double[] d = { 520, 390, 610 }; for (int i = 0; i < 3; i++) { Border b = new Border { Width = 2.4, Height = 12, CornerRadius = new CornerRadius(1.2), Background = k, Margin = new Thickness(0, 0, 2, 0) }; ScaleTransform t = Move.Scale(b, .5, 1); DoubleAnimation a = new DoubleAnimation(.3, 1, TimeSpan.FromMilliseconds(d[i])) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } }; Timeline.SetDesiredFrameRate(a, 12); t.BeginAnimation(ScaleTransform.ScaleYProperty, a); s.Children.Add(b); } return s; }
        void Time() { DateTime n = DateTime.Now; System.Globalization.CultureInfo c = System.Globalization.CultureInfo.InvariantCulture; clock.Text = n.ToString("ddd MMM d", c) + "  " + n.ToString(Mac.H24 ? "HH:mm" : "h:mm tt", c); }
        string Now_() { return Math.Round(M.Level * 100) + "|" + M.Plugged + "|" + MacSys.Online + "|" + (MacSys.Volume < .005) + "|" + (Of.Playing == null || !Of.Playing.Playing ? "" : Of.Playing.Title); }
        void Beat() { Time(); if (open != null) return; Task.Run((Func<string>)Now_).ContinueWith(t => Dispatcher.BeginInvoke((Action)(() => { if (!t.IsFaulted && t.Result != last && open == null) Draw(); }))); }
    }

    // ---- Control Center

    sealed class MacControl : MacWindow
    {
        readonly List<Rect> at = new List<Rect>(); readonly List<double> round = new List<double>(); readonly List<Border> glass = new List<Border>(); bool busy; double bright = -1; readonly DispatcherTimer set = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(90) }; TextBlock song, artist, play;
        const double U = 64, Gap = 12, Half = 140, Full = 292;
        public MacControl(Mac m) : base(m, SystemParameters.PrimaryScreenWidth - 292 - 14 - 20, MacBar.Tall - 4, 292 + 40, 560)
        {
            Topmost = true; Small = 1; double y = 12, x = 20, r = x + Half + Gap; FrameworkElement now = Piece(r, y, Half, Half, 30);
            Capsule(x, y, 0xE701, "Wi-Fi", () => MacSys.WiFi == 1, () => MacSys.WiFi != 1 ? "Off" : MacSys.Online ? "Connected" : "On", on => MacSys.Switch(true, on), "ms-availablenetworks:"); y += U + Gap;
            Capsule(x, y, 0xE702, "Bluetooth", () => MacSys.Bluetooth == 1, () => MacSys.Bluetooth == 1 ? "On" : "Off", on => MacSys.Switch(false, on), "ms-settings:bluetooth"); Playing((Grid)now); y += U + Gap;
            Capsule(x, y, 0xE8EB, "AirDrop", null, () => "Nearby sharing", null, "ms-settings:crossdevice"); Round(r, y, M.G(0xE7C4, 21), "Show desktop", () => MacSys.Keys("win+d"), false); Round(r + U + Gap, y, M.G(0xEBC6, 21), "Screen mirroring", () => MacSys.Run("ms-settings-connectabledevices:devicediscovery"), false); y += U + Gap;
            Round(x, y, Half_(M.Night), "Dark mode", () => { bool d = !MacSys.Dark; Task.Run(() => MacSys.SetDark(d)); }, M.Night); Round(x + U + Gap, y, M.G(0xE722, 21), "Screenshot", () => MacSys.Run("ms-screenclip:"), false); Capsule(r, y, 0xE708, "Focus", null, null, null, "ms-settings:focus"); y += U + Gap;
            Slider_(x, y, "Display", 0xE706, 13, 0xE706, 17, () => MacSys.Brightness(), v => { bright = v; }); y += U + Gap; Slider_(x, y, "Sound", 0xE993, 15, 0xE995, 17, () => MacSys.Volume, v => MacSys.Volume = v); y += U + Gap;
            Border ed = new Border { Width = 96, Height = 24, CornerRadius = new CornerRadius(12), Background = Ui.Solid(70, 120, 130, 150), Cursor = Cursors.Arrow }; TextBlock et = M.T("Edit Widgets", 12.5, 600); et.HorizontalAlignment = HorizontalAlignment.Center; ed.Child = et; ed.MouseLeftButtonUp += (o, e) => { Of.Shut(); Of.Edit(); }; M.Put(C, ed, x + Full / 2 - 48, y + 2); Height = y + 50;
            ImageBrush[] g = M.Glass(X, Top, Width, Height, at.ToArray(), round.ToArray(), null, SD.Color.FromArgb(150, 160, 180), .20f, 1.02f); for (int i = 0; i < g.Length; i++) glass[i].Background = g[i];
            set.Tick += (o, e) => { if (bright < 0 || busy) return; double v = bright; bright = -1; busy = true; Task.Run(() => MacSys.Brightness(v)).ContinueWith(t => busy = false); }; set.Start(); Closed += (o, e) => { set.Stop(); if (bright >= 0) { double v = bright; Task.Run(() => MacSys.Brightness(v)); } };
        }
        Grid Piece(double x, double y, double w, double h, double r)
        {
            at.Add(new Rect(x, y, w, h)); round.Add(r); Border b = new Border { Width = w, Height = h, CornerRadius = new CornerRadius(r) }; glass.Add(b); Border sh = new Border { Width = w, Height = h, CornerRadius = new CornerRadius(r), Background = Ui.Solid(255, 90, 100, 120), Effect = new DropShadowEffect { BlurRadius = 16, ShadowDepth = 3, Direction = 270, Opacity = .22 } }; Grid cell = new Grid { Width = w, Height = h }; Grid g = new Grid { Width = w, Height = h, Background = M.Hit }; cell.Children.Add(sh); cell.Children.Add(b); cell.Children.Add(g); M.Put(C, cell, x, y); int n = glass.Count; double late = Math.Max(0, (y - 12) / 76 * 16 + (292 - x - w) / 76 * 8); ScaleTransform z = Move.Scale(cell); cell.Opacity = 0; cell.BeginAnimation(OpacityProperty, Move.Fade(1, 130, late)); z.BeginAnimation(ScaleTransform.ScaleXProperty, Move.A(1, 540, .68, .72, late)); z.BeginAnimation(ScaleTransform.ScaleYProperty, Move.A(1, 540, .68, .72, late)); if (w < 200) g.PreviewMouseLeftButtonDown += (o, e) => Move.To(cell, .95, 150, 1); g.PreviewMouseLeftButtonUp += (o, e) => Move.To(cell, 1, 520, .5); g.MouseLeave += (o, e) => Move.To(cell, 1, 400, .8); return g;
        }
        static UIElement Half_(bool on) { Brush b = on ? Ui.Blue : M.White; Grid g = new Grid { Width = 24, Height = 24 }; g.Children.Add(new Ellipse { Stroke = b, StrokeThickness = 2.4 }); g.Children.Add(new Path { Data = Geometry.Parse("M12,5 A7,7 0 0 1 12,19 Z"), Fill = b }); return g; }
        void Capsule(double x, double y, int sign, string name, Func<bool> on, Func<string> say, Action<bool> flip, string page)
        {
            Grid g = Piece(x, y, Half, U, 32); Border dot = new Border { Width = 36, Height = 36, CornerRadius = new CornerRadius(18), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(14, 0, 0, 0), Background = Ui.Solid(50, 255, 255, 255) }; TextBlock s = M.G(sign, 17); dot.Child = s; g.Children.Add(dot); StackPanel p = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(56, 0, 4, 0) }; p.Children.Add(M.T(name, 12.5, 600)); TextBlock u = M.T("", 11, 500, Ui.Solid(215, 255, 255, 255)); if (say != null) { u.Margin = new Thickness(0, 2, 0, 0); p.Children.Add(u); } g.Children.Add(p);
            bool now = false; Action show = () => Task.Run(() => new { A = on != null && on(), B = say == null ? "" : say() }).ContinueWith(t => Dispatcher.BeginInvoke((Action)(() => { if (t.IsFaulted) return; now = t.Result.A; u.Text = t.Result.B; dot.Background = now ? M.White : Ui.Solid(50, 255, 255, 255); s.Foreground = now ? Ui.Blue : M.White; }))); show();
            if (flip != null) dot.MouseLeftButtonUp += (o, e) => { e.Handled = true; bool to = !now; u.Text = "\u2026"; Task.Run(() => flip(to)).ContinueWith(t => { if (t.IsFaulted) App.I.Log(t.Exception); System.Threading.Thread.Sleep(400); show(); }); }; g.MouseLeftButtonUp += (o, e) => { Of.Shut(); MacSys.Run(page); };
        }
        void Round(double x, double y, UIElement sign, string name, Action go, bool lit) { Grid g = Piece(x, y, U, U, 32); if (lit) g.Children.Add(new Ellipse { Fill = M.White }); g.Children.Add(sign); System.Windows.Automation.AutomationProperties.SetName(g, name); g.ToolTip = name; g.MouseLeftButtonUp += (o, e) => { Of.Shut(); DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) }; t.Tick += (q, z) => { t.Stop(); go(); }; t.Start(); }; }
        void Playing(Grid g)
        {
            Canvas c = new Canvas(); g.Children.Add(c); M.Put(c, new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(8), Background = Ui.Solid(52, 255, 255, 255), Child = M.G(0xE8D6, 19) }, 14, 14); song = M.T("Not Playing", 12.5, 600); song.Width = 114; song.TextTrimming = TextTrimming.CharacterEllipsis; M.Put(c, song, 14, 64); artist = M.T("", 11.5, 500, M.Dim); artist.Width = 114; artist.TextTrimming = TextTrimming.CharacterEllipsis; M.Put(c, artist, 14, 81);
            play = M.G(0xF5B0, 20); Action<TextBlock, double, int> k = (t, x, what) => { Border b = new Border { Width = 34, Height = 34, Background = M.Hit, Child = t }; b.MouseLeftButtonUp += (o, e) => { e.Handled = true; Task.Run(() => { MacSys.Media(what); System.Threading.Thread.Sleep(450); }).ContinueWith(q => Song()); }; M.Put(c, b, x, 98); }; k(M.G(0xEB9E, 17), 16, -1); k(play, 53, 0); k(M.G(0xEB9D, 17), 90, 1); Song();
        }
        void Song() { Task.Run(() => MacSys.Now()).ContinueWith(t => Dispatcher.BeginInvoke((Action)(() => { MacSys.Song s = t.IsFaulted ? null : t.Result; song.Text = s == null ? "Not Playing" : s.Title; artist.Text = s == null ? "" : s.Artist; play.Text = ((char)(s != null && s.Playing ? 0xF8AE : 0xF5B0)).ToString(); }))); }
        void Slider_(double x, double y, string name, int a, double az, int b, double bz, Func<double> get, Action<double> put)
        {
            Grid g = Piece(x, y, Full, U, 26); Canvas c = new Canvas { Background = M.Hit }; g.Children.Add(c); M.Put(c, M.T(name, 12.5, 600), 16, 10); M.Put(c, M.G(a, az), 14, 35); M.Put(c, M.G(b, bz), Full - 34, 33); double w = Full - 82; M.Put(c, new Border { Width = w, Height = 5, CornerRadius = new CornerRadius(2.5), Background = Ui.Solid(62, 255, 255, 255) }, 38, 41); Border f = new Border { Width = 0, Height = 5, CornerRadius = new CornerRadius(2.5), Background = M.White }; M.Put(c, f, 38, 41);
            Border knob = new Border { Width = 22, Height = 15, CornerRadius = new CornerRadius(7.5), Background = M.White, Visibility = Visibility.Hidden, Effect = new DropShadowEffect { BlurRadius = 6, ShadowDepth = 1, Opacity = .3 } }; M.Put(c, knob, 38, 36); double v = 0; Action show = () => { f.Width = w * v; Canvas.SetLeft(knob, 38 + w * v - 11); }; Task.Run(get).ContinueWith(t => Dispatcher.BeginInvoke((Action)(() => { v = Math.Max(0, t.IsFaulted ? 0 : t.Result); show(); })));
            Action<MouseEventArgs> to = e => { v = Math.Max(0, Math.Min(1, (e.GetPosition(c).X - 38) / w)); show(); put(v); }; c.MouseEnter += (o, e) => knob.Visibility = Visibility.Visible; c.MouseLeave += (o, e) => { if (!c.IsMouseCaptured) knob.Visibility = Visibility.Hidden; }; c.MouseLeftButtonDown += (o, e) => { e.Handled = true; c.CaptureMouse(); to(e); }; c.MouseMove += (o, e) => { if (c.IsMouseCaptured) to(e); }; c.MouseLeftButtonUp += (o, e) => c.ReleaseMouseCapture();
        }
    }

    // ---- the day: a month, what comes next, and the way to the widgets

    sealed class MacDay : MacWindow
    {
        DateTime month = DateTime.Today;
        public MacDay(Mac m) : base(m, SystemParameters.PrimaryScreenWidth - 320 - 14 - 20, MacBar.Tall - 4, 360, 480)
        {
            Topmost = true; From = new Point(.85, 0); Rect[] r = { new Rect(20, 12, 320, 274), new Rect(20, 298, 320, 124), new Rect(20, 434, 154, 34), new Rect(186, 434, 154, 34) }; ImageBrush[] g = M.Glass(X, Top, Width, Height, r, new[] { 26.0, 26, 17, 17 }, null, SD.Color.FromArgb(90, 100, 122), .36f);
            for (int i = 0; i < 4; i++) { M.Put(C, new Border { Width = r[i].Width, Height = r[i].Height, CornerRadius = new CornerRadius(i < 2 ? 26 : 17), Background = g[i] }, r[i].X, r[i].Y); } Canvas cal = new Canvas { Width = 320, Height = 274 }; M.Put(C, cal, 20, 12); Month(cal);
            TextBlock up = M.T("UP NEXT IN " + Of.S.City.ToUpperInvariant(), 11, 600, M.Dim); M.Put(C, up, 38, 312); int n = 0; foreach (KeyValuePair<string, DateTime> q in Of.Next().Take(3)) { M.Put(C, new Border { Width = 3, Height = 18, CornerRadius = new CornerRadius(1.5), Background = new[] { Ui.Solid(255, 48, 209, 88), Ui.Blue, Ui.Solid(255, 255, 159, 10) }[n] }, 38, 335 + n * 27); M.Put(C, M.T(q.Key, 13.5, 600), 50, 335 + n * 27); TextBlock t = M.T(Mac.Clock(q.Value), 13.5, 500, M.Dim); M.Right(C, t, 38, 335 + n * 27); n++; } C.Width = Width;
            Button_(20, "Edit Widgets", () => { Of.Shut(); Of.Edit(); }); Button_(186, "Notifications", () => { Of.Shut(); MacSys.Keys("win+n"); });
        }
        void Button_(double x, string t, Action a) { Border b = new Border { Width = 154, Height = 34, Background = M.Hit }; TextBlock k = M.T(t, 13, 600); k.HorizontalAlignment = HorizontalAlignment.Center; b.Child = k; Move.Press(b); b.MouseLeftButtonUp += (o, e) => a(); M.Put(C, b, x, 434); }
        void Month(Canvas c)
        {
            c.Children.Clear(); M.Put(c, M.T(month.ToString("MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture), 16, 700), 18, 15); Action<double, string, int> turn = (x, d, by) => { Border b = new Border { Width = 28, Height = 28, Background = M.Hit, Child = M.Shape(d, 7, 12, null, M.White, 2) }; b.MouseLeftButtonUp += (o, e) => { month = month.AddMonths(by); Month(c); TranslateTransform sl = new TranslateTransform(); c.RenderTransform = sl; sl.BeginAnimation(TranslateTransform.XProperty, Move.A(0, 380, .95, by * 46)); c.BeginAnimation(OpacityProperty, new DoubleAnimation(.25, 1, TimeSpan.FromMilliseconds(220))); }; M.Put(c, b, x, 11); }; turn(250, "M6,0 L0,6 L6,12", -1); turn(280, "M0,0 L6,6 L0,12", 1); Widgets_.Days(c, month, 18, 50, 40.6, 31, 13);
        }
    }

    // ---- notes and reminders, in a window of the Mac's kind

    sealed class MacPad : Window
    {
        readonly Mac of; readonly bool notes; readonly StackPanel list = new StackPanel(); readonly TextBox text = new TextBox(); Note now; readonly DispatcherTimer later = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        public MacPad(Mac m, bool n)
        {
            of = m; notes = n; bool dark = M.Night; Brush ink = M.Ink, back = dark ? Ui.Solid(255, 30, 30, 32) : Ui.Solid(255, 255, 255, 255), side = dark ? Ui.Solid(255, 42, 42, 46) : Ui.Solid(255, 243, 244, 247); WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ResizeMode = ResizeMode.NoResize; Width = (n ? 760 : 420) + 60; Height = 520 + 60; WindowStartupLocation = WindowStartupLocation.CenterScreen; Title = n ? "Notes" : "Reminders"; FontFamily = Ui.Font(400);
            Grid g = new Grid { Margin = new Thickness(30) }; Content = g; g.Children.Add(new Border { CornerRadius = new CornerRadius(20), Background = back, Effect = new DropShadowEffect { BlurRadius = 36, ShadowDepth = 10, Direction = 270, Opacity = .42 } }); g.Children.Add(new Border { CornerRadius = new CornerRadius(20), BorderBrush = dark ? Ui.Solid(60, 255, 255, 255) : Ui.Solid(40, 0, 0, 0), BorderThickness = new Thickness(.8), IsHitTestVisible = false }); Canvas c = new Canvas(); g.Children.Add(c);
            Border drag = new Border { Width = n ? 760 : 420, Height = 48, Background = M.Hit }; drag.MouseLeftButtonDown += (o, e) => DragMove(); if (n) M.Put(c, new Border { Width = 236, Height = 504, CornerRadius = new CornerRadius(14), Background = side }, 8, 8); M.Put(c, drag, 0, 0); string[] k = { "#FF5F57", "#FEBC2E", "#28C840" }; for (int i = 0; i < 3; i++) { int q = i; Ellipse b = new Ellipse { Width = 14, Height = 14, Fill = (Brush)new BrushConverter().ConvertFromString(k[i]) }; b.MouseLeftButtonUp += (o, e) => { if (q == 0) Close(); else if (q == 1) WindowState = WindowState.Minimized; else { Width = Width > 900 ? 820 : Width; } }; b.MouseLeftButtonDown += (o, e) => e.Handled = true; M.Put(c, b, 22 + i * 23, 21); }
            ScrollViewer v = new ScrollViewer { Width = n ? 228 : 400, Height = n ? 440 : 392, Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false }; M.Put(c, v, n ? 12 : 10, n ? 64 : 96);
            TextBox box = n ? text : new TextBox(); box.Background = Brushes.Transparent; box.BorderThickness = new Thickness(0); box.Foreground = ink; box.CaretBrush = ink; box.FontFamily = Ui.Font(n ? 400 : 500); box.FontSize = 15;
            if (n) { Border add = new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(15), Background = M.Hit, Child = M.G(0xE70F, 16, ink) }; add.MouseLeftButtonUp += (o, e) => { Note z = new Note { Text = "", When = DateTime.Now }; of.S.Notes.Add(z); Pick(z); }; M.Put(c, add, 258, 13); Border del = new Border { Width = 30, Height = 30, Background = M.Hit, Child = M.G(0xE74D, 16, ink) }; del.MouseLeftButtonUp += (o, e) => { if (now == null) return; if ((now.Text ?? "").Trim().Length > 0 && MessageBox.Show(this, "Delete this note? It cannot be brought back.", "Notes", MessageBoxButton.OKCancel) != MessageBoxResult.OK) return; of.S.Notes.Remove(now); Pick(of.S.Notes.OrderByDescending(q => q.When).FirstOrDefault()); Keep(); }; M.Put(c, del, 292, 13); text.AcceptsReturn = true; text.TextWrapping = TextWrapping.Wrap; text.Width = 484; text.Height = 440; text.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; M.Put(c, text, 262, 62); text.TextChanged += (o, e) => { if (now == null || now.Text == text.Text) return; now.Text = text.Text; now.When = DateTime.Now; later.Stop(); later.Start(); }; if (of.S.Notes.Count == 0) of.S.Notes.Add(new Note { Text = "", When = DateTime.Now }); Pick(of.S.Notes.OrderByDescending(q => q.When).First()); }
            else { M.Put(c, M.T("Reminders", 26, 700, Ui.Blue), 22, 52); Grid f = new Grid { Width = 376, Height = 34 }; M.Put(c, new Border { Width = 376, Height = 34, CornerRadius = new CornerRadius(17), Background = side }, 22, 474); box.Width = 340; box.VerticalContentAlignment = VerticalAlignment.Center; box.Height = 32; M.Put(c, box, 38, 475); TextBlock hint = M.T("New reminder, then Enter", 14, 400, M.Ink2); hint.IsHitTestVisible = false; M.Put(c, hint, 41, 482); box.TextChanged += (o, e) => hint.Visibility = box.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden; box.KeyDown += (o, e) => { if (e.Key != Key.Enter || box.Text.Trim().Length == 0) return; of.S.Todos.Add(new Todo { Text = box.Text.Trim() }); box.Text = ""; Keep(); Draw(); }; Draw(); Loaded += (o, e) => box.Focus(); }
            ScaleTransform pz = Move.Scale(g); g.Opacity = 0; Loaded += (o, e) => { g.BeginAnimation(OpacityProperty, Move.Fade(1, 130)); pz.BeginAnimation(ScaleTransform.ScaleXProperty, Move.A(1, 460, .8, .9)); pz.BeginAnimation(ScaleTransform.ScaleYProperty, Move.A(1, 460, .8, .9)); }; later.Tick += (o, e) => { later.Stop(); Keep(); Draw(); }; PreviewKeyDown += (o, e) => { if (e.Key == Key.Escape) Close(); }; Closed += (o, e) => { later.Stop(); if (notes) of.S.Notes.RemoveAll(q => (q.Text ?? "").Trim().Length == 0); Keep(); };
        }
        void Keep() { of.Save(); of.Redraw(notes ? "notes" : "reminders"); } void Pick(Note n) { now = n; text.Text = n == null ? "" : n.Text; text.IsEnabled = n != null; Draw(); if (n != null) text.Focus(); }
        void Draw()
        {
            list.Children.Clear(); Brush ink = M.Ink; if (notes) foreach (Note n in of.S.Notes.OrderByDescending(q => q.When)) { Note it = n; bool on = n == now; StackPanel s = new StackPanel { Margin = new Thickness(12, 8, 10, 8) }; string a = (n.Text ?? "").Split('\n')[0].Trim(); TextBlock t = M.T(a.Length == 0 ? "New Note" : a, 13.5, 600, on ? M.White : ink); t.MaxWidth = 196; t.TextTrimming = TextTrimming.CharacterEllipsis; s.Children.Add(t); TextBlock u = M.T(n.When.ToString("d MMM  h:mm tt", System.Globalization.CultureInfo.InvariantCulture), 12, 400, on ? M.Dim : M.Ink2); u.Margin = new Thickness(0, 3, 0, 0); s.Children.Add(u); Border b = new Border { CornerRadius = new CornerRadius(10), Background = on ? M.Blue : M.Hit, Child = s }; b.MouseLeftButtonUp += (o, e) => Pick(it); list.Children.Add(b); }
            else foreach (Todo d in of.S.Todos.OrderBy(q => q.Done).ToList()) { Todo it = d; Grid g = new Grid { Height = 38, Background = M.Hit }; Grid c = new Grid { Width = 20, Height = 20, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(14, 0, 0, 0), Background = M.Hit }; c.Children.Add(new Ellipse { Stroke = d.Done ? Ui.Blue : M.Ink2, StrokeThickness = 1.5 }); if (d.Done) c.Children.Add(new Ellipse { Fill = Ui.Blue, Margin = new Thickness(3.5) }); c.MouseLeftButtonUp += (o, e) => { it.Done = !it.Done; Keep(); Draw(); }; g.Children.Add(c); TextBlock t = M.T(d.Text, 14, 500, d.Done ? M.Ink2 : ink); t.Margin = new Thickness(46, 0, 40, 0); t.TextTrimming = TextTrimming.CharacterEllipsis; g.Children.Add(t); Border x = new Border { Width = 26, Height = 26, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 8, 0), Background = M.Hit, Child = M.Shape("M0,0 L8,8 M8,0 L0,8", 9, 9, null, M.Ink2, 1.6) }; x.MouseLeftButtonUp += (o, e) => { of.S.Todos.Remove(it); Keep(); Draw(); }; g.Children.Add(x); list.Children.Add(g); }
        }
    }

    // ---- what holds it together

    public sealed class Mac : IDisposable
    {
        public static double Away = 0; // the tests put everything beside the screen
        public readonly MacState S; readonly string file; readonly List<MacWidget> widgets = new List<MacWidget>(); MacBar bar; Window open; MacGallery gallery; readonly DispatcherTimer outside = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(35) }, slow = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) }; MacSys.WinEvent heard; IntPtr hook; bool pressed; internal string SkyError; internal Pix Wall; int minute = -1; MacPad notes, todos; MacDock dock; DateTime usedAt = DateTime.Now; int saves; internal MacSys.Song Playing; internal ImageSource Art; bool listening;
        public static bool H24 { get { return System.Globalization.CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern.Contains("H"); } }
        public static string Clock(DateTime t) { return t.ToString(H24 ? "HH:mm" : "h:mm tt", System.Globalization.CultureInfo.InvariantCulture); }
        public static string Path_ { get { return System.IO.Path.Combine(App.DataDir(), "mac.json"); } }
        public static MacState Load() { try { if (File.Exists(Path_)) return new JavaScriptSerializer().Deserialize<MacState>(File.ReadAllText(Path_)) ?? new MacState(); } catch (Exception) { try { File.Copy(Path_, Path_ + ".unreadable", true); } catch (Exception) { } } return new MacState(); }
        public static void Write(MacState s) { Directory.CreateDirectory(App.DataDir()); string t = Path_ + ".new"; File.WriteAllText(t, new JavaScriptSerializer().Serialize(s), new UTF8Encoding(false)); if (File.Exists(Path_)) File.Replace(t, Path_, null); else File.Move(t, Path_); }
        public void Save() { try { Write(S); } catch (Exception e) { App.I.Log(e); } }

        public Mac()
        {
            S = Load(); file = Path_; foreach (WidgetSpot w in S.Widgets) Widgets_.Mend(w); if (!S.Placed) { S.Placed = true; double a = SystemParameters.PrimaryScreenWidth - 40 - Widgets_.Wide, b = a + 180, y = 62; string[] k = { "weather", "calendar", "world", "clock", "battery", "reminders", "photo" }, z = { "S", "S", "M", "S", "S", "S", "S" }; double[,] p = { { a, y }, { b, y }, { a, y + 180 }, { a, y + 360 }, { b, y + 360 }, { a, y + 540 }, { b, y + 540 } }; for (int i = 0; i < k.Length; i++) S.Widgets.Add(new WidgetSpot { Kind = k[i], Size = z[i], X = p[i, 0], Y = p[i, 1] }); Save(); }
        }
        public void Start(Pix wall)
        {
            Wall = wall; bar = new MacBar(this); bar.Light(Bright(wall)); bar.Show(); if (Away == 0) { bar.Reserve(); heard = (h, e, w, o, c, t, ms) => { if (w != IntPtr.Zero && o == 0) Front(w); }; hook = MacSys.SetWinEventHook(3, 3, IntPtr.Zero, heard, 0, 0, 0); Front(MacSys.GetForegroundWindow()); }
            Look.Follow = !S.Own; Look.Read(); if (S.At != null && S.At.Length == 2) City.Here = City.At(S.At[0], S.At[1]); if (S.Tune != null && S.Tune.Length == 5) City.Tune = S.Tune; foreach (WidgetSpot s in S.Widgets.ToArray()) { if (s.X < 0) Room(s); Add(s); } Place(); outside.Tick += (o, e) => Outside(); slow.Tick += (o, e) => Slow(); slow.Start(); if (Away == 0) Docking(); Weather(); Rates_();
        }
        static readonly int me = System.Diagnostics.Process.GetCurrentProcess().Id;
        void Front(IntPtr h) { int p; Win.GetWindowThreadProcessId(h, out p); if (p == me) return; Task.Run(() => MacSys.Name(h)).ContinueWith(t => bar.Dispatcher.BeginInvoke((Action)(() => { if (!t.IsFaulted && bar != null) bar.App_(h, t.Result); if (dock != null) dock.Soon(); }))); }
        void Add(WidgetSpot s) { MacWidget w = new MacWidget(this, s); widgets.Add(w); w.From = new Point(.5, .5); w.Small = .78; w.Come(240); if (Away == 0) w.Settle(); w.Glass_(); w.Editing = gallery != null; }
        static bool Bright(Pix p) { if (p == null) return false; double s = 0; int n = 0; for (int y = 0; y < Math.Min(p.H, 44); y += 4) for (int x = 0; x < p.W; x += 16) { int i = (y * p.W + x) * 4; s += p.B[i] * .07 + p.B[i + 1] * .72 + p.B[i + 2] * .21; n++; } return n > 0 && s / n > 172; }
        /// The desktop's picture changed.
        public void Behind(Pix p) { Wall = p; if (bar == null) return; bar.Light(Bright(p)); foreach (MacWidget w in widgets) w.Glass_(); if (dock != null) dock.Glass_(); }

        /// The window right above what draws the desktop: widgets go under it.
        internal IntPtr Under(IntPtr self)
        {
            IntPtr desk = IntPtr.Zero; SD.Rectangle b = WF.Screen.PrimaryScreen.Bounds; Win.EnumWindows((h, l) => { string c = Win.Class(h); if (c == "Progman") { if (desk == IntPtr.Zero) desk = h; return false; } if (c != "GPUI::Window" || MacSys.Title(h).Length > 0) return true; Win.RECT r; Win.GetWindowRect(h, out r); if (r.L == b.Left && r.T == b.Top && Math.Abs(r.R - b.Right) < 2 && Math.Abs(r.B - b.Bottom) < 2) { desk = h; return false; } return true; }, IntPtr.Zero);
            if (desk == IntPtr.Zero) return (IntPtr)1; IntPtr up = MacSys.GetWindow(desk, 3); return up == IntPtr.Zero ? IntPtr.Zero : up;
        }
        static bool Above(IntPtr a, IntPtr desk) { for (IntPtr h = desk; h != IntPtr.Zero; h = MacSys.GetWindow(h, 3)) if (h == a) return true; return false; }

        void Slow()
        {
            if (Away == 0) foreach (MacWidget w in widgets) { IntPtr d = Desk(); if (d != IntPtr.Zero && !Above(w.H, d)) w.Settle(); } if (Look.Read()) Looked(); Listen(false); Count(); Sample(); if (Away == 0) Docking(); int m = DateTime.Now.Minute; if (m == minute) return; minute = m; foreach (MacWidget w in widgets) if (w.Spot.Kind != "photo" && w.Spot.Kind != "system" && w.Spot.Kind != "music") w.Fill(); Weather(); Rates_(); Place();
        }
        IntPtr Desk() { IntPtr u = Under(IntPtr.Zero); return u == IntPtr.Zero || u == (IntPtr)1 ? IntPtr.Zero : MacSys.GetWindow(u, 2); }

        /// Close what is open when the mouse is pressed anywhere else.
        void Outside()
        {
            if (Away != 0) return; bool now = (Win.GetAsyncKeyState(1) & 0x8000) != 0 || (Win.GetAsyncKeyState(2) & 0x8000) != 0; if ((Win.GetAsyncKeyState(27) & 0x8000) != 0) { Shut(); return; } if (!now) { pressed = false; return; } if (pressed) return; pressed = true; Win.POINT p; Win.GetCursorPos(out p); MacWindow o = open as MacWindow; if (o != null && o.Has(p) || bar.Has(p)) return; if (dock != null && dock.Has(p) && (Win.GetAsyncKeyState(1) & 0x8000) != 0 && open is MacStack) { Shut(); return; } if (gallery != null && widgets.Any(w => w.Has(p))) return; Shut();
        }
        internal void Show(MacWindow w) { open = w; w.Come(); pressed = true; outside.Start(); }
        internal Window Open_ { get { return open; } } internal MacBar Bar { get { return bar; } } internal List<MacWidget> All { get { return widgets; } }
        internal MacDock Dock { get { return dock; } }
        internal void Spotlight(bool apps) { Shut(); Show(new MacSpot(this, apps)); }
        public void Search() { if (open is MacSpot) Shut(); else Spotlight(false); }

        /// What plays: for its widget and the bar.
        internal void Listen(bool now) { if (listening) return; listening = true; bool art = S.Widgets.Any(w => w.Kind == "music"); Task.Run(() => MacSys.Now(art)).ContinueWith(t => bar.Dispatcher.BeginInvoke((Action)(() => { listening = false; MacSys.Song s = t.IsFaulted ? null : t.Result; string a = Playing == null ? "" : Playing.Title + Playing.Playing + (Art != null), b = s == null ? "" : s.Title + s.Playing + (s.Art != null); if (a == b) return; Playing = s; Art = null; if (s != null && s.Art != null) try { BitmapImage i = new BitmapImage(); i.BeginInit(); i.CacheOption = BitmapCacheOption.OnLoad; i.StreamSource = new MemoryStream(s.Art); i.DecodePixelWidth = 260; i.EndInit(); i.Freeze(); Art = i; } catch (Exception) { } Redraw("music"); }))); }

        /// Time with each program in front, for today only, kept in mac.json and nowhere else.
        void Count() { DateTime n = DateTime.Now; double d = (n - usedAt).TotalSeconds; usedAt = n; string day = n.ToString("yyyy-MM-dd"); if (S.UsedDay != day) { S.UsedDay = day; S.Used.Clear(); } if (d > 10 || MacSys.Idle > 90 || bar == null || !S.Widgets.Any(w => w.Kind == "usage")) return; double v; S.Used.TryGetValue(bar.Name_, out v); S.Used[bar.Name_] = v + d; if (++saves % 100 == 0) Save(); }

        /// The Dock comes when rustyfiles' own is off, and goes when that is switched on: never two.
        void Docking()
        {
            bool other = Shell.OtherDock; if (other) { if (dock != null) { dock.Close(); dock = null; Shell.ShowTaskbar(); } return; } Shell.HideTaskbar(); if (dock != null) return;
            if (!S.Docked) { S.Docked = true; Task.Run(() => Shell.Apps()).ContinueWith(t => bar.Dispatcher.BeginInvoke((Action)(() => { if (!t.IsFaulted && S.Dock.Count == 0) { S.Dock = First(t.Result); Save(); } if (dock != null) dock.Fill_(); }))); dock = new MacDock(this) { Small = 1 }; dock.Come(200); dock.Reserve(); return; }
            dock = new MacDock(this) { Small = 1 }; dock.Come(200); dock.Reserve(); MacDock me = dock; Task.Run(() => Shell.Apps()).ContinueWith(t => bar.Dispatcher.BeginInvoke((Action)(() => { if (dock == me) me.Fill_(); })));
        }
        /// At first: what is pinned in rustyfiles' Start and on Windows' taskbar, and the settings.
        internal static List<string> First(List<AppItem> all)
        {
            List<string> l = new List<string>(); Action<string> add = id => { AppItem a = all.FirstOrDefault(q => q.Id.Equals(id, StringComparison.OrdinalIgnoreCase)); if (a != null && !l.Contains(a.Id) && !a.Id.Equals("Microsoft.Windows.Explorer", StringComparison.OrdinalIgnoreCase)) l.Add(a.Id); };
            try { string f = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"rustyfiles\start-pins.json"); if (File.Exists(f)) { dynamic j = new JavaScriptSerializer().DeserializeObject(File.ReadAllText(f)); foreach (dynamic p in j["pins"]) add((string)p["id"]); } } catch (Exception e) { App.I.Log(e); }
            try { string d = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar"); if (Directory.Exists(d)) foreach (string k in Directory.GetFiles(d, "*.lnk")) { string n = System.IO.Path.GetFileNameWithoutExtension(k); AppItem a = all.FirstOrDefault(q => q.Name.Equals(n, StringComparison.CurrentCultureIgnoreCase)); if (a != null) add(a.Id); } } catch (Exception e) { App.I.Log(e); }
            AppItem s = all.FirstOrDefault(q => q.Id.StartsWith("windows.immersivecontrolpanel", StringComparison.OrdinalIgnoreCase)); if (s != null) add(s.Id); return l;
        }

        internal void Shut() { outside.Stop(); Window w = open; open = null; MacWindow mw = w as MacWindow; if (mw != null) mw.Leave(); else if (w != null) w.Close(); if (gallery != null) { gallery = null; foreach (MacWidget q in widgets) q.Editing = false; } if (bar != null) bar.Unlit(); }

        internal void Edit() { Shut(); gallery = new MacGallery(this); foreach (MacWidget w in widgets) w.Editing = true; Show(gallery); }
        internal void Give(string kind, string size = null)
        {
            if (size == null) size = Widgets_.Of(kind).Sizes.Substring(0, 1); WidgetSpot s = new WidgetSpot { Kind = kind, Size = size, X = -1, Hue = S.Widgets.Count % 5, City = Widgets_.Local.Contains(kind) ? "Here" : null }; Room(s); S.Widgets.Add(s); Save(); Add(s); Weather(); Rates_(); Place(); if (kind == "photo" && open is MacGallery) widgets[widgets.Count - 1].Hint();
        }
        /// A free place for it on the grid, from the top right.
        void Room(WidgetSpot s)
        {
            double w = Widgets_.W(s.Size), h = Widgets_.H(s.Size), W = SystemParameters.PrimaryScreenWidth, H = SystemParameters.PrimaryScreenHeight; Rect at = new Rect(W / 2 - w / 2, H / 2 - h / 2, w, h), clock = new Rect(W / 2 - H * .235, 60, H * .47, H * .5), row = new Rect(W / 2 - H * .235, H * .76, H * .47, H * .2); bool found = false; // not over the glass clock and its widgets
            for (double x = W - 40 - Widgets_.Wide; x > -160 && !found; x -= 180) for (double y = 62; y + h < H - 20 && !found; y += 180) { Rect r = new Rect(x + Widgets_.Wide - w, y, w, h); if (r.X < 16 || r.IntersectsWith(clock) || r.IntersectsWith(row) || S.Widgets.Any(q => q != s && q.X >= 0 && r.IntersectsWith(new Rect(q.X, q.Y, Widgets_.W(q.Size), Widgets_.H(q.Size))))) continue; at = r; found = true; } s.X = at.X; s.Y = at.Y;
        }
        /// The same widget in another size, or with other contents.
        internal void Again(MacWidget w) { Save(); int i = widgets.IndexOf(w); if (i < 0) return; WidgetSpot s = w.Spot; s.X = Math.Max(0, Math.Min(SystemParameters.PrimaryScreenWidth - Widgets_.W(s.Size), s.X)); s.Y = Math.Max(MacBar.Tall, Math.Min(SystemParameters.PrimaryScreenHeight - Widgets_.H(s.Size), s.Y)); widgets.RemoveAt(i); w.Small = .96; w.Leave(140); Add(s); Weather(); Rates_(); }
        internal void Take(MacWidget w) { widgets.Remove(w); S.Widgets.Remove(w.Spot); Save(); w.Small = .8; w.Leave(200); }
        internal void Redraw(string kind) { foreach (MacWidget w in widgets) if (w.Spot.Kind == kind) w.Fill(); }
        internal void SetCity(MacWidget w, string n) { w.Spot.City = n; if (n != "Here") S.City = n; Save(); w.Fill(); Weather(); Place(); }
        internal void Looked() { bool g = gallery != null; Shut(); if (bar != null) bar.Draw(); if (g) Edit(); }
        internal void Style(bool clear) { S.Clear = clear; Save(); foreach (MacWidget w in widgets) { w.Fill(); w.Glass_(); } }
        internal void Tuned(int[] t) { S.Tune = City.Tune = t; Save(); foreach (string k in new[] { "prayer", "calendar" }) Redraw(k); }
        DateTime placedAt; bool placing; internal bool Lost;
        /// Where the laptop is, asked of Windows twice an hour while a widget goes by it. It is used here and sent nowhere.
        void Place()
        {
            if (placing || !S.Widgets.Any(w => w.City == "Here") || (DateTime.Now - placedAt).TotalMinutes < (Lost ? 3 : 30)) return; placing = true;
            Task.Run(() => MacSys.Where()).ContinueWith(t => bar.Dispatcher.BeginInvoke((Action)(() => { placing = false; placedAt = DateTime.Now; Lost = t.IsFaulted || t.Result == null; if (!Lost) { S.At = t.Result; City.Here = City.At(S.At[0], S.At[1]); Save(); } foreach (MacWidget w in widgets) if (w.Spot.City == "Here") w.Fill(); })));
        }
        internal void Tap(string k) { if (k == "reminders") { if (todos == null) { todos = new MacPad(this, false); todos.Closed += (o, e) => todos = null; todos.Show(); } todos.Activate(); } else if (k == "notes") { if (notes == null) { notes = new MacPad(this, true); notes.Closed += (o, e) => notes = null; notes.Show(); } notes.Activate(); } else if (k == "battery") MacSys.Run("ms-settings:batterysaver"); else if (k == "clock" || k == "world") MacSys.Run("ms-clock:"); else if (k == "storage") MacSys.Run("ms-settings:storagesense"); else if (k == "system") MacSys.Run("taskmgr.exe"); else if (k == "recent") MacSys.Run("shell:Downloads"); }

        internal IEnumerable<KeyValuePair<string, DateTime>> Next(string city = null)
        {
            City c = City.Get(city ?? S.City, "Dubai"); DateTime n = TimeZoneInfo.ConvertTime(DateTime.Now, c.Tz); string[] a = { "Fajr", "Dhuhr", "Asr", "Maghrib", "Isha" }; for (int d = 0; d < 2; d++) { DateTime[] t = c.Prayers(n.Date.AddDays(d)); for (int i = 0; i < 5; i++) if (t[i] > n) yield return new KeyValuePair<string, DateTime>(i == 1 && t[i].DayOfWeek == DayOfWeek.Friday ? "Jumuah" : a[i], t[i]); }
        }
        /// Pictures for a photo widget that was given none: those of the wallpapers.
        internal List<string> Walls() { return App.I.Store.S.Scenes.SelectMany(s => s.Kind == "photo" ? new[] { s.Image } : s.Photos.ToArray()).Where(x => x != null).Select(App.I.Store.Path_).Where(File.Exists).ToList(); }

        static string Get(string url) { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; HttpWebRequest q = (HttpWebRequest)WebRequest.Create(url); q.Timeout = 12000; q.UserAgent = "Scenery"; using (WebResponse r = q.GetResponse()) using (StreamReader s = new StreamReader(r.GetResponseStream())) return s.ReadToEnd(); }
        readonly Dictionary<string, Sky> skies = new Dictionary<string, Sky>(); readonly HashSet<string> asked = new HashSet<string>(); internal Sky SkyOf(WidgetSpot s) { Sky k; return skies.TryGetValue(s.City ?? S.City, out k) ? k : null; } internal Sky Sky { get { return skies.Values.FirstOrDefault(); } }
        /// From open-meteo.com, for the city of each weather widget. Sent: where that city lies, and nothing about the user.
        void Weather()
        {
            foreach (string n0 in S.Widgets.Where(w => w.Kind == "weather").Select(w => w.City ?? S.City).Distinct().ToList())
            {
                string n = n0; Sky have; if (asked.Contains(n) || skies.TryGetValue(n, out have) && (DateTime.Now - have.When).TotalMinutes < 30) continue; asked.Add(n); City c = City.Get(n, "Dubai"); System.Globalization.CultureInfo inv = System.Globalization.CultureInfo.InvariantCulture;
                string url = "https://api.open-meteo.com/v1/forecast?latitude=" + c.Lat.ToString(inv) + "&longitude=" + c.Lon.ToString(inv) + "&current=temperature_2m,weather_code,is_day,relative_humidity_2m,wind_speed_10m,apparent_temperature&hourly=temperature_2m,weather_code&daily=temperature_2m_max,temperature_2m_min,weather_code&timezone=auto&forecast_days=7";
                Task.Run(() => Scenery.Sky.Read(Get(url))).ContinueWith(t => bar.Dispatcher.BeginInvoke((Action)(() => { asked.Remove(n); if (t.IsFaulted) SkyError = "No connection"; else { skies[n] = t.Result; SkyError = null; } Redraw("weather"); })));
            }
        }
        internal Dictionary<string, double> Rates; DateTime ratesAt; bool ratesAsked;
        /// From open.er-api.com, twice a day, while there is a currency widget. Nothing is sent with it.
        void Rates_() { if (ratesAsked || !S.Widgets.Any(w => w.Kind == "currency") || Rates != null && (DateTime.Now - ratesAt).TotalHours < 12) return; ratesAsked = true; Task.Run(() => { dynamic j = new JavaScriptSerializer().DeserializeObject(Get("https://open.er-api.com/v6/latest/USD")); Dictionary<string, double> d = new Dictionary<string, double>(); foreach (var k in (Dictionary<string, object>)j["rates"]) d[k.Key] = Convert.ToDouble(k.Value); return d; }).ContinueWith(t => bar.Dispatcher.BeginInvoke((Action)(() => { ratesAsked = false; if (!t.IsFaulted) { Rates = t.Result; ratesAt = DateTime.Now; Redraw("currency"); } }))); }

        internal readonly List<double> Cpu = new List<double>(), Ram = new List<double>(); internal double RamAll;
        void Sample() { if (!S.Widgets.Any(w => w.Kind == "system")) return; Cpu.Add(MacSys.Busy()); Ram.Add(MacSys.Memory(out RamAll)); if (Cpu.Count > 44) { Cpu.RemoveAt(0); Ram.RemoveAt(0); } Redraw("system"); }
        internal void Done(string what) { App.I.Say(what, "The time is up."); try { System.Media.SystemSounds.Exclamation.Play(); } catch (Exception) { } }

        // ---- the menus

        static bool Sure(string what, string why) { return MessageBox.Show(why, what, MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel) == MessageBoxResult.OK; }
        internal List<Mi> Fruit()
        {
            return new List<Mi> { new Mi("About This PC", null, () => MacSys.Run("ms-settings:about")), Mi.L, new Mi("System Settings\u2026", null, () => MacSys.Run("ms-settings:")), new Mi("App Store", null, () => MacSys.Run("ms-windows-store:")), Mi.L, new Mi("Wallpapers\u2026", "Ctrl Alt W", App.I.Open), new Mi("Edit Widgets\u2026", null, Edit), Mi.L, new Mi("Force Quit\u2026", "Ctrl \u21E7 Esc", () => MacSys.Run("taskmgr.exe")), Mi.L,
                new Mi("Sleep", null, () => WF.Application.SetSuspendState(WF.PowerState.Suspend, false, false)), new Mi("Restart\u2026", null, () => { if (Sure("Restart", "Restart this computer now? Save your work first.")) MacSys.Run("shutdown.exe", "/r /t 0"); }), new Mi("Shut Down\u2026", null, () => { if (Sure("Shut Down", "Shut this computer down now? Save your work first.")) MacSys.Run("shutdown.exe", "/s /t 0"); }), Mi.L,
                new Mi("Lock Screen", "Ctrl Alt L", App.I.LockNow), new Mi("Log Out\u2026", null, () => { if (Sure("Log Out", "Sign out now? Save your work first.")) MacSys.Run("shutdown.exe", "/l"); }) };
        }
        internal List<Mi> Power() { return new List<Mi> { new Mi { Text = "Battery", Head = true }, new Mi(Math.Round(M.Level * 100) + "%, " + (M.Plugged ? "plugged in" : "on battery"), null, null), Mi.L, new Mi("Battery Settings\u2026", null, () => MacSys.Run("ms-settings:batterysaver")) }; }
        internal List<Mi> AppMenu(IntPtr h, string n)
        {
            bool f = n == "Finder" || h == IntPtr.Zero; List<Mi> l = new List<Mi> { new Mi("Hide " + n, null, f ? (Action)null : () => MacSys.ShowWindow(h, 6)), new Mi("Hide Others", null, () => { foreach (IntPtr o in MacSys.Others(h)) MacSys.ShowWindow(o, 6); }), Mi.L, new Mi("Quit " + n, null, f ? (Action)null : () => { foreach (IntPtr o in MacSys.Windows(h)) MacSys.PostMessage(o, 0x10, IntPtr.Zero, IntPtr.Zero); }) }; return l;
        }
        internal List<Mi> Menu(string which, IntPtr h, string n)
        {
            bool f = n == "Finder"; Func<string, string, string, Mi> k = (t, key, keys) => new Mi(t, key, () => MacSys.Keys(keys)); Func<string, Environment.SpecialFolder, Mi> go = (t, d) => new Mi(t, null, () => MacSys.Run(Environment.GetFolderPath(d)));
            if (which == "File") return f ? new List<Mi> { new Mi("New Finder Window", "Win E", () => MacSys.Keys("win+e")), k("Close Window", "Ctrl W", "ctrl+w") } : new List<Mi> { k("New", "Ctrl N", "ctrl+n"), k("Open\u2026", "Ctrl O", "ctrl+o"), Mi.L, k("Save", "Ctrl S", "ctrl+s"), k("Save As\u2026", "Ctrl \u21E7 S", "ctrl+shift+s"), Mi.L, k("Print\u2026", "Ctrl P", "ctrl+p"), Mi.L, new Mi("Close Window", "Alt F4", () => MacSys.PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero)) };
            if (which == "Edit") return new List<Mi> { k("Undo", "Ctrl Z", "ctrl+z"), k("Redo", "Ctrl Y", "ctrl+y"), Mi.L, k("Cut", "Ctrl X", "ctrl+x"), k("Copy", "Ctrl C", "ctrl+c"), k("Paste", "Ctrl V", "ctrl+v"), k("Select All", "Ctrl A", "ctrl+a"), Mi.L, k("Find\u2026", "Ctrl F", "ctrl+f"), k("Emoji & Symbols", "Win .", "win+.") };
            if (which == "View") return new List<Mi> { k("Zoom In", "Ctrl +", "ctrl+plus"), k("Zoom Out", "Ctrl \u2212", "ctrl+minus"), k("Actual Size", "Ctrl 0", "ctrl+0"), Mi.L, k("Full Screen", "F11", "f11") };
            if (which == "Go") return new List<Mi> { go("Home", Environment.SpecialFolder.UserProfile), go("Desktop", Environment.SpecialFolder.DesktopDirectory), go("Documents", Environment.SpecialFolder.MyDocuments), new Mi("Downloads", null, () => MacSys.Run("shell:Downloads")), go("Pictures", Environment.SpecialFolder.MyPictures), go("Music", Environment.SpecialFolder.MyMusic), Mi.L, new Mi("Computer", null, () => MacSys.Run("shell:MyComputerFolder")), new Mi("Bin", null, () => MacSys.Run("shell:RecycleBinFolder")) };
            if (which == "Window") { List<Mi> l = new List<Mi> { new Mi("Minimize", null, f ? (Action)null : () => MacSys.ShowWindow(h, 6)), new Mi("Zoom", null, f ? (Action)null : () => MacSys.ShowWindow(h, MacSys.IsZoomed(h) ? 9 : 3)), Mi.L, k("Left Half", "Win \u2190", "win+left"), k("Right Half", "Win \u2192", "win+right"), k("Show Desktop", "Win D", "win+d") }; List<IntPtr> w = f ? new List<IntPtr>() : MacSys.Windows(h); if (w.Count > 0) { l.Add(Mi.L); foreach (IntPtr q in w.Take(8)) { IntPtr z = q; string t = MacSys.Title(q); l.Add(new Mi(t.Length > 46 ? t.Substring(0, 45) + "\u2026" : t, null, () => { if (MacSys.IsIconic(z)) MacSys.ShowWindow(z, 9); Win.SetForegroundWindow(z); }) { Check = q == h }); } } return l; }
            return new List<Mi> { k(n + " Help", "F1", "f1"), new Mi("Get Help with Windows", null, () => MacSys.Run("ms-contact-support:")) };
        }
        public void Dispose() { Shut(); Save(); if (dock != null) dock.Close(); dock = null; Shell.ShowTaskbar(); slow.Stop(); outside.Stop(); if (hook != IntPtr.Zero) MacSys.UnhookWinEvent(hook); hook = IntPtr.Zero; foreach (Window w in new Window[] { notes, todos }) if (w != null) w.Close(); foreach (MacWidget w in widgets.ToArray()) w.Close(); widgets.Clear(); if (bar != null) bar.Close(); }
    }
}
