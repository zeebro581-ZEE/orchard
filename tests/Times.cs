// Prayer times against those of api.aladhan.com for six cities in four seasons (prayer-times.txt), and the turn from one prayer to the next.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Scenery
{
    static class Times
    {
        static int Main(string[] a)
        {
            int bad = 0, n = 0;
            foreach (string line in File.ReadAllLines(a[0]))
            {
                string[] q = line.Split('|'); City c = City.Get(q[0], "Dubai"); DateTime d = DateTime.ParseExact(q[1], "dd-MM-yyyy", null), up = c.Sunrise(d); DateTime[] p = c.Prayers(d), mine = { p[0], up, p[1], p[2], p[3], p[4] };
                for (int i = 0; i < 6; i++) { double off = (mine[i].TimeOfDay - TimeSpan.Parse(q[i + 2])).TotalMinutes; if (c.Fajr == 18.2) off += i == 1 ? 3 : i == 3 ? -3 : 0; n++; if (Math.Abs(off) > 1) { bad++; Console.WriteLine(line + ": " + i + " is " + off + " minutes off"); } } // the list leaves out two of the Emirates' margins
            }
            City x = City.Get("Dubai", "Dubai"); DateTime day = new DateTime(2027, 1, 1); DateTime[] t = x.Prayers(day);
            for (int i = 0; i < 5; i++) { List<KeyValuePair<string, DateTime>> l = Widgets_.Around(x, t[i]); if (l.Last(k => k.Value <= t[i]).Value != t[i] || l.Last(k => k.Value <= t[i].AddSeconds(-1)).Value == t[i]) { bad++; Console.WriteLine("prayer " + i + " does not begin at its time"); } n++; }
            Console.WriteLine(n + " checks, " + bad + " wrong"); return bad;
        }
    }
}
