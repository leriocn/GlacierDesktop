using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Glacier
{
    /// <summary>Paints a glass surface from one screen-sized wallpaper, in physical pixels.</summary>
    public static class Lens
    {
        private const PixelFormat Format = PixelFormat.Format32bppPArgb;
        private static readonly object Sync = new object();
        private static Scene cache;

        // Two focal planes. The body diffuses broad shapes, while the short focal
        // length near a rounded lip brings smaller details back into focus.
        private sealed class Scene
        {
            public readonly WeakReference Source;
            public readonly int W, H;
            public readonly double ScaleX, ScaleY;
            public readonly byte[] Sharp, Soft;

            public Scene(Bitmap source, bool diffuseOnly)
            {
                Source = new WeakReference(source);
                W = Math.Max(2, (source.Width + 3) / 4);
                H = Math.Max(2, (source.Height + 3) / 4);
                ScaleX = (double)W / source.Width;
                ScaleY = (double)H / source.Height;
                Sharp = new byte[4 * W * H];
                Soft = new byte[Sharp.Length];
                using (Bitmap reduced = new Bitmap(W, H, Format))
                {
                    Rectangle bounds = new Rectangle(0, 0, W, H);
                    using (Graphics g = Graphics.FromImage(reduced))
                    using (ImageAttributes attr = new ImageAttributes())
                    {
                        g.Clear(Color.FromArgb(18, 44, 60));
                        g.InterpolationMode = diffuseOnly ? InterpolationMode.Bilinear : InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.Half;
                        attr.SetWrapMode(WrapMode.TileFlipXY);
                        g.DrawImage(source, bounds, 0, 0, source.Width, source.Height, GraphicsUnit.Pixel, attr);
                    }
                    BitmapData bits = reduced.LockBits(bounds, ImageLockMode.ReadOnly, Format);
                    try { Marshal.Copy(bits.Scan0, Sharp, 0, Sharp.Length); }
                    finally { reduced.UnlockBits(bits); }
                }
                // Three separable box passes approximate a Gaussian, sigma ~10px.
                // Transpose each pass so the next one also reads contiguous rows.
                byte[] tmp = new byte[Soft.Length];
                Pass(Sharp, tmp, W, H, 2);
                Pass(tmp, Soft, H, W, 2);
                for (int loop = 0; loop < 2; loop++)
                {
                    Pass(Soft, tmp, W, H, 2);
                    Pass(tmp, Soft, H, W, 2);
                }
            }

            private static void Pass(byte[] src, byte[] dst, int width, int height, int radius)
            {
                int count = 2 * radius + 1;
                for (int y = 0; y < height; y++)
                {
                    int row = y * width * 4;
                    int b = radius, g = radius, r = radius;
                    for (int k = -radius; k <= radius; k++)
                    {
                        int p = row + 4 * Math.Min(width - 1, Math.Max(0, k));
                        b += src[p]; g += src[p + 1]; r += src[p + 2];
                    }
                    for (int x = 0; x < width; x++)
                    {
                        int p = (x * height + y) * 4;
                        dst[p] = (byte)(b / count); dst[p + 1] = (byte)(g / count); dst[p + 2] = (byte)(r / count);
                        int a = row + 4 * Math.Max(0, x - radius);
                        int z = row + 4 * Math.Min(width - 1, x + radius + 1);
                        b += src[z] - src[a]; g += src[z + 1] - src[a + 1]; r += src[z + 2] - src[a + 2];
                    }
                }
            }

            public void Sample(byte[] map, double sx, double sy, out double b, out double g, out double r)
            {
                double x = Math.Max(0, Math.Min(W - 1.000001, sx * ScaleX - .5));
                double y = Math.Max(0, Math.Min(H - 1.000001, sy * ScaleY - .5));
                int ix = (int)x, iy = (int)y;
                x -= ix; y -= iy;
                int i = (iy * W + ix) * 4, j = i + W * 4;
                double a = (1 - x) * (1 - y), c = x * (1 - y), d = (1 - x) * y, e = x * y;
                b = map[i] * a + map[i + 4] * c + map[j] * d + map[j + 4] * e;
                g = map[i + 1] * a + map[i + 5] * c + map[j + 1] * d + map[j + 5] * e;
                r = map[i + 2] * a + map[i + 6] * c + map[j + 2] * d + map[j + 6] * e;
            }
        }

        public static void Invalidate() { lock (Sync) cache = null; }
        private static double Unit(double x) { return x <= 0 ? 0 : x >= 1 ? 1 : x; }
        private static double Sq(double x) { return x * x; }
        private static byte Channel(double x, double a) { return (byte)(Math.Max(0, Math.Min(255, x)) * a + .5); }

        public static Bitmap Make(Bitmap wallpaper, Rectangle rect, int radius, bool desktop = false, bool smoothFrame = false)
        {
            if (wallpaper == null) throw new ArgumentNullException("wallpaper");
            if (rect.Width < 1 || rect.Height < 1) throw new ArgumentOutOfRangeException("rect");
            Scene scene;
            lock (Sync)
            {
                if (cache == null || !Object.ReferenceEquals(cache.Source.Target, wallpaper))
                    cache = new Scene(wallpaper,smoothFrame);
                scene = cache;
            }
            // DWM owns the silhouette of ordinary windows. Work at the
            // resolution of the diffuse map and never sharpen its outer rim.
            int w = smoothFrame ? Math.Max(1,(rect.Width+3)/4) : rect.Width;
            int h = smoothFrame ? Math.Max(1,(rect.Height+3)/4) : rect.Height;
            double stepX = (double)rect.Width/w, stepY = (double)rect.Height/h;
            byte[] pixels = new byte[w * h * 4];
            double rad = Math.Max(0, Math.Min(Math.Min(w, h) * .5, radius));
            double bevel = Math.Max(3, Math.Min(26, rad * .335));
            double hair = Math.Max(.85, Math.Min(1.9, rad * .026));
            for (int y = 0; y < h; y++)
            {
                double cy = y + .5, v = cy / h;
                double top = Math.Min(cy, h - cy), ry = Math.Max(0, rad - top);
                double signY = cy < h * .5 ? -1 : 1;
                for (int x = 0; x < w; x++)
                {
                    double cx = x + .5, u = cx / w;
                    double side = Math.Min(cx, w - cx), rx = Math.Max(0, rad - side);
                    double signX = cx < w * .5 ? -1 : 1;
                    double d, nx, ny;
                    if (rx > 0 && ry > 0)
                    {
                        double len = Math.Sqrt(rx * rx + ry * ry);
                        d = rad - len;
                        if (d <= -.5) continue;
                        nx = signX * rx / len; ny = signY * ry / len;
                    }
                    else if (side < top) { d = side; nx = signX; ny = 0; }
                    else { d = top; nx = 0; ny = signY; }

                    // At grazing angles the lens folds the surroundings back into
                    // the border. At the centre the wallpaper stays registered.
                    double t = smoothFrame ? 0 : Unit(1 - d / (bevel * 1.36));
                    double bend = bevel * t * t * (1.18 + .38 * Math.Abs(nx * ny));
                    double sx = rect.X + cx * stepX - nx * bend, sy = rect.Y + cy * stepY - ny * bend;
                    double b, g, r;
                    scene.Sample(scene.Soft, sx, sy, out b, out g, out r);
                    if (t > 0)
                    {
                        double bs, gs, rs, b2, g2, r2;
                        double split = t * hair * 1.38;
                        scene.Sample(scene.Sharp, sx - nx * split, sy - ny * split, out bs, out gs, out rs);
                        scene.Sample(scene.Sharp, sx + nx * split, sy + ny * split, out b2, out g2, out r2);
                        double mix = desktop ? .09*t : t;
                        b += (bs - b) * mix; g += ((gs + g2) * .5 - g) * mix; r += (r2 - r) * mix;
                    }

                    // Roll off white surf while retaining the surrounding sea's
                    // chroma. The glass is darkest just beneath the inner lip.
                    double luma = .22 * r + .70 * g + .08 * b;
                    double gain = desktop ? .65 / (1 + luma / 202) : .94 / (1 + luma / 188);
                    double inner = smoothFrame ? 0 : Sq(Unit(1 - Math.Abs(d - bevel * .47) / (bevel * .66)));
                    double tint = gain * (1 - .25 * inner + .31 * t * t);
                    double sat = 1.13 + .11 * t;
                    double diagonal = v - .69 * u + .068;
                    double sweep = Sq(Unit(1 - Math.Abs(diagonal) / .37));
                    double reflected = 3 + 9 * sweep + 7 * Sq(1 - v) * (1 - u) + 3 * v * u;
                    r = (luma + (r - luma) * sat) * tint + 3 + reflected;
                    g = (luma + (g - luma) * sat) * tint + 8 + reflected * 1.05;
                    b = (luma + (b - luma) * sat) * tint + 13 + reflected * 1.12;
                    if (t > 0)
                    {
                        // A broad reflected sky, a narrow white rim, then a cool
                        // secondary reflection on the opposite edge of the bevel.
                        double key = Unit(-.56 * nx - .83 * ny);
                        double bounce = Unit(.80 * nx + .60 * ny);
                        double corner = Math.Abs(2 * nx * ny);
                        double rim = Unit(1 - Math.Abs(d - hair * .82) / (hair * 1.03));
                        double arc = Sq(Unit(1 - Math.Abs(d - hair * 2.2) / (bevel * .47)));
                        double sparkle = Sq(Unit(1 - Math.Abs(u + v - 1.71) / .19));
                        double neon = rim * (.32 + .43 * key + .25 * bounce + .15 * corner + .14 * sparkle);
                        double white = Unit(neon + arc * (.045 + .15 * key + .082 * bounce + .06 * corner));
                        if (desktop) white *= .45;
                        double fringe = 19 * arc * (.42 + .58 * corner);
                        r += (255 - r) * white + fringe * bounce;
                        g += (255 - g) * white + fringe * .43;
                        b += (255 - b) * white + fringe * key;
                    }
                    double alpha = smoothFrame ? 1 : Unit(d + .5) * (desktop ? 1.0 : .979 + .021 * t);
                    int p = (y * w + x) * 4;
                    pixels[p] = Channel(b, alpha); pixels[p + 1] = Channel(g, alpha);
                    pixels[p + 2] = Channel(r, alpha); pixels[p + 3] = (byte)(alpha * 255 + .5);
                }
            }
            Bitmap output = new Bitmap(w, h, Format);
            BitmapData data = output.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, Format);
            try { Marshal.Copy(pixels, 0, data.Scan0, pixels.Length); }
            finally { output.UnlockBits(data); }
            if (!smoothFrame) return output;
            using (output)
            {
                Bitmap large = new Bitmap(rect.Width, rect.Height, Format);
                using (Graphics g = Graphics.FromImage(large))
                using (ImageAttributes attr = new ImageAttributes())
                {
                    g.CompositingMode = CompositingMode.SourceCopy;
                    g.InterpolationMode = InterpolationMode.Bilinear;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    attr.SetWrapMode(WrapMode.TileFlipXY);
                    g.DrawImage(output, new Rectangle(Point.Empty,large.Size), 0, 0, w, h, GraphicsUnit.Pixel, attr);
                }
                return large;
            }
        }
    }
}
