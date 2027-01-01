// The lock view: the scene over the whole screen, as a screen saver of Windows. Orchard does not lock anything itself and asks for no
// password: Windows starts the view, and Windows asks to sign in when it ends, also when it ends because of an error.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using WF = System.Windows.Forms;

namespace Orchard
{
    public static class Lock
    {
        public sealed class State { public int Minutes { get; set; } public Dictionary<string, string> Before { get; set; } }
        static readonly string[] Names = { "SCRNSAVE.EXE", "ScreenSaveActive", "ScreenSaverIsSecure", "ScreenSaveTimeOut" };
        static bool Test { get { return Environment.GetEnvironmentVariable("RUSTYFILES_CONFIG_DIR") != null; } } // a test copy leaves Windows' settings alone
        static string Key { get { return Test ? @"Software\OrchardTest" : @"Control Panel\Desktop"; } }
        static string File_ { get { return Path.Combine(App.DataDir(), "lock.json"); } }
        static string Saver { get { return Path.Combine(Path.GetDirectoryName(App.Exe), "orchard.scr"); } }
        [DllImport("user32.dll")] static extern bool SystemParametersInfo(int a, int b, IntPtr c, int d);
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);

        static State Read() { try { return File.Exists(File_) ? new JavaScriptSerializer().Deserialize<State>(File.ReadAllText(File_)) : null; } catch (Exception) { return null; } }
        static string Get(string n) { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Key)) return k == null ? null : k.GetValue(n) as string; }
        static bool Ours { get { return (Get("SCRNSAVE.EXE") ?? "").EndsWith("orchard.scr", StringComparison.OrdinalIgnoreCase); } }
        /// Minutes until it comes by itself, or 0 when it is off.
        public static int Minutes { get { State s = Read(); return s != null && Ours ? s.Minutes : 0; } }

        /// After an update the saver of the version before is gone: name the one beside this program.
        public static void Again() { int n = Minutes; if (n > 0 && (!Saver.Equals(Get("SCRNSAVE.EXE"), StringComparison.OrdinalIgnoreCase) || !File.Exists(Saver))) On(n); }

        public static void On(int minutes)
        {
            minutes = Math.Max(1, Math.Min(120, minutes)); State s = Read();
            if (s == null || !Ours) s = new State { Before = Names.ToDictionary(n => n, n => Get(n)) }; // what was there before us
            s.Minutes = minutes; Directory.CreateDirectory(App.DataDir()); File.WriteAllText(File_, new JavaScriptSerializer().Serialize(s));
            if (!App.Exe.Equals(Saver, StringComparison.OrdinalIgnoreCase)) File.Copy(App.Exe, Saver, true);
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Key)) { k.SetValue("SCRNSAVE.EXE", Saver); k.SetValue("ScreenSaveActive", "1"); k.SetValue("ScreenSaverIsSecure", "1"); k.SetValue("ScreenSaveTimeOut", (minutes * 60).ToString()); }
            Tell(true, minutes * 60, true);
        }

        /// Put back what was there before, unless someone chose another screen saver in the meantime.
        public static void Off()
        {
            State s = Read();
            if (s != null && Ours)
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Key)) foreach (string n in Names) { string v; if (s.Before != null && s.Before.TryGetValue(n, out v) && v != null) k.SetValue(n, v); else k.DeleteValue(n, false); }
                int t; if (!int.TryParse(Get("ScreenSaveTimeOut"), out t)) t = 900; Tell(Get("ScreenSaveActive") != "0", t, Get("ScreenSaverIsSecure") == "1");
            }
            if (File.Exists(File_)) File.Delete(File_);
        }
        static void Tell(bool active, int seconds, bool secure) { if (Test) return; SystemParametersInfo(0x0F, seconds, IntPtr.Zero, 2); SystemParametersInfo(0x77, secure ? 1 : 0, IntPtr.Zero, 2); SystemParametersInfo(0x11, active ? 1 : 0, IntPtr.Zero, 2); }

        /// Ask Windows to start its screen saver now.
        public static void Now(IntPtr window) { if (Minutes > 0) SendMessage(window, 0x0112, (IntPtr)0xF140, IntPtr.Zero); }

        /// Started by Windows with /s. Anything that goes wrong ends it, and Windows asks to sign in.
        public static int Run()
        {
            Application a = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; App app = new App(new string[0]); a.DispatcherUnhandledException += (o, e) => { app.Log(e.Exception); e.Handled = true; a.Shutdown(); };
            LockView v = new LockView(app, WF.Screen.PrimaryScreen); v.Closed += (o, e) => a.Shutdown(v.Why); foreach (WF.Screen s in WF.Screen.AllScreens) if (!s.Primary) new LockView(null, s).Show(); v.Show(); v.Activate(); return a.Run();
        }
    }

    sealed class LockView : Window
    {
        readonly App app; readonly Grid all = new Grid(); readonly Image pic = new Image { Stretch = Stretch.Fill }; readonly Border dim = new Border { Background = Brushes.Black, Opacity = 0, IsHitTestVisible = false }; readonly TranslateTransform up = new TranslateTransform(); readonly DispatcherTimer minute = new DispatcherTimer(); readonly int pw, ph; readonly double W, H; Win.POINT at; bool going, ready; readonly System.Diagnostics.Stopwatch since = System.Diagnostics.Stopwatch.StartNew(); public int Why; // what ended it: 2 key, 3 click, 4 wheel, 5 touch, 6 mouse moved

        /// Without `app` it is the black cover of another monitor.
        public LockView(App a, WF.Screen s)
        {
            app = a; Win.GetCursorPos(out at); double k = WF.Screen.PrimaryScreen.Bounds.Width / SystemParameters.PrimaryScreenWidth; pw = s.Bounds.Width; ph = s.Bounds.Height; W = pw / k; H = ph / k; Title = "Orchard lock view"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; Background = Brushes.Black; Cursor = Cursors.None; WindowStartupLocation = WindowStartupLocation.Manual; Left = s.Bounds.X / k; Top = s.Bounds.Y / k; Width = W; Height = H; Content = all;
            if (app == null) return; all.Children.Add(pic); all.Children.Add(dim); all.RenderTransform = up; double u = H / 1600;
            all.Children.Add(new Border { Width = 264 * u, Height = 9 * u, CornerRadius = new CornerRadius(4.5 * u), Background = Ui.White, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 15 * u) });
            all.Opacity = 0; Draw(); minute.Tick += (o, e) => { Draw(); Next(); }; Next();
            DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(60) }; t.Tick += (o, e) => { t.Stop(); dim.BeginAnimation(OpacityProperty, new DoubleAnimation(.62, TimeSpan.FromSeconds(2.5))); }; t.Start(); // as the phone's always-on display
            Closed += (o, e) => { minute.Stop(); t.Stop(); };
        }
        void Next() { DateTime n = DateTime.Now; minute.Interval = TimeSpan.FromMilliseconds(60000 - n.Second * 1000 - n.Millisecond + 40); minute.Start(); }

        void Draw()
        {
            Scene s = app.Store.Active.Copy(); Task.Run(() => { Pix p = app.Full.Draw(s, pw, ph, new Renderer.Places()); BitmapSource b = BitmapSource.Create(pw, ph, 96, 96, PixelFormats.Bgr32, null, p.B, pw * 4); b.Freeze(); return b; }).ContinueWith(t => Dispatcher.BeginInvoke((Action)(() =>
            {
                if (t.IsFaulted) { app.Log(t.Exception); Close(); return; } pic.Source = t.Result; if (ready) return; ready = true; all.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(420)));
            })));
        }

        /// Up and away, like the phone's; then Windows takes over.
        internal void Leave()
        {
            if (going) return; going = true; if (app == null) { foreach (Window w in Application.Current.Windows) { LockView v = w as LockView; if (v != null && v.app != null) v.Leave(); } return; }
            DoubleAnimation a = new DoubleAnimation(-H, TimeSpan.FromMilliseconds(330)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } }; a.Completed += (o, e) => Close(); up.BeginAnimation(TranslateTransform.YProperty, a);
        }
        /// The keys and the hand that started it do not end it at once.
        void Wake(int why) { if (since.ElapsedMilliseconds < 900) { Win.GetCursorPos(out at); return; } if (Why == 0) Why = why; Leave(); }
        protected override void OnPreviewKeyDown(KeyEventArgs e) { e.Handled = true; if (!e.IsRepeat) Wake(2); }
        protected override void OnPreviewMouseDown(MouseButtonEventArgs e) { Wake(3); }
        protected override void OnPreviewMouseWheel(MouseWheelEventArgs e) { Wake(4); }
        protected override void OnPreviewTouchDown(TouchEventArgs e) { Wake(5); }
        protected override void OnPreviewMouseMove(MouseEventArgs e) { Win.POINT p; Win.GetCursorPos(out p); if (Math.Abs(p.X - at.X) > 14 || Math.Abs(p.Y - at.Y) > 14) Wake(6); }
    }
}
