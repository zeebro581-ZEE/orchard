// Start, tray, the clock's minute, and keeping the desktop layer where it belongs.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using Microsoft.Win32;
using WF = System.Windows.Forms;

[assembly: AssemblyTitle("Orchard")]
[assembly: AssemblyProduct("Orchard")]
[assembly: AssemblyVersion("0.1.1.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

namespace Orchard
{
    public sealed class App
    {
        public static App I; public readonly Store Store; public readonly Painter Full; public readonly string[] Args;
        public static string Exe { get { return Assembly.GetExecutingAssembly().Location; } }
        readonly Dispatcher ui = Dispatcher.CurrentDispatcher; readonly List<Layer> layers = new List<Layer>(); DispatcherTimer minute; Press press; WF.NotifyIcon tray; Gallery gallery; int turn; public string LastError;
        static string Tag { get { string c = Environment.GetEnvironmentVariable("RUSTYFILES_CONFIG_DIR"); return "Local\\orchard-" + (c == null ? "user" : ((uint)c.ToUpperInvariant().GetHashCode()).ToString("x")); } }

        public static string DataDir() { return Path.Combine(Environment.GetEnvironmentVariable("RUSTYFILES_CONFIG_DIR") ?? Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "orchard"); }

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public static bool AtSignIn
        {
            get { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("Orchard") != null; }
            set
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                    if (!value) k.DeleteValue("Orchard", false);
                    else
                    {
                        // through `current`, so that it still starts after an update
                        string cur = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(Exe)) ?? "", "current", "orchard.exe");
                        k.SetValue("Orchard", "\"" + (File.Exists(cur) ? cur : Exe) + "\" --background");
                    }
            }
        }

        /// Whether the sign-in entry starts a copy in this folder, and not one installed elsewhere.
        static bool Mine { get { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey)) { string v = k == null ? null : k.GetValue("Orchard") as string, root = Path.GetDirectoryName(Path.GetDirectoryName(Exe)) ?? ""; return v != null && v.IndexOf(root + "\\", StringComparison.OrdinalIgnoreCase) >= 0; } } }

        [STAThread]
        public static int Main(string[] args)
        {
            if (args.Length == 3 && args[0] == "--cut") return CutHere(args[1], args[2]);
            string first = args.Length > 0 ? args[0].ToLowerInvariant() : ""; // what Windows starts a screen saver with: /s show it, /p its little preview, /c its settings
            if (first == "/s" || first == "-s") return Lock.Run(); if (first.StartsWith("/p") || first.StartsWith("-p")) return 0; if (first.StartsWith("/c") || first.StartsWith("-c")) args = new string[0];
            if (first == "--watch" && args.Length == 2) { int who; return int.TryParse(args[1], out who) ? Shell.Watch(who) : 1; }
            if (first == "--mac" && args.Length == 2) { MacState q = Mac.Load(); q.On = args[1] == "on"; Mac.Write(q); return 0; }
            if (first == "--signin" && args.Length == 2) { AtSignIn = args[1] == "on"; return 0; }
            if (first == "--colors" && args.Length == 2) { MacState q = Mac.Load(); q.Own = args[1] == "own"; Mac.Write(q); return 0; }
            if (first == "--widget" && args.Length == 3) { MacState q = Mac.Load(); if (!q.Widgets.Any(w => w.Kind == args[1])) q.Widgets.Add(new WidgetSpot { Kind = args[1], Size = args[2], X = -1, City = Widgets_.Local.Contains(args[1]) ? "Here" : null }); Mac.Write(q); return 0; } // one more widget, where there is room
            if (first == "--lock" && args.Length == 2) { int min; if (args[1] == "off") Lock.Off(); else if (int.TryParse(args[1], out min)) Lock.On(min); else return 1; return 0; }
            bool undo = args.Contains("--uninstall"), mine;
            using (EventWaitHandle open = new EventWaitHandle(false, EventResetMode.AutoReset, Tag + "-open"))
            using (EventWaitHandle quit = new EventWaitHandle(false, EventResetMode.AutoReset, Tag + "-quit"))
            using (Mutex one = new Mutex(false, Tag))
            {
                try { mine = one.WaitOne(0); } catch (AbandonedMutexException) { mine = true; }
                if (undo)
                {
                    if (!mine) { quit.Set(); try { mine = one.WaitOne(15000); } catch (AbandonedMutexException) { mine = true; } }
                    if (Mine) AtSignIn = false; Lock.Off(); if (mine) one.ReleaseMutex(); return 0;
                }
                if (!mine) { if (!args.Contains("--background")) open.Set(); return 0; }
                try { new App(args).Run(open, quit, !args.Contains("--background")); } finally { one.ReleaseMutex(); }
            }
            return 0;
        }

        public static int CutHere(string photo, string to) { try { Subject.Cut(photo, to + ".part"); File.Move(to + ".part", to); return 0; } catch (InvalidDataException) { return 2; } catch (Exception e) { Console.Error.WriteLine(e); return 1; } }

        /// Find the subject in the background; `then` gets the mask's name, or null when the photo has none.
        public void FindSubject(string image, Action<string> then)
        {
            if (!Subject.Here) { then(null); return; } string n = Guid.NewGuid().ToString("N").Substring(0, 12) + ".png";
            Task.Run(() =>
            {
                System.Diagnostics.ProcessStartInfo i = new System.Diagnostics.ProcessStartInfo(Exe, "--cut \"" + Store.Path_(image) + "\" \"" + Store.Path_(n) + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true };
                using (System.Diagnostics.Process p = System.Diagnostics.Process.Start(i)) { try { p.PriorityClass = System.Diagnostics.ProcessPriorityClass.BelowNormal; } catch (Exception) { } string err = p.StandardError.ReadToEnd(); p.WaitForExit(); if (p.ExitCode == 1) Log(new Exception("Subject: " + err)); return p.ExitCode == 0; }
            }).ContinueWith(t => ui.BeginInvoke((Action)(() => { if (t.IsFaulted) Log(t.Exception); then(!t.IsFaulted && t.Result ? n : null); })));
        }

        public App(string[] args)
        {
            I = this; Args = args; string here = Path.GetDirectoryName(Exe);
            Faces.Folder = Path.Combine(here, "fonts"); Faces.Own = Path.Combine(DataDir(), "fonts"); Store = new Store(DataDir()); Renderer.Battery = () => { float f = WF.SystemInformation.PowerStatus.BatteryLifePercent; return f < 0 || f > 1 ? 1 : f; }; Full = new Painter(Store);
        }

        void Run(EventWaitHandle open, EventWaitHandle quit, bool show)
        {
            System.Windows.Application app = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
            app.DispatcherUnhandledException += (o, e) => { Log(e.Exception); e.Handled = true; if (gallery != null) gallery.Close(); };
            press = new Press(); press.Wanted = () => gallery == null && Store.S.LongPress; press.Long = Open; press.Hot = Open; press.Now = LockNow; press.Find = () => { if (mac != null) mac.Search(); }; press.Pad.Wanted = () => { Win.POINT q; Win.GetCursorPos(out q); return gallery == null && Store.S.On && Store.S.Swipe && Press.IsDesktop(q); }; press.Pad.Swipe = Slide; press.Shell = () => { Drop(); Refresh(); };
            RegisteredWaitHandle a = ThreadPool.RegisterWaitForSingleObject(open, (o, t) => ui.BeginInvoke((Action)Open), null, -1, false), b = ThreadPool.RegisterWaitForSingleObject(quit, (o, t) => ui.BeginInvoke((Action)Quit), null, -1, true);
            Tray();
            minute = new DispatcherTimer(DispatcherPriority.Background); minute.Tick += (o, e) => { Refresh(); Next(); }; Next();
            // Windows also says this each time a window joins the desktop, ours included: only monitors that really differ count
            EventHandler display = (o, e) => ui.BeginInvoke((Action)(() => { if (Store.S.On && !layers.Select(l => l.Area).SequenceEqual(WF.Screen.AllScreens.Select(x => x.Bounds))) Refresh(); }));
            PowerModeChangedEventHandler power = (o, e) => { if (e.Mode == PowerModes.Resume) ui.BeginInvoke((Action)(() => { Refresh(); Next(); })); };
            SystemEvents.DisplaySettingsChanged += display; SystemEvents.PowerModeChanged += power;
            try { Lock.Again(); } catch (Exception e) { Log(e); }
            Refresh(); if (show) ui.BeginInvoke(DispatcherPriority.Background, (Action)Open);
            Warm(); DispatcherTimer soon = new DispatcherTimer(DispatcherPriority.ApplicationIdle) { Interval = TimeSpan.FromSeconds(3) }; soon.Tick += (o, e) => { soon.Stop(); if (gallery == null) Rehearse(); }; soon.Start(); app.Run();
            SystemEvents.DisplaySettingsChanged -= display; SystemEvents.PowerModeChanged -= power; a.Unregister(null); b.Unregister(null);
            if (!Store.Flush()) Log(new IOException("The last changes could not be saved.")); if (mac != null) mac.Dispose(); minute.Stop(); Drop(); press.Dispose(); tray.Visible = false; tray.Dispose();
        }

        /// Have the program's own code translated now, in the background, instead of in the middle of the first animation.
        public static Task Warm()
        {
            return Task.Run(() =>
            {
                Thread.CurrentThread.Priority = ThreadPriority.BelowNormal;
                try { foreach (Type t in Assembly.GetExecutingAssembly().GetTypes()) if (!t.ContainsGenericParameters) foreach (MethodBase m in t.GetMethods(BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Cast<MethodBase>().Concat(t.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))) if (!m.IsAbstract && !m.ContainsGenericParameters && (m.Attributes & MethodAttributes.PinvokeImpl) == 0) try { System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(m.MethodHandle); } catch (Exception) { } }
                finally { Thread.CurrentThread.Priority = ThreadPriority.Normal; }
            });
        }

        /// The first window of a program takes its time. So it is a tiny one that nobody sees, not the gallery.
        public void Rehearse()
        {
            Gallery g = new Gallery(Store) { Width = 8, Height = 8, ShowActivated = false, Topmost = false, Rehearsal = true }; g.Left = -30000; g.Top = -30000; g.Show();
            DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) }; t.Tick += (o, e) => { t.Stop(); g.Close(); }; t.Start();
        }

        public void Say(string head, string text) { tray.ShowBalloonTip(8000, head, text, WF.ToolTipIcon.None); }
        void Try(Action a) { try { a(); } catch (Exception e) { Log(e); tray.ShowBalloonTip(5000, "That did not work", e.Message, WF.ToolTipIcon.Warning); } }

        public void Log(Exception e) { LastError = e.ToString(); try { File.AppendAllText(Path.Combine(Store.Dir, "errors.log"), DateTime.Now.ToString("s") + " " + e + "\r\n"); } catch (Exception) { } }
        public void Quit() { if (gallery != null) gallery.Close(); System.Windows.Application.Current.Shutdown(); }

        void Next() { minute.Stop(); DateTime n = DateTime.Now; minute.Interval = TimeSpan.FromMilliseconds(60000 - (n.Second * 1000 + n.Millisecond) + 40); minute.Start(); }

        public void LockNow() { if (Lock.Minutes == 0) tray.ShowBalloonTip(4000, "The lock view is off", "Turn it on from this icon's menu: Lock view.", WF.ToolTipIcon.Info); else { if (gallery != null) gallery.Close(); Lock.Now(press.Handle); } }

        Mac mac; Pix wallNow;
        /// The menu bar and the widgets, over the scene that is on the desktop.
        void MacOn(bool on) { if (mac != null) { mac.Dispose(); mac = null; } if (on) { mac = new Mac(); if (!mac.S.On) { mac.S.On = true; mac.Save(); } mac.Start(wallNow); } else { MacState q = Mac.Load(); q.On = false; Mac.Write(q); } }

        void Tray()
        {
            WF.ContextMenuStrip m = new WF.ContextMenuStrip();
            m.Items.Add("Open wallpapers\tCtrl+Alt+W", null, (o, e) => Open());
            WF.ToolStripMenuItem on = new WF.ToolStripMenuItem("Show on desktop"), lp = new WF.ToolStripMenuItem("Long-press the desktop to open"), st = new WF.ToolStripMenuItem("Start with Windows"), sw = new WF.ToolStripMenuItem("Swipe the desktop with two fingers"); sw.Click += (o, e) => { Store.S.Swipe = !Store.S.Swipe; Store.Save(); };
            on.Click += (o, e) => { Store.S.On = !Store.S.On; Store.Save(); Refresh(); }; lp.Click += (o, e) => { Store.S.LongPress = !Store.S.LongPress; Store.Save(); }; st.Click += (o, e) => { AtSignIn = !AtSignIn; };
            WF.ToolStripMenuItem mc = new WF.ToolStripMenuItem("Mac desktop");
            WF.ToolStripMenuItem lk = new WF.ToolStripMenuItem("Lock view"), now = new WF.ToolStripMenuItem("Lock now\tCtrl+Alt+L"), off = new WF.ToolStripMenuItem("Off"); now.Click += (o, e) => press.Now(); off.Click += (o, e) => Try(Lock.Off); lk.DropDownItems.Add(now); lk.DropDownItems.Add(new WF.ToolStripSeparator());
            foreach (int q in new[] { 1, 2, 5, 10, 15, 30 }) { int n = q; WF.ToolStripMenuItem i2 = new WF.ToolStripMenuItem("After " + n + (n == 1 ? " minute" : " minutes")) { Tag = n }; i2.Click += (o, e) => Try(() => Lock.On(n)); lk.DropDownItems.Add(i2); } lk.DropDownItems.Add(off);
            lk.DropDownOpening += (o, e) => { int n = Lock.Minutes; now.Enabled = n > 0; off.Checked = n == 0; foreach (WF.ToolStripMenuItem i2 in lk.DropDownItems.OfType<WF.ToolStripMenuItem>()) if (i2.Tag != null) i2.Checked = (int)i2.Tag == n; };
            m.Items.AddRange(new WF.ToolStripItem[] { new WF.ToolStripSeparator(), mc, lk, on, lp, sw, st, new WF.ToolStripSeparator() }); m.Items.Add("Quit", null, (o, e) => Quit());
            mc.Click += (o, e) => Try(() => MacOn(mac == null)); WF.ToolStripMenuItem rc = new WF.ToolStripMenuItem("Use rustyfiles' colors"); m.Items.Insert(m.Items.IndexOf(mc) + 1, rc); rc.Click += (o, e) => { MacState q = mac != null ? mac.S : Mac.Load(); q.Own = !q.Own; Look.Follow = !q.Own; if (mac != null) { mac.Save(); mac.Looked(); } else Mac.Write(q); };
            m.Opening += (o, e) => { mc.Checked = mac != null; rc.Checked = !(mac != null ? mac.S : Mac.Load()).Own; on.Checked = Store.S.On; lp.Checked = Store.S.LongPress; sw.Checked = Store.S.Swipe; st.Checked = AtSignIn; };
            Icon i; try { i = Icon.ExtractAssociatedIcon(Exe); } catch (Exception) { i = SystemIcons.Application; }
            tray = new WF.NotifyIcon { Icon = i, Text = "Orchard: long-press the desktop", ContextMenuStrip = m, Visible = true }; tray.MouseClick += (o, e) => { if (e.Button == WF.MouseButtons.Left) Open(); };
        }

        Renderer.Places at;
        void Drop() { foreach (Layer l in layers) l.Dispose(); layers.Clear(); }

        /// Draw the chosen scene for every monitor, off the window thread, and show it. `then` runs once it is on the desktop.
        public void Refresh(Action then = null)
        {
            int me = ++turn;
            if (!Store.S.On) { Drop(); if (then != null) then(); return; }
            Scene s = Store.Active.Copy(); Rectangle[] areas = WF.Screen.AllScreens.Select(x => x.Bounds).ToArray(); Rectangle first = WF.Screen.PrimaryScreen.Bounds; Renderer.Places spot = new Renderer.Places();
            Task.Run(() => areas.Select(r => Full.Draw(s, r.Width, r.Height, r == first ? spot : new Renderer.Places()).ToBitmap()).ToArray()).ContinueWith(t => ui.BeginInvoke((Action)(() =>
            {
                if (t.IsFaulted) { Log(t.Exception); if (then != null) then(); return; }
                if (me == turn) { at = spot; shownId = s.Id; Put(areas, t.Result); int n0 = Array.IndexOf(areas, first); wallNow = n0 >= 0 && layers.Count > n0 && layers[n0].Picture != null ? Pix.From(layers[n0].Picture) : null; if (mac != null) mac.Behind(wallNow); else if (!macAsked) { macAsked = true; if (Mac.Load().On) Try(() => MacOn(true)); } } else foreach (Bitmap b in t.Result) b.Dispose();
                if (then != null) then();
            })));
        }

        void Put(Rectangle[] areas, Bitmap[] pics)
        {
            IntPtr worker = Win.Worker();
            if (layers.Count != areas.Length || layers.Any(l => !Win.IsWindow(l.Handle) || l.Parent != worker) || !layers.Select(l => l.Area).SequenceEqual(areas)) Drop();
            if (worker == IntPtr.Zero) { foreach (Bitmap b in pics) b.Dispose(); return; } // no desktop right now: tried again next minute
            for (int i = 0; i < areas.Length; i++) { if (layers.Count <= i) layers.Add(new Layer(areas[i], worker)); layers[i].Show(pics[i]); }
        }
        public int LayerCount { get { return layers.Count; } }
        public System.Windows.Window Window { get { return gallery; } }

        /// What is on the main monitor now, for the gallery to start from without drawing anything.
        public System.Windows.Media.Imaging.BitmapSource Shown(out Renderer.Places where)
        {
            if (Ready != null) { where = ReadyAt; return Ready; } where = at; Rectangle b = WF.Screen.PrimaryScreen.Bounds; Layer l = layers.FirstOrDefault(x => x.Area == b); if (l == null || l.Picture == null || at == null || shownId != Store.Active.Id) return null;
            Pix p = Pix.From(l.Picture); System.Windows.Media.Imaging.BitmapSource r = System.Windows.Media.Imaging.BitmapSource.Create(p.W, p.H, 96, 96, System.Windows.Media.PixelFormats.Bgr32, null, p.B, p.W * 4); r.Freeze(); return r;
        }
        internal System.Windows.Media.Imaging.BitmapSource Ready; internal Renderer.Places ReadyAt; // set by the tests, which leave the desktop alone
        string shownId; bool macAsked;
        /// Small pictures of the scenes from the last time, shown until fresh ones are drawn.
        public readonly Dictionary<string, KeyValuePair<System.Windows.Media.Imaging.BitmapSource, Renderer.Places>> Kept = new Dictionary<string, KeyValuePair<System.Windows.Media.Imaging.BitmapSource, Renderer.Places>>();

        /// Two fingers on the desktop: slide to the next or the previous wallpaper.
        void Slide(int by) { int i = Store.S.Scenes.IndexOf(Store.Active) + by; if (gallery == null && i >= 0 && i < Store.S.Scenes.Count) Open(by); }
        public void Open() { Open(0); }
        void Open(int slide)
        {
            if (gallery != null) { gallery.Activate(); return; }
            gallery = new Gallery(Store, slide); gallery.Closed += (o, e) => { gallery = null; Store.Tidy(); GC.Collect(); }; gallery.Show(); gallery.Activate();
        }
    }
}
