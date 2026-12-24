using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace Glacier
{
    // Only the translucent coating is drawn. All text, glyphs, focus cues and
    // pointer feedback come from the real controls underneath the coating.
    public static class PanelArt
    {
        static Color Ink(int a, int rgb)
        {
            return Color.FromArgb(a, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);
        }

        // Borrow a little local colour from the background at the two poles
        // of the rim. No intermediate bitmap or screen content is needed.
        static Color Tint(Bitmap strip, float x, float y, int a, Color baseColor)
        {
            if (strip == null) return Color.FromArgb(a, baseColor);
            int px = (int)Math.Max(0, Math.Min(strip.Width - 1, x));
            int py = (int)Math.Max(0, Math.Min(strip.Height - 1, y));
            Color c = strip.GetPixel(px, py);
            return Color.FromArgb(a, (c.R + baseColor.R * 2) / 3,
                (c.G + baseColor.G * 2) / 3, (c.B + baseColor.B * 2) / 3);
        }

        static GraphicsPath Round(RectangleF box, float radius, float inset)
        {
            box.Inflate(-inset, -inset);
            GraphicsPath path = new GraphicsPath();
            float d = Math.Min(Math.Min(box.Width, box.Height), 2 * (radius - inset));
            if (d < 1)
            {
                path.AddRectangle(box);
                return path;
            }
            path.AddArc(box.Left, box.Top, d, d, 180, 90);
            path.AddArc(box.Right - d, box.Top, d, d, 270, 90);
            path.AddArc(box.Right - d, box.Bottom - d, d, d, 0, 90);
            path.AddArc(box.Left, box.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        static LinearGradientBrush Flow(RectangleF rect, float angle,
                                        float[] stops, params Color[] colors)
        {
            // Keep the gradient seam outside the anti-aliased border.
            rect.Inflate(1, 1);
            LinearGradientBrush b = new LinearGradientBrush(rect, colors[0],
                colors[colors.Length - 1], angle, true);
            b.WrapMode = WrapMode.TileFlipXY;
            b.InterpolationColors = new ColorBlend(colors.Length)
                { Positions = stops, Colors = colors };
            return b;
        }

        static void Trace(Graphics g, GraphicsPath path, Brush brush, float width)
        {
            using (Pen p = new Pen(brush, width))
            {
                p.LineJoin = LineJoin.Round;
                g.DrawPath(p, path);
            }
        }

        static void Frame(Graphics g, RectangleF box, float s, string kind, Bitmap strip)
        {
            bool app = kind == "Settings" || kind == "Explorer";
            float r = s * (app ? 8 : 9);
            float line = Math.Max(1f, .92f * s);
            Color poleA = Tint(strip, box.Width * .17f, 6 * s, 100, Ink(255, 0x62daff));
            Color poleB = Tint(strip, box.Width * .85f, box.Height - 6 * s, 102, Ink(255, 0x999aff));
            using (GraphicsPath face = Round(box, r, line * .58f))
            {
                // A single low-alpha pass across the content. The stronger
                // reflections below are confined to the bezel and the controls.
                using (LinearGradientBrush body = Flow(box, 41,
                    new float[] { 0, .12f, .37f, .56f, .79f, 1 },
                    Ink(app ? 20 : 31, 0xb2efff), Ink(15, 0x9ccfff),
                    Ink(6, 0xc2ecff), Ink(3, 0xe5faff),
                    Ink(9, 0x8ee4ff), Ink(app ? 18 : 28, 0xbbbeff)))
                    g.FillPath(body, face);

                using (LinearGradientBrush rim = Flow(box, 38,
                    new float[] { 0, .11f, .29f, .47f, .64f, .78f, .93f, 1 },
                    Ink(234, 0xffffff), Ink(174, 0xf3ffff), poleA, Ink(70, 0x73c4f5),
                    Ink(111, 0xf5ffff), poleB, Ink(194, 0xe9f9ff), Ink(213, 0xffffff)))
                    Trace(g, face, rim, line);
            }
            using (GraphicsPath edge = Round(box, r, 1.65f * line))
            using (LinearGradientBrush split = Flow(box, 52,
                new float[] { 0, .19f, .41f, .63f, .88f, 1 },
                Ink(69, 0x4f98b9), Ink(57, 0x4f7dbe), Ink(35, 0xb3a4e7),
                Ink(54, 0x3889ab), Ink(73, 0x395489), Ink(87, 0x344665)))
                Trace(g, edge, split, .94f * line);
            using (GraphicsPath inside = Round(box, r, 3.4f * line))
            using (LinearGradientBrush light = Flow(box, 32,
                new float[] { 0, .14f, .38f, .52f, .72f, .93f, 1 },
                Ink(81, 0xffffff), Ink(32, 0x9ce9ff), Ink(23, 0x6aa2f6),
                Ink(13, 0xe5faff), Ink(33, 0x9cafff), Ink(47, 0xb0ffff), Ink(62, 0xffffff)))
                Trace(g, inside, light, 2.2f * line);
            using (GraphicsPath inner = Round(box, r, 6.1f * line))
            using (SolidBrush haze = new SolidBrush(Ink(app ? 10 : 15, 0x9fdfff)))
                Trace(g, inner, haze, 3.3f * line);
        }

        static void Lens(Graphics g, Rectangle rect, float s, bool search, Bitmap strip)
        {
            float side = Math.Min(rect.Width, rect.Height);
            if (side < 6) return;
            RectangleF box = rect;
            float line = Math.Max(.84f, Math.Min(.67f * s, side * .033f));
            float pad = search ? 0 : Math.Min(side * .15f, 7 * s);
            box.Inflate(pad, pad);
            float rad = search ? Math.Min(9 * s, side * .26f) : (side + 2 * pad) * .148f;
            Color cold = Tint(strip, box.Left, box.Top, search ? 102 : 92, Ink(255, 0x65caff));
            Color warm = Tint(strip, box.Right, box.Bottom, 95, Ink(255, 0xbbaeff));
            RectangleF below = box;
            below.Offset(0, line * .91f);
            using (GraphicsPath shadow = Round(below, rad, .38f * line))
            using (SolidBrush shade = new SolidBrush(Ink(search ? 26 : 22, 0x102c50)))
                Trace(g, shadow, shade, 1.52f * line);

            using (GraphicsPath face = Round(box, rad, line * .58f))
            {
                // Keep the centre clear, with a shallow sloping highlight.
                using (LinearGradientBrush shine = Flow(box, search ? 78 : 62,
                    new float[] { 0, .13f, .32f, .50f, .73f, .94f, 1 },
                    Ink(84, 0xffffff), Ink(search ? 28 : 39, 0xe3fbff),
                    Ink(7, 0xdbf7ff), Ink(1, 0xffffff), Ink(7, 0xb0ceff),
                    Ink(33, 0x89d8ff), Ink(56, 0xefffff)))
                    g.FillPath(shine, face);
                using (LinearGradientBrush rim = Flow(box, 43,
                    new float[] { 0, .16f, .34f, .55f, .72f, .91f, 1 },
                    Ink(172, 0xffffff), Ink(138, 0xf8ffff), cold, Ink(70, 0xb6d9fa),
                    warm, Ink(147, 0xffffff), Ink(119, 0xd6faff)))
                    Trace(g, face, rim, line * 1.12f);
            }
            if (side < line * 7 || !search) return;
            using (GraphicsPath inner = Round(box, rad, line * 1.74f))
            using (LinearGradientBrush caustic = Flow(box, 71,
                new float[] { 0, .18f, .46f, .70f, .88f, 1 },
                Ink(84, 0xa0eaff), Ink(29, 0x6cb5ee), Ink(23, 0x6778b9),
                Ink(38, 0x419ccc), Ink(65, 0xafebff), Ink(142, 0xfcffff)))
                Trace(g, inner, caustic, line * .96f);
        }

        public static Bitmap Paint(Size size, float scale, string kind,
            List<Rectangle> icons, List<Rectangle> searches, Bitmap strip)
        {
            if (size.Width < 1 || size.Height < 1) throw new ArgumentOutOfRangeException("size");
            float s = Math.Max(.65f, Math.Min(scale, 6f));
            Bitmap image = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
            try
            {
                using (Graphics g = Graphics.FromImage(image))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    Rectangle area = new Rectangle(Point.Empty, size);
                    if (Math.Min(size.Width, size.Height) > 18 * s)
                        Frame(g, area, s, kind, strip);
                    if (searches != null)
                        foreach (Rectangle field in searches)
                            if (area.IntersectsWith(field)) Lens(g, field, s, true, strip);
                    if (icons != null)
                        foreach (Rectangle icon in icons)
                            if (area.IntersectsWith(icon)) Lens(g, icon, s, false, strip);
                }
                return image;
            }
            catch { image.Dispose(); throw; }
        }
    }
}
