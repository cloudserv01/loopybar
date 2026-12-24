using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Automation;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Loopybar
{
    // ---------------------------------------------------------------- config

    class Theme { public Color Main, Glow; }

    class Config
    {
        public static readonly string Dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Loopybar");
        public static readonly string FilePath = Path.Combine(Dir, "config.json");

        public string Preset = "indx-orange";
        public Color Fill = ColorTranslator.FromHtml("#1C1C1F"); public bool AutoFill = true;
        public Color Text = ColorTranslator.FromHtml("#D2D1CC");
        public Dictionary<string, Theme> Presets = new Dictionary<string, Theme>(StringComparer.OrdinalIgnoreCase);
        public bool Animate = true, Wave = true, DarkTaskbar = true, Weather = true, AllEdges = false; public string Texture = "scales";
        public string City = "", Units = "fahrenheit";
        public string TimeFormat = "h:mm tt", DateFormat = "MM/dd/yy";
        public Dictionary<string, string[]> Names = new Dictionary<string, string[]>();

        public Theme Theme
        {
            get { Theme t; return Presets.TryGetValue(Preset, out t) ? t : Presets["indx-orange"]; }
        }

        public Config()
        {
            Add("indx-orange", "#FF6A13", "#FF9E44");
            Add("cyber-cyan", "#00B8F0", "#7AE8FF");
            Add("matrix-green", "#1FCF4A", "#8CFF9E");
            Add("crimson-pulse", "#E0152F", "#FF5A6B");
            Add("ultra-purple", "#9B4DFF", "#C79BFF");
            Add("mono-silver", "#B9B9BE", "#F2F2F2");
            Names["chevron"] = new[] { "show hidden icons", "hide hidden icons", "notification chevron" };
            Names["net"] = new[] { "network" };
            Names["volume"] = new[] { "volume", "speakers", "headphones" };
            Names["battery"] = new[] { "power", "battery" };
            Names["clock"] = new[] { "clock" };
            Names["bell"] = new[] { "notifications", "action center" };
        }

        void Add(string name, string main, string glow)
        {
            Presets[name] = new Theme { Main = ColorTranslator.FromHtml(main), Glow = ColorTranslator.FromHtml(glow) };
        }

        static Color Col(object o, Color fallback)
        {
            try { return o == null ? fallback : ColorTranslator.FromHtml((string)o); } catch { return fallback; }
        }

        public static Config Load()
        {
            var c = new Config();
            if (!File.Exists(FilePath)) return c;
            var j = new JavaScriptSerializer().DeserializeObject(File.ReadAllText(FilePath)) as Dictionary<string, object>;
            if (j == null) return c;
            object v;
            if (j.TryGetValue("preset", out v)) c.Preset = Convert.ToString(v);
            if (j.TryGetValue("fill", out v)) { c.AutoFill = "auto".Equals(v); if (!c.AutoFill) c.Fill = Col(v, c.Fill); }
            if (j.TryGetValue("text", out v)) c.Text = Col(v, c.Text);
            if (j.TryGetValue("animate", out v)) c.Animate = Convert.ToBoolean(v);
            if (j.TryGetValue("texture", out v)) c.Texture = Convert.ToString(v).ToLowerInvariant();
            if (j.TryGetValue("edges", out v)) c.AllEdges = "all".Equals(v);
            if (j.TryGetValue("wave", out v)) c.Wave = Convert.ToBoolean(v);
            if (j.TryGetValue("darkTaskbar", out v)) c.DarkTaskbar = Convert.ToBoolean(v);
            if (j.TryGetValue("timeFormat", out v)) c.TimeFormat = Convert.ToString(v);
            if (j.TryGetValue("dateFormat", out v)) c.DateFormat = Convert.ToString(v);
            if (j.TryGetValue("weather", out v) && v is Dictionary<string, object>)
            {
                var w = (Dictionary<string, object>)v;
                if (w.TryGetValue("enabled", out v)) c.Weather = Convert.ToBoolean(v);
                if (w.TryGetValue("city", out v)) c.City = Convert.ToString(v).Trim();
                if (w.TryGetValue("units", out v)) c.Units = Convert.ToString(v);
            }
            if (j.TryGetValue("presets", out v) && v is Dictionary<string, object>)
                foreach (var p in (Dictionary<string, object>)v)
                {
                    var d = p.Value as Dictionary<string, object>;
                    if (d == null) continue;
                    object m, g; d.TryGetValue("main", out m); d.TryGetValue("glow", out g);
                    var main = Col(m, Color.OrangeRed);
                    c.Presets[p.Key] = new Theme { Main = main, Glow = Col(g, main) };
                }
            if (j.TryGetValue("buttonNames", out v) && v is Dictionary<string, object>)
                foreach (var p in (Dictionary<string, object>)v)
                    if (p.Value is object[])
                        c.Names[p.Key] = ((object[])p.Value).Select(x => Convert.ToString(x).ToLowerInvariant()).ToArray();
            return c;
        }
    }

    // ---------------------------------------------------------------- drawing

    class Zone
    {
        public string Kind;
        public Rectangle R;
        public string Name = "";
    }

    class Painter
    {
        public const int Steps = 20;          // one fade cycle, 20 steps of 4/60 s
        readonly PrivateFontCollection fonts = new PrivateFontCollection();
        readonly Dictionary<int, Font> cache = new Dictionary<int, Font>();

        static readonly string[] Logo = { "###.###", "###.###", "###.###", ".......", "###.###", "###.###", "###.###" };
        static readonly Dictionary<string, string[]> Icons = new Dictionary<string, string[]> {
            { "chevron", new[] { ".........", "....#....", "...###...", "..##.##..", ".##...##.", "#.......#", "........." } },
            { "net",     new[] { "..#####..", ".#.....#.", "#..###..#", "..#...#..", "....#....", "....#....", "........." } },
            { "netoff",  new[] { "#.#####.#", ".#.....#.", "#.#.#.#.#", "...#.#...", "..#.#.#..", ".#..#..#.", "#.......#" } },
            { "volume",  new[] { "...#...#.", "..##.#..#", "####..#.#", "####..#.#", "####..#.#", "..##.#..#", "...#...#." } },
            { "volumelow", new[] { "...#.....", "..##.....", "####.#...", "####.#...", "####.#...", "..##.....", "...#....." } },
            { "mute",    new[] { "...#.....", "..##.....", "####.#.#.", "####..#..", "####.#.#.", "..##.....", "...#....." } },
            { "bell",    new[] { "....#....", "..#####..", "..#####..", "..#####..", ".#######.", ".........", "....#...." } },
            { "sun",     new[] { "....#....", ".#.....#.", "...###...", "#..###..#", "...###...", ".#.....#.", "....#...." } },
            { "moon",    new[] { "...###...", "..##.....", ".##......", ".##......", ".##...#..", "..#####..", "...###..." } },
            { "cloud",   new[] { ".........", "...###...", "..#####..", ".########", "#########", ".#######.", "........." } },
            { "rain",    new[] { "...###...", ".#######.", "#########", ".........", ".#..#..#.", "#..#..#..", "........." } },
            { "snow",    new[] { "...###...", ".#######.", "#########", ".........", ".#..#..#.", "...#..#..", ".#..#..#." } },
            { "storm",   new[] { "...###...", ".#######.", "#########", "....##...", "...##....", "....##...", "...#....." } },
            { "fog",     new[] { ".#######.", ".........", "#######..", ".........", "..#######", ".........", ".#######." } } };

        public Painter()
        {
            string f = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "PressStart2P-Regular.ttf");
            if (File.Exists(f)) fonts.AddFontFile(f);
        }

        Font FontAt(int px)
        {
            Font f;
            if (!cache.TryGetValue(px, out f))
                cache[px] = f = fonts.Families.Length > 0
                    ? new Font(fonts.Families[0], px, FontStyle.Regular, GraphicsUnit.Pixel)
                    : new Font("Consolas", px * 1.4f, FontStyle.Bold, GraphicsUnit.Pixel);
            return f;
        }

        // Same curve as the matching pixel cursor: bright, down to 35 %, back to bright.
        static double Level(double step) { return 0.35 + 0.65 * (0.5 + 0.5 * Math.Cos(step)); }

        static Color Dim(Color c, double t, int a)
        {
            return Color.FromArgb(a, (int)(c.R * t), (int)(c.G * t), (int)(c.B * t));
        }

        static void Bits(Graphics g, string[] rows, int x, int y, int u, Brush b)
        {
            for (int j = 0; j < rows.Length; j++)
                for (int i = 0; i < rows[j].Length; i++)
                    if (rows[j][i] == '#') g.FillRectangle(b, x + i * u, y + j * u, u, u);
        }

        // Every pixel-font glyph is 8 units wide, so text widths are exact.
        int FitUnit(string s, int width, int max)
        {
            for (int u = max; u > 1; u--) if (s.Length * 8 * u <= width) return u;
            return 1;
        }

        void Str(Graphics g, string s, int x, int y, int u, Color c)
        {
            using (var b = new SolidBrush(c)) g.DrawString(s, FontAt(8 * u), b, x, y, StringFormat.GenericTypographic);
        }

        // A solid outer row, flush with the bar, that breaks up into loose blocks as it fades inwards.
        static void Border(Graphics g, int w, int h, int u, Config c, int frame)
        {
            var th = c.Theme; var rnd = new Random(11);
            int[] alpha = { 255, 170, 95, 45 }; double[] keep = { 1, 0.62, 0.34, 0.14 };
            Action<int, int, int, int> cell = (px, py, depth, along) =>
            {
                double phase = 2 * Math.PI * frame / Steps - (c.Wave ? 2 * Math.PI * (along / 4) / 36.0 : 0);
                using (var b = new SolidBrush(Dim(depth == 1 ? th.Glow : th.Main, Level(phase), alpha[depth]))) g.FillRectangle(b, px, py, u, u);
            };
            int cols = (w + u - 1) / u, rows = (h + u - 1) / u;
            for (int d = 0; d < alpha.Length; d++)
            {
                for (int i = 0; i < cols; i++)
                {
                    if (rnd.NextDouble() < keep[d]) cell(i * u, d * u, d, i);
                    if (c.AllEdges && rnd.NextDouble() < keep[d]) cell(i * u, h - (d + 1) * u, d, i);
                }
                for (int k = 4; c.AllEdges && k < rows - 4; k++)
                {
                    if (rnd.NextDouble() < keep[d]) cell(d * u, k * u, d, k);
                    if (rnd.NextDouble() < keep[d]) cell(w - (d + 1) * u, k * u, d, cols + k);
                }
            }
        }
        // Dark gray backdrop. App icons are left uncovered.
        static void Backdrop(Graphics g, Size bar, int s, Config c, IList<Zone> zones)
        {
            int u = 8 * s; var fill = c.Fill;
            foreach (var z in zones.Where(z => z.Kind == "app"))
            {
                int w = Math.Min(z.R.Width, 26 * s), h = Math.Min(z.R.Height, 26 * s);
                g.ExcludeClip(new Rectangle(z.R.X + (z.R.Width - w) / 2, z.R.Y + (z.R.Height - h) / 2, w, h));
                g.ExcludeClip(new Rectangle(z.R.X, z.R.Bottom - 6 * s, z.R.Width, 6 * s)); // running indicator
            }
            if (c.Texture == "scales") { Scales(g, bar, s, fill); return; }
            var rnd = new Random(7);
            for (int x = 0; x < bar.Width; x += u) // squares, slightly lighter towards the right
                for (int y = 0; y < bar.Height; y += u)
                {
                    int d = (int)(10.0 * x / bar.Width) + rnd.Next(0, 5) * 5 - 6;
                    using (var b = new SolidBrush(Color.FromArgb(Clamp(fill.R + d), Clamp(fill.G + d), Clamp(fill.B + d)))) g.FillRectangle(b, x, y, u, u);
                }
        }

        // Rows of slanted, round-ended strips; each row overlaps the one below it.
        static void Scales(Graphics g, Size bar, int s, Color fill)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var b = new SolidBrush(fill)) g.FillRectangle(b, new Rectangle(Point.Empty, bar));
            float w = 11 * s, step = w * 1.4142f, rowH = 12 * s, len = bar.Height + 2 * rowH;
            for (int row = (int)(bar.Height / rowH) + 1; row >= 0; row--)
                for (int i = -(int)(len / step) - 1; i * step < bar.Width + step + bar.Height + 2 * rowH; i++)
                {
                    float x = i * step - row * rowH, y = row * rowH;
                    if (x > bar.Width + step) continue;
                    double wide = Math.Sin(i * 0.23 + row * 0.55) + 0.6 * Math.Sin(i * 0.61 - row * 0.9); // large light and dark patches
                    int d = (wide > 0.55 ? 24 : wide > -0.25 ? 12 : 0) + ((i * 7 + row * 3) % 4 + 4) % 4 * 2;
                    using (var p = new Pen(Color.FromArgb(Clamp(fill.R + d), Clamp(fill.G + d), Clamp(fill.B + d)), w + 0.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        g.DrawLine(p, x, y, x + len, y - len);
                }
            g.SmoothingMode = SmoothingMode.None;
        }

        static int Clamp(int v) { return Math.Max(0, Math.Min(255, v)); }

        Bitmap mosaic; string mosaicKey; byte[] mosaicMask;

        // Makes the backdrop transparent exactly where the mask says there is an icon.
        static void Cut(Bitmap b, byte[] mask)
        {
            var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
            var px = new byte[d.Stride * b.Height]; Marshal.Copy(d.Scan0, px, 0, px.Length);
            for (int i = 0; i < mask.Length; i++)
                if (mask[i] != 0) for (int k = 0; k < 4; k++) px[i * 4 + k] = (byte)(px[i * 4 + k] * (255 - mask[i]) / 255);
            Marshal.Copy(px, 0, d.Scan0, px.Length); b.UnlockBits(d);
        }

        public void Draw(Graphics g, Size bar, float scale, IList<Zone> zones, Config c, Color back, int frame, string hover, WeatherNow wx, DateTime now, byte[] mask)
        {
            g.SmoothingMode = SmoothingMode.None;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.TextRenderingHint = TextRenderingHint.SingleBitPerPixelGridFit;
            var th = c.Theme;
            int s = Math.Max(1, (int)Math.Round(scale));
            if (c.Texture == "mosaic" || c.Texture == "scales")
            {
                string key = c.Texture + "|" + bar + "|" + s + "|" + c.Fill.ToArgb() + "|" + string.Join(";", zones.Where(z => z.Kind == "app").Select(z => z.R.ToString()));
                if (key != mosaicKey || mask != mosaicMask)
                {
                    if (mosaic != null) mosaic.Dispose();
                    mosaic = new Bitmap(bar.Width, bar.Height, PixelFormat.Format32bppPArgb); mosaicKey = key; mosaicMask = mask;
                    using (var mg = Graphics.FromImage(mosaic)) { mg.PixelOffsetMode = PixelOffsetMode.Half; Backdrop(mg, bar, s, c, mask == null ? zones : new Zone[0]); }
                    if (mask != null && mask.Length == bar.Width * bar.Height) Cut(mosaic, mask);
                }
                g.DrawImage(mosaic, new Rectangle(Point.Empty, bar), 0, 0, bar.Width, bar.Height, GraphicsUnit.Pixel);
            }
            else using (var fill = new SolidBrush(back)) foreach (var z in zones) if (z.Kind != "app") g.FillRectangle(fill, z.R);
            Border(g, bar.Width, bar.Height, 2 * s, c, frame);

            double pulse = Level(2 * Math.PI * frame / Steps);
            foreach (var z in zones)
            {
                if (z.Kind == "app") continue;
                bool hot = z.Kind == hover;
                Color ink = hot ? th.Glow : c.Text;
                var r = z.R;
                int cy = r.Y + r.Height / 2;
                if (z.Kind == "start")
                {
                    int u = 3 * s, x = r.X + (r.Width - 7 * u) / 2, y = cy - 7 * u / 2;
                    using (var b = new SolidBrush(hot ? th.Glow : Dim(th.Main, pulse, 255))) Bits(g, Logo, x, y, u, b);
                }
                else if (z.Kind == "clock")
                {
                    string a = now.ToString(c.TimeFormat, CultureInfo.CurrentCulture), d = now.ToString(c.DateFormat, CultureInfo.InvariantCulture);
                    int ua = FitUnit(a, r.Width, s), ud = FitUnit(d, r.Width, s);
                    Str(g, a, r.Right - a.Length * 8 * ua, cy - 11 * s, ua, hot ? th.Glow : Color.White);
                    Str(g, d, r.Right - d.Length * 8 * ud, cy + 4 * s, ud, ink);
                }
                else if (z.Kind == "weather")
                {
                    string t = wx == null ? "--" : wx.Temp;
                    int iw = 18 * s, tw = t.Length * 8 * s, x = r.X + Math.Max(0, (r.Width - Math.Max(iw, tw)) / 2);
                    bool wide = r.Width >= iw + 6 * s + tw;
                    if (wide) x = r.X + (r.Width - iw - 6 * s - tw) / 2;
                    using (var b = new SolidBrush(wx == null ? Color.Gray : th.Glow))
                        Bits(g, Icons[wx == null ? "cloud" : wx.Icon], wide ? x : r.X + (r.Width - iw) / 2, wide ? cy - 7 * s : cy - 15 * s, 2 * s, b);
                    Str(g, t, wide ? x + iw + 6 * s : r.X + (r.Width - tw) / 2, wide ? cy - 4 * s : cy + 4 * s, s, hot ? th.Glow : c.Text);
                }
                else if (z.Kind == "battery")
                {
                    var m = Regex.Match(z.Name, @"(\d+)\s*%");
                    int pct = m.Success ? Math.Min(100, int.Parse(m.Groups[1].Value)) : 100;
                    int w = 20 * s, h = 10 * s, x = r.X + (r.Width - w - 2 * s) / 2, y = cy - h / 2;
                    using (var b = new SolidBrush(ink)) using (var f = new SolidBrush(back))
                    {
                        g.FillRectangle(b, x, y, w, h); g.FillRectangle(f, x + s, y + s, w - 2 * s, h - 2 * s);
                        g.FillRectangle(b, x + w, y + 3 * s, 2 * s, h - 6 * s);
                        using (var lv = new SolidBrush(th.Main)) g.FillRectangle(lv, x + 2 * s, y + 2 * s, (w - 4 * s) * pct / 100, h - 4 * s);
                    }
                }
                else
                {
                    string k = z.Kind, n = z.Name.ToLowerInvariant();
                    if (k == "volume")
                    {
                        var m = Regex.Match(n, @"(\d+)\s*%");
                        int v = m.Success ? int.Parse(m.Groups[1].Value) : 100;
                        k = n.Contains("mute") || v == 0 ? "mute" : v < 40 ? "volumelow" : "volume";
                    }
                    else if (k == "net" && (n.Contains("not connected") || n.Contains("disconnected"))) k = "netoff";
                    using (var b = new SolidBrush(ink)) Bits(g, Icons[k], r.X + (r.Width - 18 * s) / 2, cy - 7 * s, 2 * s, b);
                }
            }
        }
    }

    // ---------------------------------------------------------------- weather

    class WeatherNow
    {
        public string Temp, Icon;

        // Reads what the built-in Widgets button already shows, so no request is made.
        public static WeatherNow FromWidget(string name)
        {
            var m = Regex.Match(name ?? "", @"(-?\d+)\s*\W?\s*([FC])\b\s*(.*)", RegexOptions.Singleline);
            return m.Success ? new WeatherNow { Temp = m.Groups[1].Value + "\u00B0" + m.Groups[2].Value, Icon = FromWords(m.Groups[3].Value.ToLowerInvariant()) } : null;
        }

        static string FromWords(string s)
        {
            if (s.Contains("thunder") || s.Contains("storm")) return "storm";
            if (s.Contains("snow") || s.Contains("sleet") || s.Contains("ice")) return "snow";
            if (s.Contains("rain") || s.Contains("shower") || s.Contains("drizzle")) return "rain";
            if (s.Contains("fog") || s.Contains("haze") || s.Contains("mist")) return "fog";
            if (s.Contains("cloud") || s.Contains("overcast")) return "cloud";
            int h = DateTime.Now.Hour;
            return h < 6 || h >= 19 ? "moon" : "sun";
        }

        static Dictionary<string, object> Get(string url)
        {
            var q = (HttpWebRequest)WebRequest.Create(url);
            q.Timeout = q.ReadWriteTimeout = 10000; q.UserAgent = "loopybar";
            using (var r = q.GetResponse()) using (var s = new StreamReader(r.GetResponseStream(), Encoding.UTF8))
                return (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(s.ReadToEnd());
        }

        // Open-Meteo: free, no key. Only used when a city is configured.
        public static WeatherNow Fetch(string city, string units)
        {
            var hit = (Dictionary<string, object>)((object[])Get("https://geocoding-api.open-meteo.com/v1/search?count=1&name=" + Uri.EscapeDataString(city))["results"])[0];
            bool f = !units.StartsWith("c", StringComparison.OrdinalIgnoreCase);
            var j = Get(string.Format(CultureInfo.InvariantCulture,
                "https://api.open-meteo.com/v1/forecast?latitude={0}&longitude={1}&current=temperature_2m,weather_code,is_day&temperature_unit={2}",
                hit["latitude"], hit["longitude"], f ? "fahrenheit" : "celsius"));
            var c = (Dictionary<string, object>)j["current"];
            int code = Convert.ToInt32(c["weather_code"]);
            string icon = code <= 1 ? (Convert.ToInt32(c["is_day"]) == 1 ? "sun" : "moon") : code <= 3 ? "cloud" : code <= 48 ? "fog"
                : code <= 67 || (code >= 80 && code <= 82) ? "rain" : code <= 86 ? "snow" : "storm";
            return new WeatherNow { Temp = Math.Round(Convert.ToDouble(c["temperature_2m"], CultureInfo.InvariantCulture)) + "\u00B0" + (f ? "F" : "C"), Icon = icon };
        }
    }

    // ---------------------------------------------------------------- Windows glue

    static class Native
    {
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; public Rectangle Rect { get { return Rectangle.FromLTRB(L, T, R, B); } } }
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int W, H; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BLEND { public byte Op, Flags, Alpha, Format; }
        [StructLayout(LayoutKind.Sequential)]
        public struct BMI { public int Size, W, H; public short Planes, Bits; public int Comp, Image, X, Y, Used, Important, Colors; }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr p, IntPtr after, string cls, string title);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint flags);
        [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr o);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateDIBSection(IntPtr dc, ref BMI b, uint usage, out IntPtr bits, IntPtr sec, uint off);
        [DllImport("user32.dll")]
        public static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref POINT pos, ref SIZE size, IntPtr src, ref POINT sp, int key, ref BLEND b, int flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, string l, uint f, uint t, out IntPtr r);
        [DllImport("user32.dll")] public static extern bool SystemParametersInfo(uint a, uint p, out bool v, uint f);
    }

    // One click-through overlay per taskbar. It never touches Explorer itself.
    class Overlay : Form
    {
        public readonly IntPtr Bar;
        public volatile List<Zone> Zones = new List<Zone>();
        public AutomationElement StartEl;
        public Rectangle StartRect; public volatile int Sampled; public volatile byte[] Mask; readonly Painter painter = new Painter();
        IntPtr dc, dib, old; Bitmap bmp; Graphics g; Size size; string last = "";

        public Overlay(IntPtr bar)
        {
            Bar = bar; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get { var p = base.CreateParams; p.ExStyle |= 0x80000 | 0x20 | 0x80 | 0x8 | 0x8000000; return p; } // layered, transparent, tool, topmost, no-activate
        }

        void Free()
        {
            if (g != null) { g.Dispose(); bmp.Dispose(); Native.SelectObject(dc, old); Native.DeleteObject(dib); Native.DeleteDC(dc); g = null; }
        }

        void Alloc(Size s)
        {
            Free();
            size = s; dc = Native.CreateCompatibleDC(IntPtr.Zero);
            var b = new Native.BMI { Size = 40, W = s.Width, H = -s.Height, Planes = 1, Bits = 32 };
            IntPtr bits; dib = Native.CreateDIBSection(dc, ref b, 0, out bits, IntPtr.Zero, 0); old = Native.SelectObject(dc, dib);
            bmp = new Bitmap(s.Width, s.Height, s.Width * 4, PixelFormat.Format32bppPArgb, bits); g = Graphics.FromImage(bmp);
        }

        static bool FullscreenOn(Rectangle bar)
        {
            var f = Native.GetForegroundWindow(); Native.RECT r;
            if (f == IntPtr.Zero || !Native.GetWindowRect(f, out r)) return false;
            var cls = new StringBuilder(64); Native.GetClassName(f, cls, 64);
            string n = cls.ToString();
            if (n == "Progman" || n == "WorkerW" || n == "Shell_TrayWnd" || n == "Shell_SecondaryTrayWnd" || n.StartsWith("Windows.UI.Core") || n.StartsWith("XamlExplorer")) return false;
            return r.Rect.Contains(Screen.FromRectangle(bar).Bounds);
        }

        bool Above()
        {
            var h = Bar;
            for (int i = 0; i < 80 && h != IntPtr.Zero; i++) { h = Native.GetWindow(h, 3); if (h == Handle) return true; }
            return false;
        }

        public void Tick(Config c, int frame, WeatherNow wx)
        {
            Native.RECT nr;
            if (!Native.GetWindowRect(Bar, out nr)) return;
            var r = nr.Rect;
            bool show = Native.IsWindowVisible(Bar) && r.Width > 0 && r.Height > 0 && !FullscreenOn(r);
            if (!show) { if (Visible) Hide(); last = ""; return; }
            if (!Visible) Show();
            if (!Above()) Native.SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10 | 0x200 | 0x400);
            if (r.Size != size) { Alloc(r.Size); last = ""; }

            Native.POINT m; Native.GetCursorPos(out m);
            var local = new Point(m.X - r.X, m.Y - r.Y);
            var zones = Zones;
            var hit = zones.FirstOrDefault(z => z.R.Contains(local));
            string hover = hit == null ? "" : hit.Kind;
            var now = DateTime.Now;
            Color back = c.AutoFill && Sampled != 0 ? Color.FromArgb(Sampled) : c.Fill;
            string key = frame + "|" + back.ToArgb() + "|" + hover + "|" + r + "|" + now.ToString("HH:mm") + "|" + (wx == null ? "" : wx.Temp + wx.Icon) + "|" + zones.GetHashCode() + c.GetHashCode() + (Mask == null ? 0 : Mask.GetHashCode());
            if (key == last) return;
            last = key;

            g.Clear(Color.Transparent);
            painter.Draw(g, r.Size, Native.GetDpiForWindow(Bar) / 96f, zones, c, back, frame, hover, wx, now, Mask);
            g.Flush(FlushIntention.Sync);
            var pos = new Native.POINT { X = r.X, Y = r.Y }; var sz = new Native.SIZE { W = r.Width, H = r.Height };
            var src = new Native.POINT(); var bl = new Native.BLEND { Alpha = 255, Format = 1 };
            Native.UpdateLayeredWindow(Handle, IntPtr.Zero, ref pos, ref sz, dc, ref src, 0, ref bl, 2);
        }

        protected override void Dispose(bool d) { Free(); base.Dispose(d); }
    }

    // Finds the real buttons through UI Automation (read-only).
    static class Scanner
    {
        static readonly CacheRequest Req = MakeReq();
        static CacheRequest MakeReq()
        {
            var q = new CacheRequest { AutomationElementMode = AutomationElementMode.Full };
            q.Add(AutomationElement.NameProperty); q.Add(AutomationElement.ClassNameProperty);
            q.Add(AutomationElement.AutomationIdProperty); q.Add(AutomationElement.BoundingRectangleProperty);
            return q;
        }

        static string KindOf(string cls, string id, string name, Config c)
        {
            if (id == "StartButton" || cls == "Start") return "start";
            if (id == "WidgetsButton") return c.Weather ? "weather" : null;
            if (cls.StartsWith("Taskbar.TaskList")) return null;
            if (cls == "TrayClockWClass" || cls == "ClockButton") return "clock";
            string n = name.ToLowerInvariant();
            foreach (var k in c.Names) if (k.Value.Any(w => n.StartsWith(w))) return k.Key;
            return null;
        }

        public static void Scan(Overlay o, Config c, ref string widget)
        {
            Native.RECT nr;
            if (!Native.GetWindowRect(o.Bar, out nr)) return;
            var bar = nr.Rect; var list = new List<Zone>(); AutomationElement start = null;
            using (Req.Activate())
                foreach (AutomationElement e in AutomationElement.FromHandle(o.Bar).FindAll(TreeScope.Descendants,
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button)))
                {
                    var i = e.Cached; var b = i.BoundingRectangle;
                    if (b.IsEmpty || b.Width < 4 || b.Height < 4) continue;
                    string kind = KindOf(i.ClassName ?? "", i.AutomationId ?? "", i.Name ?? "", c);
                    if ((i.ClassName ?? "").Contains("ShowDesktop") || b.Width < 14) continue;
                    if (kind == null || list.Any(z => z.Kind == kind)) kind = "app"; // not ours: leave it visible
                    var r = Rectangle.FromLTRB((int)b.Left - bar.X, (int)b.Top - bar.Y, (int)b.Right - bar.X, (int)b.Bottom - bar.Y);
                    r.Intersect(new Rectangle(0, 0, bar.Width, bar.Height));
                    if (r.Width <= 0 || r.Height <= 0) continue;
                    if (kind == "start") { start = e; o.StartRect = new Rectangle((int)b.X, (int)b.Y, (int)b.Width, (int)b.Height); }
                    if (kind == "weather" && WeatherNow.FromWidget(i.Name) != null) widget = i.Name;
                    list.Add(new Zone { Kind = kind, R = r, Name = i.Name ?? "" });
                }
            // close the small gaps between neighbouring tray buttons
            list.Sort((a, b) => a.R.X.CompareTo(b.R.X));
            int gap = (int)(8 * Native.GetDpiForWindow(o.Bar) / 96f);
            for (int k = 0; k + 1 < list.Count; k++)
            {
                int d = list[k + 1].R.X - list[k].R.Right;
                if (d > 0 && d <= gap && list[k].Kind != "app" && list[k + 1].Kind != "app") list[k + 1].R = Rectangle.FromLTRB(list[k].R.Right, list[k + 1].R.Y, list[k + 1].R.Right, list[k + 1].R.Bottom);
            }
            o.StartEl = start;
            if (c.AutoFill) Sample(o, bar, list);
            var prev = o.Zones;
            if (prev.Count != list.Count || !prev.Zip(list, (a, b) => a.Kind == b.Kind && a.R == b.R && a.Name == b.Name).All(x => x)) o.Zones = list;
        }

        // Asks the taskbar for its own picture (without our overlay) and finds the shape of every icon.
        // Everything that can be reached from a button's edge through plain background is backdrop, the rest is icon.
        public static void Outline(Overlay o)
        {
            Native.RECT nr;
            if (!Native.GetWindowRect(o.Bar, out nr)) return;
            int w = nr.Rect.Width, h = nr.Rect.Height; if (w <= 0 || h <= 0) return;
            var px = new byte[w * h * 4];
            using (var b = new Bitmap(w, h, PixelFormat.Format32bppRgb))
            {
                using (var g = Graphics.FromImage(b)) { var dc = g.GetHdc(); bool ok = Native.PrintWindow(o.Bar, dc, 2); g.ReleaseHdc(dc); if (!ok) { o.Mask = null; return; } }
                var d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
                Marshal.Copy(d.Scan0, px, 0, px.Length); b.UnlockBits(d);
            }
            var count = new Dictionary<int, int>(); int bg = 0, best = 0;
            for (int i = w * (h / 2) * 4; i < w * (h / 2 + 4) * 4; i += 4)
            {
                int v = px[i] | px[i + 1] << 8 | px[i + 2] << 16, n; count.TryGetValue(v, out n); count[v] = ++n;
                if (n > best) { best = n; bg = v; }
            }
            if (bg == 0) { o.Mask = null; return; } // no picture available: fall back to square cut-outs
            Func<int, int> dist = i => Math.Max(Math.Abs(px[i * 4] - (bg & 255)), Math.Max(Math.Abs(px[i * 4 + 1] - (bg >> 8 & 255)), Math.Abs(px[i * 4 + 2] - (bg >> 16 & 255))));
            var mask = new byte[w * h]; var todo = new Stack<int>();
            foreach (var z in o.Zones.Where(q => q.Kind == "app"))
            {
                var r = Rectangle.Intersect(z.R, new Rectangle(0, 0, w, h)); r = Rectangle.FromLTRB(r.X, Math.Max(r.Y, 2), r.Right, r.Bottom);
                if (r.Width < 3 || r.Height < 3) continue;
                for (int y = r.Y; y < r.Bottom; y++) for (int x = r.X; x < r.Right; x++) mask[y * w + x] = 255;
                Action<int, int> visit = (x, y) =>
                {
                    int i = y * w + x; if (!r.Contains(x, y) || mask[i] != 255) return;
                    int v = dist(i); if (v >= 34) return;
                    mask[i] = (byte)(v <= 12 ? 0 : (v - 12) * 254 / 22); todo.Push(i);
                };
                for (int x = r.X; x < r.Right; x++) { visit(x, r.Y); visit(x, r.Bottom - 1); }
                for (int y = r.Y; y < r.Bottom; y++) { visit(r.X, y); visit(r.Right - 1, y); }
                while (todo.Count > 0) { int i = todo.Pop(), x = i % w, y = i / w; visit(x - 1, y); visit(x + 1, y); visit(x, y - 1); visit(x, y + 1); }
            }
            if (o.Mask == null || !o.Mask.SequenceEqual(mask)) o.Mask = mask;
        }

        // Reads the taskbar's own colour from the empty strip just left of the tray, so painted areas blend in.
        static void Sample(Overlay o, Rectangle bar, List<Zone> list)
        {
            var tray = list.FirstOrDefault(z => z.Kind != "start" && z.Kind != "weather" && z.Kind != "app");
            if (tray == null || tray.R.X < 8) return;
            using (var b = new Bitmap(1, bar.Height / 2)) using (var g = Graphics.FromImage(b))
            {
                g.CopyFromScreen(bar.X + tray.R.X - 4, bar.Y + bar.Height / 4, 0, 0, b.Size);
                int lo = 255, hi = 0; Color mid = b.GetPixel(0, b.Height / 2);
                for (int y = 0; y < b.Height; y++) { int v = b.GetPixel(0, y).G; lo = Math.Min(lo, v); hi = Math.Max(hi, v); }
                if (hi - lo <= 10 && hi < 90) o.Sampled = mid.ToArgb(); // skip when an icon is in the way
            }
        }

        public static bool StartMoved(Overlay o)
        {
            if (o.StartEl == null) return false;
            try { var b = o.StartEl.Current.BoundingRectangle; var s = o.StartRect; return b.IsEmpty || (int)b.X != s.X || (int)b.Width != s.Width; }
            catch { return true; }
        }
    }

    // Turns on Windows' own dark taskbar setting. The old value is saved first.
    static class DarkMode
    {
        const string P = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", B = @"Software\Loopybar", N = "SystemUsesLightTheme";

        public static void Apply()
        {
            using (var p = Registry.CurrentUser.CreateSubKey(P))
            {
                if (Equals(p.GetValue(N), 0)) return;
                using (var b = Registry.CurrentUser.CreateSubKey(B)) if (b.GetValue(N) == null) b.SetValue(N, p.GetValue(N, 1), RegistryValueKind.DWord);
                p.SetValue(N, 0, RegistryValueKind.DWord);
            }
            Tell();
        }

        public static void Restore()
        {
            using (var b = Registry.CurrentUser.OpenSubKey(B))
            {
                object v = b == null ? null : b.GetValue(N);
                if (v == null) return;
                using (var p = Registry.CurrentUser.CreateSubKey(P)) p.SetValue(N, v, RegistryValueKind.DWord);
            }
            Registry.CurrentUser.DeleteSubKeyTree(B, false);
            Tell();
        }

        static void Tell()
        {
            IntPtr r; Native.SendMessageTimeout(new IntPtr(0xffff), 0x1A, IntPtr.Zero, "ImmersiveColorSet", 2, 2000, out r);
        }
    }
    // ---------------------------------------------------------------- app

    class App : ApplicationContext
    {
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 66 };
        readonly List<Overlay> bars = new List<Overlay>();
        readonly EventWaitHandle stop;
        volatile Overlay[] shared = new Overlay[0];
        volatile Config cfg; volatile WeatherNow weather; volatile bool quit;
        DateTime cfgTime; int tick; bool motion = true;

        public App(EventWaitHandle stopEvent)
        {
            stop = stopEvent; Reload();
            if (cfg == null) cfg = new Config();
            timer.Tick += delegate { Step(); };
            FindBars(); timer.Start();
            new Thread(ScanLoop) { IsBackground = true }.Start();
        }

        void Reload()
        {
            try
            {
                var t = File.Exists(Config.FilePath) ? File.GetLastWriteTimeUtc(Config.FilePath) : DateTime.MinValue;
                if (cfg != null && t == cfgTime) return;
                cfgTime = t; cfg = Config.Load();
                if (cfg.DarkTaskbar) DarkMode.Apply(); else DarkMode.Restore();
            }
            catch (Exception) { } // half-written or invalid file: keep the last good settings
        }

        void FindBars()
        {
            var found = new List<IntPtr>();
            foreach (var cls in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" })
                for (var h = Native.FindWindowEx(IntPtr.Zero, IntPtr.Zero, cls, null); h != IntPtr.Zero; h = Native.FindWindowEx(IntPtr.Zero, h, cls, null)) found.Add(h);
            foreach (var o in bars.Where(b => !found.Contains(b.Bar)).ToList()) { bars.Remove(o); o.Dispose(); }
            foreach (var h in found.Where(h => bars.All(b => b.Bar != h))) bars.Add(new Overlay(h));
            shared = bars.ToArray();
        }

        void Step()
        {
            if (stop.WaitOne(0)) { quit = true; timer.Stop(); foreach (var b in bars) b.Dispose(); ExitThread(); return; }
            if (tick % 30 == 0)
            {
                Reload(); FindBars();
                bool on; if (Native.SystemParametersInfo(0x1042, 0, out on, 0)) motion = on; // follow the "animation effects" setting
            }
            int frame = cfg.Animate && motion ? tick % Painter.Steps : 0;
            tick++;
            foreach (var b in bars) b.Tick(cfg, frame, weather);
        }

        void ScanLoop()
        {
            string widget = null, city = null; var full = DateTime.MinValue; var nextWeather = DateTime.MinValue;
            while (!quit)
            {
                Native.POINT m; Native.GetCursorPos(out m); bool near = false, moved = false;
                foreach (var o in shared)
                {
                    Native.RECT r; if (Native.GetWindowRect(o.Bar, out r)) near |= r.Rect.Contains(m.X, m.Y);
                    if (Scanner.StartMoved(o)) moved = true;
                }
                if (moved || (DateTime.UtcNow - full).TotalSeconds >= (near ? 0.5 : 1.5))
                {
                    foreach (var o in shared) try { Scanner.Scan(o, cfg, ref widget); if (cfg.Texture != "none") Scanner.Outline(o); } catch (Exception) { o.Zones = new List<Zone>(); }
                    full = DateTime.UtcNow;
                }
                if (cfg.City.Length == 0) weather = WeatherNow.FromWidget(widget);
                else if (DateTime.UtcNow >= nextWeather || city != cfg.City + cfg.Units)
                {
                    city = cfg.City + cfg.Units;
                    try { weather = WeatherNow.Fetch(cfg.City, cfg.Units); nextWeather = DateTime.UtcNow.AddMinutes(20); }
                    catch (Exception) { weather = WeatherNow.FromWidget(widget); nextWeather = DateTime.UtcNow.AddMinutes(3); }
                }
                Thread.Sleep(250);
            }
        }
    }

    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            string cmd = args.Length > 0 ? args[0].TrimStart('-', '/').ToLowerInvariant() : "run";
            bool created;
            using (var stop = new EventWaitHandle(false, EventResetMode.ManualReset, @"Local\Loopybar.Stop"))
            {
                if (cmd == "stop") { stop.Set(); Thread.Sleep(1200); return 0; }
                if (cmd == "restore") { stop.Set(); Thread.Sleep(1200); DarkMode.Restore(); return 0; }
                if (cmd == "preset" && args.Length > 1) return Config.Load().Presets.ContainsKey(args[1]) ? Put("preset", args[1]) : 2;
                if (cmd == "style" && args.Length > 1) return new[] { "mosaic", "scales", "none" }.Contains(args[1]) ? Put("texture", args[1]) : 2;
                if (cmd == "render" && args.Length > 1) { Demo.Render(args[1]); return 0; }
                using (new Mutex(true, @"Local\Loopybar", out created))
                {
                    if (!created) return 0;
                    stop.Reset();
                    Application.EnableVisualStyles();
                    Application.Run(new App(stop));
                }
            }
            return 0;
        }

        // Changes one text setting and leaves the rest of the file as it is.
        static int Put(string key, string value)
        {
            Directory.CreateDirectory(Config.Dir);
            string t = File.Exists(Config.FilePath) ? File.ReadAllText(Config.FilePath) : "{\r\n}";
            var rx = new Regex("(\"" + key + "\"\\s*:\\s*)(\"[^\"]*\"|true|false)");
            t = rx.IsMatch(t) ? rx.Replace(t, "$1\"" + value + "\"", 1) : new Regex("\\{").Replace(t, "{\r\n  \"" + key + "\": \"" + value + "\"" + (t.Contains(":") ? "," : ""), 1);
            File.WriteAllText(Config.FilePath, t);
            return 0;
        }
    }
    // Draws README pictures with the same code that paints the real taskbar.
    static class Demo
    {
        public static void Render(string dir)
        {
            Directory.CreateDirectory(dir);
            var p = new Painter(); const int S = 2, W = 760 * S, H = 48 * S;
            Func<string, int, int, string, Zone> z = (k, x, w, n) => new Zone { Kind = k, R = new Rectangle(x * S, 0, w * S, H), Name = n };
            var zones = new List<Zone> { z("weather", 10, 92, ""), z("start", 210, 44, ""), z("chevron", 548, 32, ""), z("net", 580, 28, ""),
                z("volume", 608, 28, "volume 60%"), z("battery", 636, 34, "80%"), z("clock", 672, 72, "") };
            var wx = new WeatherNow { Temp = "72\u00B0F", Icon = "sun" };
            foreach (var style in new[] { "mosaic", "scales" }) foreach (var name in new Config().Presets.Keys)
                for (int f = 0; f < Painter.Steps; f++)
                    using (var b = new Bitmap(W, H, PixelFormat.Format32bppPArgb)) using (var g = Graphics.FromImage(b))
                    {
                        var c = new Config { Preset = name, Texture = style };
                        g.Clear(c.Fill);
                        p.Draw(g, b.Size, S, zones, c, c.Fill, f, "", wx, new DateTime(2026, 1, 1, 10, 24, 0), null);
                        using (var ph = new SolidBrush(Color.FromArgb(58, 57, 61)))
                            for (int i = 0; i < 5; i++) g.FillRectangle(ph, (266 + i * 44) * S, 12 * S, 24 * S, 24 * S); // stand-ins for app icons
                        b.Save(Path.Combine(dir, style + "-" + name + "-" + f.ToString("00") + ".png"), ImageFormat.Png);
                    }
        }
    }
}
