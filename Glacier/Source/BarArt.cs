using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Glacier
{
    // A transparent film, painted over the shell. The glyphs and running-state
    // indicators are still drawn by Windows and keep their native hit targets.
    public static class BarArt
    {

        static double Sat(double x) { return x <= 0 ? 0 : x >= 1 ? 1 : x; }
        static double Ease(double x) { x = Sat(x); return x * x * (3 - 2 * x); }
        static int Byte(double x) { return (int)(x <= 0 ? 0 : x >= 255 ? 255 : x + .5); }

        // Pixels stay premultiplied for the transparent shell overlay.
        static int Over(int under, int tint, double alpha)
        {
            if (alpha <= 0) return under;
            if (alpha >= 1) return tint | unchecked((int)0xff000000);
            double inv = 1 - alpha;
            return (Byte(255 * alpha + ((uint)under >> 24) * inv) << 24)
                | (Byte(((tint >> 16) & 255) * alpha + ((under >> 16) & 255) * inv) << 16)
                | (Byte(((tint >> 8) & 255) * alpha + ((under >> 8) & 255) * inv) << 8)
                | Byte((tint & 255) * alpha + (under & 255) * inv);
        }

        // Two separable passes keep large wallpaper details and diffuse fine noise.
        static void Blur(int[] input, int[] output, int lines, int length, int step, int pitch, int radius)
        {
            int n = 2 * radius + 1;
            for (int line = 0; line < lines; line++)
            {
                int start = line * pitch;
                int r = 0, g = 0, b = 0;
                for (int i = -radius; i <= radius; i++)
                {
                    int c = input[start + Math.Max(0, Math.Min(length - 1, i)) * step];
                    r += (c >> 16) & 255; g += (c >> 8) & 255; b += c & 255;
                }
                for (int i = 0; i < length; i++)
                {
                    output[start + i * step] = (r / n << 16) | (g / n << 8) | b / n;
                    int sub = input[start + Math.Max(0, i - radius) * step];
                    int add = input[start + Math.Min(length - 1, i + radius + 1) * step];
                    r += ((add >> 16) & 255) - ((sub >> 16) & 255);
                    g += ((add >> 8) & 255) - ((sub >> 8) & 255);
                    b += (add & 255) - (sub & 255);
                }
            }
        }

        static int[] ReadWallpaper(Size size, Bitmap strip)
        {
            int[] result = new int[size.Width * size.Height];
            if (strip == null)
            {
                for (int i = 0; i < result.Length; i++) result[i] = 0xbad8e6;
                return result;
            }
            using (Bitmap bg = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bg))
                    g.DrawImage(strip, new Rectangle(Point.Empty, size), 0, 0, strip.Width, strip.Height,
                                GraphicsUnit.Pixel);
                BitmapData data = bg.LockBits(new Rectangle(Point.Empty, size), ImageLockMode.ReadOnly,
                                              PixelFormat.Format32bppArgb);
                try { Marshal.Copy(data.Scan0, result, 0, result.Length); }
                finally { bg.UnlockBits(data); }
            }
            return result;
        }

        public enum Side { Left, Top, Right, Bottom }
        public static Side Position(Rectangle bar, Rectangle display)
        {
            if (bar.Height > bar.Width)
                return Math.Abs(bar.Left-display.Left) <= Math.Abs(bar.Right-display.Right) ? Side.Left : Side.Right;
            return Math.Abs(bar.Top-display.Top) <= Math.Abs(bar.Bottom-display.Bottom) ? Side.Top : Side.Bottom;
        }
        public static Bitmap Paint(Size size, Bitmap wallpaperStrip, List<Rectangle> buttons, Side side)
        {
            int w = size.Width, h = size.Height;
            if (w <= 0 || h <= 0) throw new ArgumentOutOfRangeException("size");
            bool vertical = h > w;
            int thick = Math.Min(w, h), length = Math.Max(w, h);

            // Project buttons onto the long axis. A single continuous profile
            // covers the full thickness of the bar, with no per-icon outlines.
            bool[] occupied = new bool[length];
            Rectangle bounds = new Rectangle(Point.Empty, size);
            if (buttons != null)
            {
                foreach (Rectangle button in buttons)
                {
                    Rectangle visible = Rectangle.Intersect(bounds, button);
                    if (visible.Width <= 0 || visible.Height <= 0) continue;
                    int first = vertical ? visible.Top : visible.Left;
                    int last = vertical ? visible.Bottom : visible.Right;
                    for (int j = first; j < last; j++) occupied[j] = true;
                }
            }

            // Bidirectional easing restores the wallpaper in open stretches.
            // Small spaces between adjacent icons stay visually continuous.
            double transition = thick * 1.45;
            double distance = transition;
            double[] opacity = new double[length];
            for (int j = 0; j < length; j++)
            {
                distance = occupied[j] ? 0 : distance + 1;
                opacity[j] = Ease(distance / transition);
            }
            distance = transition;
            for (int j = length - 1; j >= 0; j--)
            {
                distance = occupied[j] ? 0 : distance + 1;
                double pos = j + .5;
                double tray = Ease((pos - length + thick * (vertical ? 8.7 : 6.9)) / (thick * 1.6));
                double blend = Transparency.Values[0]/100.0;
                double glass = blend * (1 - .58 * tray);
                double underIcons = .09 * blend;
                opacity[j] = underIcons + (glass - underIcons) * opacity[j] * Ease(distance / transition);
            }

            int[] wall = ReadWallpaper(size, wallpaperStrip);
            int[] soft = new int[wall.Length], pixels = new int[wall.Length];
            int radius = Math.Max(1, (int)Math.Round(.035 * thick));
            Blur(wall, pixels, h, w, 1, w, radius);
            Blur(pixels, soft, w, h, w, 1, radius);
            for (int y = 0, i = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++, i++)
                {
                    // Tint continuously up to the native boundary. An edge band,
                    // even a translucent one, reads as a second frame against the shell.
                    int longPos = vertical ? y : x;
                    // Retain the natural wallpaper hue and fine detail without
                    // sharpening or drawing a highlight along the screen edge.
                    int tint = Over(soft[i] | unchecked((int)0xff000000), wall[i], .48);
                    pixels[i] = Over(0, tint, opacity[longPos]);
                }
            }

            Bitmap image = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            BitmapData write = image.LockBits(new Rectangle(Point.Empty, size), ImageLockMode.WriteOnly,
                                              PixelFormat.Format32bppPArgb);
            try { Marshal.Copy(pixels, 0, write.Scan0, pixels.Length); }
            finally { image.UnlockBits(write); }
            return image;
        }

    }
}
