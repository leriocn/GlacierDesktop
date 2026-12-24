using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace Glacier
{
    // Produces pixels only. Explorer continues to own every desktop item.
    internal static class Veil
    {
        // MSAA supplies the whole item in physical pixels, including the shortcut
        // badge and the wrapped label. Allow a small fringe for the drop shadow.
        private static Rectangle WithShadow(Rectangle box)
        {
            int pad = Math.Max(2, Math.Min(8, (Math.Min(box.Width, box.Height) + 23) / 24));
            box.Inflate(pad, pad);
            box.Height += (pad + 1) / 2;
            return box;
        }

        public static Bitmap Make(List<Shell.Spot> spots, Screen screen, Bitmap wallpaper,
                                  out Rectangle cover)
        {
            cover = Rectangle.Empty;
            if (spots == null || spots.Count == 0 || screen == null || wallpaper == null) return null;
            Rectangle monitor = screen.Bounds;
            // On a display-mode change, wait for the matching Shell.Wall frame.
            if (wallpaper.Size != monitor.Size) return null;
            Rectangle frame = new Rectangle(Point.Empty, monitor.Size);

            // Winding keeps overlapping rectangles solid. Work in monitor-local
            // pixels, including when the monitor is left of or above the primary.
            using (var hideShadow = new GraphicsPath(FillMode.Winding))
            {
                foreach (Shell.Spot spot in spots)
                {
                    if (spot == null || spot.Box.Width <= 0 || spot.Box.Height <= 0) continue;
                    Rectangle box = spot.Box;
                    box.Offset(-monitor.Left, -monitor.Top);
                    Rectangle shadow = Rectangle.Intersect(frame, WithShadow(box));
                    if (shadow.Width <= 0 || shadow.Height <= 0) continue;
                    hideShadow.AddRectangle(shadow);
                }
                if (hideShadow.PointCount == 0) return null;

                using (var mask = new Region(hideShadow))
                using (var identity = new Matrix())
                {
                    RectangleF[] spans = mask.GetRegionScans(identity);
                    if (spans.Length == 0) return null;
                    Rectangle bounds = Rectangle.Round(spans[0]);
                    for (int i = 1; i < spans.Length; ++i)
                        bounds = Rectangle.Union(bounds, Rectangle.Round(spans[i]));
                    if (bounds.Width <= 0 || bounds.Height <= 0) return null;

                    // Allocate only the tight bounding box. Unpainted gaps remain
                    // alpha zero so the original desktop shows through there.
                    var image = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppPArgb);
                    try
                    {
                        using (Graphics g = Graphics.FromImage(image))
                        {
                            g.CompositingMode = CompositingMode.SourceCopy;
                            g.InterpolationMode = InterpolationMode.NearestNeighbor;
                            g.PixelOffsetMode = PixelOffsetMode.Half;
                            foreach (RectangleF span in spans)
                            {
                                Rectangle src = Rectangle.Round(span);
                                Rectangle dst = src;
                                dst.Offset(-bounds.Left, -bounds.Top);
                                g.DrawImage(wallpaper, dst, src, GraphicsUnit.Pixel);
                            }
                        }
                        cover = bounds;
                        cover.Offset(monitor.Location);
                        return image;
                    }
                    catch
                    {
                        image.Dispose();
                        throw;
                    }
                }
            }
        }
    }
}
