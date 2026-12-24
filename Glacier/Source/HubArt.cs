using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Glacier
{
    public static class HubArt
    {
        // A single cyan-to-azure sweep across three rows. Each small pane
        // catches a glint independently, with clear space between the panes.
        private static readonly int[] Top = {
            0x66DFFF, 0x57D8FF, 0x48CFFF,
            0x39C4FF, 0x31B8FF, 0x29ACFF,
            0x209CFF, 0x1A91FA, 0x1686F6
        };
        private static readonly int[] Bottom = {
            0x0AAFF5, 0x07A5F4, 0x049AF2,
            0x038DEB, 0x0282E9, 0x0277E5,
            0x006CDE, 0x0062D6, 0x0059CB
        };

        public static void Draw(Graphics g, Rectangle rect, bool dark)
        {
            Blit(g, rect, dark, false);
        }

        public static void Search(Graphics g, Rectangle rect, bool dark)
        {
            Blit(g, rect, dark, true);
        }

        // Keep a few raster sizes for taskbars on monitors with different DPIs.
        private static readonly Bitmap[] Cache = new Bitmap[12];
        private static int next;

        private static void Blit(Graphics g, Rectangle rect, bool dark, bool search)
        {
            int n = Math.Min(rect.Width, rect.Height);
            if (n < 1) return;
            int left = rect.X + (rect.Width - n) / 2;
            int top = rect.Y + (rect.Height - n) / 2;
            int start = (search ? 6 : 0) + (dark ? 3 : 0);
            lock (Cache)
            {
                Bitmap image = null;
                for (int k = start; k < start + 3; k++)
                    if (Cache[k] != null && Cache[k].Width == n) { image = Cache[k]; break; }
                if (image == null)
                {
                    image = Raster(n, dark, search);
                    int index = start + next;
                    next = (next + 1) % 3;
                    if (Cache[index] != null) Cache[index].Dispose();
                    Cache[index] = image;
                }
                g.DrawImageUnscaled(image, left, top);
            }
        }

        private static double Limit(double x) { return x < 0 ? 0 : x > 1 ? 1 : x; }
        private static double Square(double x) { return x * x; }
        private static byte Byte(double x) { return (byte)(Math.Max(0, Math.Min(255, x)) + .5); }

        private static Bitmap Raster(int n, bool dark, bool search)
        {
            int samples = n <= 24 ? 6 : 4;
            double weight = 1.0 / (samples * samples);
            double gap = Math.Max(1.0, Math.Round(.078 * n));
            double cell = (n - gap * 2) / 3.0;
            if (cell < 1) { gap = n * .075; cell = (n - gap * 2) / 3.0; }
            double stride = cell + gap;
            double radius = cell * .30;
            byte[] pixels = new byte[n * n * 4];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                double a = 0, r = 0, g = 0, b = 0;
                for (int j = 0; j < samples; j++)
                for (int i = 0; i < samples; i++)
                {
                    double px = x + (i + .5) / samples, py = y + (j + .5) / samples;
                    int hi, lo;
                    double gradient, shine, light;
                    if (!search)
                    {
                        int col = (int)(px / stride), row = (int)(py / stride);
                        double u = px - col * stride, v = py - row * stride;
                        if (u >= cell || v >= cell) continue;
                        double edgeX = Math.Min(u, cell - u), edgeY = Math.Min(v, cell - v);
                        double dx = Math.Max(0, radius - edgeX), dy = Math.Max(0, radius - edgeY);
                        double inset = Math.Min(Math.Min(edgeX, edgeY), radius - Math.Sqrt(dx * dx + dy * dy));
                        if (inset < 0) continue;
                        int k = 3 * row + col;
                        hi = Top[k]; lo = Bottom[k];
                        u /= cell; v /= cell;
                        gradient = Limit(.13 * u + .95 * v);
                        double rim = Limit(1 - inset / Math.Max(.60, cell * .085));
                        shine = .45 * rim * Limit(1.2 - .55 * u - 1.25 * v)
                              + .19 * Square(Limit(1 - Math.Abs(v + .23 * u - .24) / .33));
                        light = 1 - .11 * rim * v;
                    }
                    else
                    {
                        // Union of a hollow lens and a capsule-shaped handle.
                        double u = px / n, v = py / n;
                        double length = Math.Sqrt(Square(u - .392) + Square(v - .392));
                        double ring = .068 - Math.Abs(length - .324);
                        double point = Math.Max(.628, Math.Min(.922, (u + v) * .5));
                        double stem = .078 - Math.Sqrt(Square(u - point) + Square(v - point));
                        double inset = Math.Max(ring, stem);
                        if (inset < 0) continue;
                        hi = 0x2EE8F4; lo = 0x2452F0;
                        gradient = Limit(.38 * u + .81 * v);
                        double rim = Limit(1 - inset / .035);
                        shine = .36 * rim * Limit(.82 + (u - v) * 1.2)
                              + .21 * Square(Limit(1 - Math.Abs(u + v - .33) / .21));
                        light = 1 - .13 * rim * Limit(.42 + v - u);
                    }
                    // Preserve saturation on a pale taskbar, lift on a dark one.
                    if (dark) shine += .13 * (1 - shine);
                    else light *= .94;
                    double upper = (1 - gradient) * light * (1 - shine);
                    double lower = gradient * light * (1 - shine);
                    double glint = 255 * shine;
                    r += (hi >> 16) * upper + (lo >> 16) * lower + glint;
                    g += ((hi >> 8) & 255) * upper + ((lo >> 8) & 255) * lower + glint;
                    b += (hi & 255) * upper + (lo & 255) * lower + glint;
                    a += 255;
                }
                int p = (y * n + x) * 4;
                pixels[p] = Byte(b * weight); pixels[p + 1] = Byte(g * weight);
                pixels[p + 2] = Byte(r * weight); pixels[p + 3] = Byte(a * weight);
            }
            Bitmap result = new Bitmap(n, n, PixelFormat.Format32bppPArgb);
            BitmapData data = result.LockBits(new Rectangle(0, 0, n, n), ImageLockMode.WriteOnly, result.PixelFormat);
            try { Marshal.Copy(pixels, 0, data.Scan0, pixels.Length); }
            finally { result.UnlockBits(data); }
            return result;
        }
    }
}
