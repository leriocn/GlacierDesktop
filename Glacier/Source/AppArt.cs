using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Glacier
{
    // The original Shell image stays intact. Each size gets a fresh optical rim,
    // so the thin highlights remain visible even on a small taskbar button.
    public static class AppArt
    {
        private const PixelFormat Pixels = PixelFormat.Format32bppPArgb;

        private sealed class Symbol
        {
            public RectangleF Crop;
            public Color Accent;
            public bool Tile, Light;
            public double Coverage;
        }

        private static double Unit(double v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
        private static byte Byte(double v) { return (byte)(v < 0 ? 0 : v > 255 ? 255 : v + .5); }
        private static double Sq(double v) { return v * v; }

        private static void Paint(Graphics g, Bitmap src, RectangleF from, RectangleF to)
        {
            g.CompositingMode = CompositingMode.SourceCopy;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            using (ImageAttributes a = new ImageAttributes())
            {
                a.SetWrapMode(WrapMode.TileFlipXY);
                PointF[] points = { new PointF(to.Left, to.Top), new PointF(to.Right, to.Top), new PointF(to.Left, to.Bottom) };
                g.DrawImage(src, points, from, GraphicsUnit.Pixel, a);
            }
        }

        private static byte[] Read(Bitmap b)
        {
            byte[] result = new byte[4 * b.Width * b.Height];
            BitmapData data = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, Pixels);
            try { Marshal.Copy(data.Scan0, result, 0, result.Length); }
            finally { b.UnlockBits(data); }
            return result;
        }

        private static Symbol Inspect(Bitmap src)
        {
            // A compact sample avoids repeatedly visiting a large 256px Shell icon.
            const int n = 64;
            byte[] p;
            using (Bitmap sample = new Bitmap(n, n, Pixels))
            {
                using (Graphics g = Graphics.FromImage(sample))
                    Paint(g, src, new RectangleF(0, 0, src.Width, src.Height), new RectangleF(0, 0, n, n));
                p = Read(sample);
            }
            int x0 = n, x1 = -1, y0 = n, y1 = -1, solid = 0, pale = 0;
            double[] score = new double[13], red = new double[13], green = new double[13], blue = new double[13];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int i = (y * n + x) * 4, a = p[i + 3];
                if (a < 95) continue; // ignore shadows already in the resource
                x0 = Math.Min(x0, x); x1 = Math.Max(x1, x);
                y0 = Math.Min(y0, y); y1 = Math.Max(y1, y);
                if (a < 180) continue;
                solid++;
                int r = Math.Min(255, p[i + 2] * 255 / a), g = Math.Min(255, p[i + 1] * 255 / a), b = Math.Min(255, p[i] * 255 / a);
                if (r * 3 + g * 6 + b > 2090) pale++;
                int chroma = Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b));
                int bucket = chroma < 22 ? 12 : ((int)((Color.FromArgb(r, g, b).GetHue() + 15) / 30)) % 12;
                double weight = .075 + Sq(chroma / 170.0);
                score[bucket] += weight;
                red[bucket] += r * weight; green[bucket] += g * weight; blue[bucket] += b * weight;
            }
            if (x1 < x0) { x0 = y0 = 0; x1 = y1 = n - 1; }
            int best = 12;
            for (int i = 0; i < 12; i++) if (score[i] > score[best]) best = i;
            double s = score[best];
            Symbol icon = new Symbol();
            icon.Accent = best == 12 || s == 0 ? Color.FromArgb(79, 119, 172)
                : Color.FromArgb(Byte(red[best] / s), Byte(green[best] / s), Byte(blue[best] / s));
            int w = x1 - x0 + 1, h = y1 - y0 + 1;
            icon.Crop = new RectangleF((float)x0 * src.Width / n, (float)y0 * src.Height / n,
                (float)w * src.Width / n, (float)h * src.Height / n);
            icon.Coverage = solid / (double)(w * h);
            icon.Tile = icon.Coverage > .87 && Math.Abs(w - h) < .11 * Math.Max(w, h);
            icon.Light = pale > solid * .61;
            return icon;
        }

        public static Bitmap Render(Bitmap src, int size)
        {
            if (src == null) throw new ArgumentNullException("src");
            if (size <= 0) throw new ArgumentOutOfRangeException("size");
            Symbol icon = Inspect(src);
            int n = size <= 96 ? 2 * size : size;
            using (Bitmap layer = new Bitmap(n, n, Pixels))
            {
                // Full-bleed tiles retain their background. Freestanding marks float
                // over a softly tinted lens whose hue comes from the mark itself.
                double fill = icon.Tile ? 1.045 : .805 - .114 * icon.Coverage + (size <= 48 ? .026 : 0);
                const double radius = .475;
                float scale = (float)(n * 2 * radius * fill / Math.Max(icon.Crop.Width, icon.Crop.Height));
                float w = icon.Crop.Width * scale, h = icon.Crop.Height * scale;
                using (Graphics g = Graphics.FromImage(layer))
                    Paint(g, src, icon.Crop, new RectangleF((n - w) / 2, n * .492f - h / 2, w, h));
                byte[] p = Read(layer), result = new byte[p.Length];
                double[] color = { icon.Accent.B, icon.Accent.G, icon.Accent.R };
                double edge = Math.Max(.010, .67 / size);
                int shift = Math.Max(1, (int)(n * .013)), pitch = n * 4;
                const double corner=.142;
                for (int y = 0; y < n; y++)
                {
                    double v = (y + .5) / n, dy = v - .492;
                    double py = Math.Abs(dy) - radius + corner;
                    for (int x = 0; x < n; x++)
                    {
                        int i = (y * n + x) * 4;
                        double u = (x + .5) / n, dx = u - .5;
                        double px = Math.Abs(dx) - radius + corner;
                        double d = corner - (px>0 && py>0 ? Math.Sqrt(px*px+py*py) : Math.Max(px,py));
                        double cover = Unit(d * n + .5);
                        if (cover < 1)
                        {
                            double shadow = .22 * Unit((d + .027 + .025 * dy) / .043);
                            result[i + 3] = Byte(255 * (cover + (1 - cover) * shadow));
                            if (cover == 0) continue;
                        }
                        else result[i + 3] = 255;

                        double lip = Unit(1 - d / .085);
                        double bend = .049 * lip * (1 - .55 * lip);
                        int sx = Math.Max(0, Math.Min(n - 1, x - (int)Math.Round(dx * n * bend)));
                        int sy = Math.Max(0, Math.Min(n - 1, y - (int)Math.Round(dy * n * bend)));
                        int j = (sy * n + sx) * 4;
                        double alpha = p[j + 3] / 255.0;
                        double cast = 0, relief = 0;
                        if (!icon.Tile && sy >= shift && sx >= shift)
                        {
                            int up = j - pitch * shift;
                            double under = (p[up + 3] + p[up - shift * 4 + 3]) / 510.0;
                            cast = (1 - alpha) * under * .225;
                            relief = alpha * (1 - under) * .28;
                        }
                        double light = Unit(.53 - .65 * dy - .48 * dx);
                        double line = Unit(1 - Math.Abs(d - edge * .82) / (edge * 1.12));
                        double shine = line * (.14 + .44 * light + .28 * Unit(2.8 * (dx + dy - .38)));
                        double roll = Unit(1 - Math.Abs(d - edge * 2.3) / .031);
                        double dim = (.13 + .16 * (1 - light)) * Unit(1 - d / edge)
                            + .125 * roll * (1 - light) + .046 * lip + cast;
                        double sheen = .145 * Sq(Unit(1 - v / .57 - .35 * u))
                            + .06 * Sq(Unit(1 - Math.Abs(u + 1.6 * v - .49) / .43))
                            + .17 * roll * light + .13 * Sq(lip) * Unit((u + v - 1.2) * 3);
                        double white = Unit(shine + sheen + relief);
                        double tint = .045 + .155 * v + .095 * u * v + .09 * lip;
                        for (int c = 0; c < 3; c++)
                        {
                            double baseColor = icon.Light
                                ? (color[c] * .65 + 40) * (1.05 - .38 * v)
                                : 255 + (color[c] - 255) * tint;
                            double face = p[j + c] + baseColor * (1 - alpha);
                            result[i + c] = Byte((face * (1 - dim) * (1 - white) + 255 * white) * cover);
                        }
                    }
                }
                BitmapData bits = layer.LockBits(new Rectangle(0, 0, n, n), ImageLockMode.WriteOnly, Pixels);
                try { Marshal.Copy(result, 0, bits.Scan0, result.Length); }
                finally { layer.UnlockBits(bits); }
                Bitmap output = new Bitmap(size, size, Pixels);
                using (Graphics g = Graphics.FromImage(output))
                    Paint(g, layer, new RectangleF(0, 0, n, n), new RectangleF(0, 0, size, size));
                return output;
            }
        }
    }
}
