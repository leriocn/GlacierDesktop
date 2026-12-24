using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text.RegularExpressions;
using System.Windows.Automation;

namespace Glacier
{
    internal static class Weather
    {
        // Windows exposes the same reading on the widget button and, on
        // some builds, only in its nested content. Do not request location.
        private static readonly Regex Temperature = new Regex(
            @"(?<!\d)([+\-−－﹣]?\s*\d{1,3}(?:[.,]\d+)?)\s*(?:°\s*([CF](?![a-z]))?|([℃℉]))",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        internal static string Parse(string raw)
        {
            if (String.IsNullOrEmpty(raw)) return null;
            raw = Regex.Replace(raw, @"\p{Cf}", "");
            Match m = Temperature.Match(raw);
            if (!m.Success) return null;
            string value = Regex.Replace(m.Groups[1].Value, @"\s", "")
                .Replace('-', '−').Replace('－', '−').Replace('﹣', '−');
            string unit = m.Groups[2].Value.ToUpperInvariant();
            if (m.Groups[3].Success) unit = m.Groups[3].Value == "℃" ? "C" : "F";
            string description = raw.Substring(m.Index + m.Length).Trim(' ', '\t', '，', ',', '·', ':', '：', '-', '–');
            description = description.Split('\r', '\n', '，', ',', ';', '；', '|', '。')[0];
            description = Regex.Replace(description, @"\s+", " ").Trim();
            if (description.Length > 24) description = description.Substring(0, 23).TrimEnd() + "…";
            return value + "°" + unit + (description.Length == 0 ? "" : "  " + description);
        }

        public static string Read()
        {
            string fallback = null;
            foreach (IntPtr tray in Shell.Bars())
            {
                try
                {
                    AutomationElement root = AutomationElement.FromHandle(tray);
                    if (root == null) continue;
                    var id = AutomationElement.AutomationIdProperty;
                    var widget = root.FindFirst(TreeScope.Descendants, new OrCondition(
                        new PropertyCondition(id, "WidgetsButton"), new PropertyCondition(id, "WeatherButton")));
                    if (widget != null)
                    {
                        string value = Parse(widget.Current.Name);
                        if (value != null && value.Contains("  ")) return value;
                        if (value != null) fallback = value;
                    }
                    // Don't require IsOffscreen == false. An auto-hidden taskbar
                    // may still publish a usable weather summary.
                    Condition names = new PropertyCondition(AutomationElement.ClassNameProperty, "NamedContainerAutomationPeer");
                    if (widget != null) names = Condition.TrueCondition;
                    var request = new CacheRequest();
                    request.Add(AutomationElement.NameProperty);
                    using (request.Activate())
                    {
                        foreach (AutomationElement part in (widget ?? root).FindAll(TreeScope.Descendants, names))
                        {
                            string value = Parse(part.Cached.Name);
                            if (value == null) continue;
                            if (value.Contains("  ")) return value;
                            if (fallback == null) fallback = value;
                        }
                    }
                }
                catch (Exception ex) { System.Diagnostics.Trace.WriteLine(ex.Message); }
            }
            return fallback;
        }

        private static bool Has(string text, params string[] terms)
        {
            foreach (string term in terms)
                if (text.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        private static void Sky(Graphics g, bool night)
        {
            if (night)
            {
                using (var moon = new GraphicsPath())
                using (var tint = new LinearGradientBrush(new RectangleF(2, 1, 20, 22),
                    Color.FromArgb(255, 250, 202), Color.FromArgb(255, 194, 73), 78f))
                {
                    moon.AddBezier(9, 2, -2, 6, 1, 22, 12, 22);
                    moon.AddBezier(12, 22, 17, 22, 21, 19, 22, 14);
                    moon.AddBezier(22, 14, 13, 17, 6, 10, 9, 2);
                    g.FillPath(tint, moon);
                }
                using (var star = new SolidBrush(Color.FromArgb(255, 249, 221)))
                    g.FillPolygon(star, new PointF[] {
                        new PointF(16,1),new PointF(17,4.5f),new PointF(20.5f,5.5f),
                        new PointF(17,6.5f),new PointF(16,10),new PointF(15,6.5f),
                        new PointF(11.5f,5.5f),new PointF(15,4.5f) });
                return;
            }
            using (var rays = new Pen(Color.FromArgb(255, 216, 109), 1.9f))
            {
                rays.StartCap = rays.EndCap = LineCap.Round;
                for (int i = 0; i < 8; i++)
                {
                    float c = (float)Math.Cos(i * Math.PI / 4), s = (float)Math.Sin(i * Math.PI / 4);
                    g.DrawLine(rays, 12 + c * 8.5f, 12 + s * 8.5f, 12 + c * 10.6f, 12 + s * 10.6f);
                }
            }
            using (var sun = new LinearGradientBrush(new RectangleF(5,5,14,14),
                Color.FromArgb(255, 237, 140), Color.FromArgb(255, 161, 35), 75f))
                g.FillEllipse(sun, 5.5f, 5.5f, 13, 13);
        }

        private static void Cloud(Graphics g, float top)
        {
            using (var path = new GraphicsPath())
            using (var body = new LinearGradientBrush(new RectangleF(1, top, 22, 14),
                Color.White, Color.FromArgb(175, 211, 246), 82f))
            {
                path.AddBezier(5,top+13,-.4f,top+13,-.4f,top+5,5.4f,top+5);
                path.AddBezier(5.4f,top+5,6.6f,top-1.5f,15.6f,top-1.7f,17.5f,top+4);
                path.AddBezier(17.5f,top+4,24.5f,top+3.1f,25,top+13,18.5f,top+13);
                path.CloseFigure();
                g.FillPath(body, path);
            }
        }

        public static void Draw(Graphics g, Rectangle box, string text, DateTime now)
        {
            int size = Math.Min(box.Width, box.Height);
            if (size < 1 || String.IsNullOrEmpty(text)) return;
            var state = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TranslateTransform(box.X + (box.Width - size) * .5f, box.Y + (box.Height - size) * .5f);
                g.ScaleTransform(size / 24f, size / 24f);
                bool thunder = Has(text, "雷", "闪电", "thunder", "storm");
                bool snow = Has(text, "雪", "冰雹", "snow", "sleet", "hail");
                bool rain = Has(text, "雨", "rain", "drizzle", "shower");
                bool fog = Has(text, "雾", "霾", "沙尘", "fog", "mist", "haze", "dust", "smoke");
                bool clear = Has(text, "晴", "clear", "sun", "fair");
                bool partly = Has(text, "多云", "少云", "partly", "mostly sunny", "mostly clear");
                bool night = now.Hour < 6 || now.Hour >= 18;
                if (thunder || snow || rain || fog)
                {
                    Cloud(g, 2);
                    if (thunder)
                        g.FillPolygon(Brushes.Gold, new Point[] {
                            new Point(12,12), new Point(8,19), new Point(12,19),
                            new Point(10,24), new Point(17,16), new Point(13,16), new Point(16,12) });
                    else if (snow)
                    {
                        for (int i = 0; i < 3; i++)
                            g.FillEllipse(Brushes.White, 4 + i * 6, i == 1 ? 20 : 17, 3, 3);
                    }
                    else
                    {
                        using (var pen = new Pen(fog ? Color.FromArgb(210, 237, 251) : Color.FromArgb(99, 198, 255), 2))
                        {
                            pen.StartCap = pen.EndCap = LineCap.Round;
                            if (fog) { g.DrawLine(pen, 3,18,18,18); g.DrawLine(pen, 7,22,21,22); }
                            else for (int i = 0; i < 3; i++) g.DrawLine(pen, 7+i*6,18,5+i*6,22);
                        }
                    }
                }
                else if (partly)
                {
                    var back = g.Save();
                    g.TranslateTransform(8, 0);
                    g.ScaleTransform(.64f, .64f);
                    Sky(g, night);
                    g.Restore(back);
                    Cloud(g, 8);
                }
                else if (clear) Sky(g, night);
                else Cloud(g, 5);
            }
            finally { g.Restore(state); }
        }
    }
}
