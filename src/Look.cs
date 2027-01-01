// rustyfiles' appearance, from its look.json: light or dark, and the accent. Read again when the file changes.
using System;
using System.IO;
using System.Web.Script.Serialization;
using System.Windows.Media;

namespace Scenery
{
    static class Look
    {
        /// Off: Windows' light or dark and the Mac's blue (tray icon, "Use rustyfiles' colors").
        public static bool Follow = true; static bool? dark; static Brush accent; static DateTime at; static readonly Brush blue = Ui.Solid(255, 0, 103, 255);
        static string File_ { get { string f = Environment.GetEnvironmentVariable("RUSTYFILES_LOOK"); return !string.IsNullOrEmpty(f) ? f : Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(App.Exe)) ?? "") ?? "", "look.json"); } }
        public static bool Dark { get { return Follow && dark.HasValue ? dark.Value : MacSys.Dark; } }
        public static Brush Accent { get { return Follow && accent != null ? accent : blue; } }
        /// True when there is something new. A file that cannot be read leaves what was there.
        public static bool Read()
        {
            try
            {
                string f = File_; if (!File.Exists(f)) return false; DateTime t = File.GetLastWriteTimeUtc(f); if (t == at) return false; dynamic j = new JavaScriptSerializer().DeserializeObject(File.ReadAllText(f)); bool d = (string)j["theme"] != "light"; Color c = (Color)ColorConverter.ConvertFromString(((string)j["accent"]).Substring(0, 7)); at = t;
                double l = c.R * .3 + c.G * .59 + c.B * .11, k = l > 140 ? 140 / l : 1; SolidColorBrush b = new SolidColorBrush(Color.FromRgb((byte)(c.R * k), (byte)(c.G * k), (byte)(c.B * k))); b.Freeze(); bool news = dark != d || accent == null || ((SolidColorBrush)accent).Color != b.Color; dark = d; accent = b; return news && Follow; // the letters on it are white
            }
            catch (Exception) { return false; }
        }
    }
}
