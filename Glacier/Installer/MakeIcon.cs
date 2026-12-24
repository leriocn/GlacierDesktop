using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

// Build-time artwork. All dimensions are relative to the icon's square canvas.
internal static class MakeIcon
{
    private struct Ink
    {
        public double R, G, B;
        public Ink(double r, double g, double b) { R = r; G = g; B = b; }
        public void Mix(double r, double g, double b, double weight)
        {
            double t = Clamp(weight);
            R += (r - R) * t; G += (g - G) * t; B += (b - B) * t;
        }
    }

    private static double Clamp(double t) { return t <= 0 ? 0 : t >= 1 ? 1 : t; }
    private static double Sq(double x) { return x * x; }
    private static double Fifth(double x) { return x * x * x * x * x; }
    private static byte Byte(double x) { return (byte)(Math.Max(0, Math.Min(x, 255)) + .5); }

    // Signed distance to a round-cornered rectangular pane, negative inside.
    private static double Pane(double x, double y, double w, double h, double radius)
    {
        double u = Math.Abs(x) - w + radius, v = Math.Abs(y) - h + radius;
        if (u <= 0 || v <= 0) return Math.Max(u, v) - radius;
        return Math.Sqrt(u * u + v * v) - radius;
    }

    private static void Card(ref Ink c, double x, double y, bool front, double small)
    {
        double cs = front ? .985 : .974, sn = front ? .173 : -.226;
        x -= front ? .567 : .416;
        y -= front ? .577 : .389;
        double u = x * cs + y * sn, v = y * cs - x * sn;
        double hw = front ? .274 : .253, hh = front ? .187 : .175;
        double radius = .061 + small * .009;
        double dist = Pane(u, v, hw, hh, radius);
        if (dist > .133) return;
        double shadow = Pane(u - .004, v - .031, hw, hh, radius);
        c.Mix(6, 23, 122, (front ? .52 : .37) * Sq(Clamp(1 - shadow / .092)));
        if (dist > 0) return;

        double a = .5 + u / (2 * hw), b = .5 + v / (2 * hh);
        double depth = -dist;
        double rim = (front ? .014 : .012) + .037 * small;
        double shine = Clamp(1 - .63 * a - .72 * b);
        double arc = Sq(Clamp(1 - Math.Abs(b + .39 * a - .35) / .36));
        if (front)
        {
            // A pearly front sheet, with sky and violet reflections on its lip.
            c.Mix(208, 243, 255, .81 + .09 * small);
            c.Mix(138, 159, 255, .52 * a * b);
            c.Mix(255, 255, 255, .22 + .72 * shine + .20 * arc);
            c.Mix(83, 129, 246, .22 * Sq(Clamp(1 - Math.Abs(depth - rim * 1.4) / .041)));
        }
        else
        {
            c.Mix(60, 222, 249, .73);
            c.Mix(70, 111, 252, .58 * b + .10 * a);
            c.Mix(219, 255, 255, .12 + .44 * shine + .18 * arc);
        }
        if (depth < rim)
            c.Mix(255, 255, 255, .82 + .17 * shine + .08 * (1 - b) + .1 * small);
        else
            c.Mix(255, 255, 255, (.10 + .28 * shine) * Sq(Clamp(1 - (depth - rim) / .045)));
    }

    private static double Paint(double x, double y, double small, out Ink c)
    {
        double dx = x - .5, dy = y - .489;
        double radius = .467 + .015 * small;
        double distance = radius - Math.Pow(Fifth(Math.Abs(dx)) + Fifth(Math.Abs(dy)), .2);
        if (distance < 0)
        {
            c = new Ink(14, 38, 111);
            return .31 * Sq(Clamp(1 + (distance + .031 * dy) / .037));
        }
        double uv = .44 * x + .56 * y;
        c = new Ink(20, 221, 244);
        c.Mix(10, 112, 245, (uv - .10) * 2.28);
        c.Mix(103, 50, 229, (uv - .51) * 2.4);
        c.Mix(81, 255, 228, .78 * Clamp(1 - 2.1 * x - .90 * y));
        c.Mix(23, 56, 193, .32 * Clamp(1 - 2.2 * x) * y);
        c.Mix(208, 122, 255, .60 * Clamp(1 - 6.4 * Sq(x - .92) - 16 * Sq(y - .90)));
        double ribbon = y - .21 - .42 * x + .27 * Sq(x - .7);
        c.Mix(224, 255, 255, .16 * Sq(Clamp(1 - Math.Abs(ribbon) / .29)));
        c.Mix(255, 255, 255, .29 * Sq(Clamp(1 - 2.6 * y)));
        double key = Clamp(.49 - dx * .65 - dy * 1.07);
        double bevel = Sq(Clamp(1 - distance / .077));
        c.Mix(15, 34, 147, .53 * bevel * (1 - key));
        c.Mix(174, 247, 255, .54 * bevel * key);
        double hair = .009 + .010 * small;
        double rim = Clamp(1 - Math.Abs(distance - hair) / hair);
        c.Mix(255, 255, 255, rim * (.21 + .56 * key + .16 * Clamp(4 * (uv - .69))));
        Card(ref c, x, y, false, small);
        Card(ref c, x, y, true, small);
        return 1;
    }

    private static byte[] Frame(int n)
    {
        // Resolve in premultiplied colour, then write straight alpha to the PNG.
        int samples = Math.Max(4, 192 / n);
        double small = Clamp((1.0 / n - 1.0 / 80) * 20);
        byte[] pixels = new byte[n * n * 4];
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            double a = 0, r = 0, g = 0, b = 0;
            for (int j = 0; j < samples; j++)
            for (int i = 0; i < samples; i++)
            {
                Ink color;
                double coverage = Paint((x + (i + .5) / samples) / n, (y + (j + .5) / samples) / n, small, out color);
                a += coverage;
                r += coverage * color.R; g += coverage * color.G; b += coverage * color.B;
            }
            if (a <= 0) continue;
            int offset = (y * n + x) * 4;
            pixels[offset] = Byte(b / a); pixels[offset + 1] = Byte(g / a);
            pixels[offset + 2] = Byte(r / a); pixels[offset + 3] = Byte(255 * a / (samples * samples));
        }
        using (Bitmap bitmap = new Bitmap(n, n, PixelFormat.Format32bppArgb))
        using (MemoryStream buffer = new MemoryStream())
        {
            BitmapData data = bitmap.LockBits(new Rectangle(0, 0, n, n), ImageLockMode.WriteOnly, bitmap.PixelFormat);
            try { Marshal.Copy(pixels, 0, data.Scan0, pixels.Length); }
            finally { bitmap.UnlockBits(data); }
            bitmap.Save(buffer, ImageFormat.Png);
            return buffer.ToArray();
        }
    }

    public static void Main(string[] args)
    {
        if (args.Length != 1) throw new ArgumentException("Expected the destination .ico path.");
        int[] sizes = { 16, 24, 32, 48, 64, 128, 256 };
        byte[][] frames = new byte[sizes.Length][];
        for (int i = 0; i < sizes.Length; i++) frames[i] = Frame(sizes[i]);
        using (BinaryWriter file = new BinaryWriter(File.Create(args[0])))
        {
            file.Write((ushort)0); file.Write((ushort)1); file.Write((ushort)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                byte side = (byte)(sizes[i] == 256 ? 0 : sizes[i]);
                file.Write(side); file.Write(side);
                file.Write((byte)0); file.Write((byte)0);
                file.Write((ushort)1); file.Write((ushort)32);
                file.Write(frames[i].Length); file.Write(offset);
                offset += frames[i].Length;
            }
            foreach (byte[] bytes in frames) file.Write(bytes);
        }
    }
}
