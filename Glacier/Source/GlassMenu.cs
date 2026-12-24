using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Glacier
{
    internal static class GlassMenu
    {
        private static readonly Color Paper = Color.FromArgb(31, 44, 62);
        private static readonly Color White = Color.FromArgb(245, 249, 255);
        private static readonly Color Coral = Color.FromArgb(255, 161, 151);
        private static readonly Color Sky = Color.FromArgb(133, 206, 255);
        private static readonly ConditionalWeakTable<ToolStripDropDown, Skin> Skins =
            new ConditionalWeakTable<ToolStripDropDown, Skin>();
        private static readonly Painter Renderer = new Painter();

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(Point screen, uint flags);
        [DllImport("shcore.dll")]
        private static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint dpiX, out uint dpiY);

        public static void Style(ContextMenuStrip menu)
        {
            if (menu != null && !menu.IsDisposed) Attach(menu);
        }

        private static void Attach(ToolStripDropDown menu)
        {
            Skin skin;
            if (Skins.TryGetValue(menu, out skin)) return;
            skin = new Skin(menu);
            Skins.Add(menu, skin);
            skin.Start();
        }

        private static float DpiScale(ToolStripDropDown menu)
        {
            Skin parent;
            ToolStripDropDown previous = menu.OwnerItem == null ? null : menu.OwnerItem.Owner as ToolStripDropDown;
            if (previous != null && previous.Visible && Skins.TryGetValue(previous, out parent)) return parent.Scale;
            try
            {
                uint dx, dy;
                if (GetDpiForMonitor(MonitorFromPoint(Cursor.Position, 2), 0, out dx, out dy) == 0 && dx > 0)
                    return dx / 96f;
            }
            catch (EntryPointNotFoundException) { }
            catch (DllNotFoundException) { }
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96f;
        }

        private static GraphicsPath Round(float x, float y, float w, float h, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(w, h));
            path.AddArc(x, y, d, d, 180, 90);
            path.AddArc(x + w - d, y, d, d, 270, 90);
            path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            path.AddArc(x, y + h - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private sealed class Skin
        {
            private readonly ToolStripDropDown strip;
            private Font font;
            private bool busy;
            public float Scale = 1;
            private int Px(float n) { return (int)Math.Round(Scale * n); }
            public Skin(ToolStripDropDown menu) { strip = menu; }

            public void Start()
            {
                ToolStripDropDownMenu list = strip as ToolStripDropDownMenu;
                if (list != null) list.ShowImageMargin = list.ShowCheckMargin = false;
                strip.DropShadowEnabled = false;
                strip.BackColor = Paper;
                strip.ForeColor = White;
                strip.Renderer = Renderer;
                strip.Opening += delegate { Arrange(); };
                strip.HandleCreated += delegate { Clip(); };
                strip.SizeChanged += delegate { Clip(); };
                strip.Disposed += delegate
                {
                    Skins.Remove(strip);
                    if (font != null) { font.Dispose(); font = null; }
                };
                Arrange();
            }

            private void Arrange()
            {
                if (busy || strip.IsDisposed) return;
                busy = true;
                strip.SuspendLayout();
                try
                {
                    float s = DpiScale(strip);
                    if (font == null || Math.Abs(s - Scale) > .001)
                    {
                        Scale = s;
                        Font old = font;
                        font = new Font("Microsoft YaHei UI", 14f * Scale, FontStyle.Regular, GraphicsUnit.Pixel);
                        strip.Font = font;
                        if (old != null) old.Dispose();
                    }
                    int width = Px(strip.OwnerItem == null ? 218 : 190);
                    foreach (ToolStripItem item in strip.Items)
                    {
                        ToolStripMenuItem option = item as ToolStripMenuItem;
                        if (option == null) continue;
                        int measured = TextRenderer.MeasureText(option.Text, font, Size.Empty,
                            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.HidePrefix).Width;
                        width = Math.Max(width, Math.Min(Px(358), measured + Px(94)));
                        if (option.HasDropDownItems) Attach(option.DropDown);
                    }
                    int pad = Px(5);
                    strip.Padding = new Padding(pad);
                    strip.MinimumSize = new Size(width + 2 * pad, 0);
                    foreach (ToolStripItem item in strip.Items)
                    {
                        item.Margin = Padding.Empty;
                        item.AutoSize = false;
                        item.Size = new Size(width, Px(item is ToolStripSeparator ? 11 : 35));
                    }
                }
                finally
                {
                    strip.ResumeLayout(true);
                    busy = false;
                }
                Clip();
            }

            private void Clip()
            {
                if (busy || strip.IsDisposed || strip.Width < 3 || strip.Height < 3) return;
                WindowEdges.Round(strip,Px(8));
            }
        }

        private sealed class Painter : ToolStripRenderer
        {
            private static float ScaleOf(ToolStrip strip)
            {
                Skin skin;
                ToolStripDropDown d = strip as ToolStripDropDown;
                return d != null && Skins.TryGetValue(d, out skin) ? skin.Scale : 1;
            }

            private static void Surface(Graphics g, ToolStrip strip, Rectangle bounds)
            {
                if (strip.Width <= 1 || strip.Height <= 1) return;
                Rectangle panel = new Rectangle(-bounds.X, -bounds.Y, strip.Width, strip.Height);
                using (LinearGradientBrush b = new LinearGradientBrush(panel, Paper, Paper, 68f))
                {
                    b.InterpolationColors = new ColorBlend
                    {
                        Colors = new[] { Color.FromArgb(53, 72, 96), Color.FromArgb(39, 55, 76),
                            Color.FromArgb(28, 40, 58), Color.FromArgb(30, 43, 65) },
                        Positions = new[] { 0f, .30f, .83f, 1f }
                    };
                    g.FillRectangle(b, 0, 0, bounds.Width, bounds.Height);
                }
            }

            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
            {
                Surface(e.Graphics, e.ToolStrip, e.ToolStrip.ClientRectangle);
            }

            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
            {
                ToolStrip strip = e.ToolStrip;
                if (strip.Region == null || strip.Width < 4 || strip.Height < 4) return;
                Graphics g = e.Graphics;
                float s = ScaleOf(strip), edge = Math.Max(1f, .76f * s);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath path = Round(edge / 2, edge / 2, strip.Width - edge, strip.Height - edge, 8 * s))
                using (LinearGradientBrush b = new LinearGradientBrush(strip.ClientRectangle,
                    Color.FromArgb(125, 226, 243, 255), Color.FromArgb(54, 161, 196, 232), 74f))
                using (Pen pen = new Pen(b, edge)) g.DrawPath(pen, path);
            }

            protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
            {
                float s = ScaleOf(e.ToolStrip);
                Surface(e.Graphics, e.ToolStrip, e.Item.Bounds);
                using (Pen p = new Pen(Color.FromArgb(43, 212, 231, 255), Math.Max(1f, .65f * s)))
                    e.Graphics.DrawLine(p, 10 * s, e.Item.Height / 2, e.Item.Width - 10 * s, e.Item.Height / 2);
            }

            // Draw icon, label and state in one pass. In particular, neither the
            // standard image gutter nor the default checked-item frame is used.
            protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }
            protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) { }
            protected override void OnRenderItemImage(ToolStripItemImageRenderEventArgs e) { }
            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { }
            protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { }

            protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
            {
                ToolStripMenuItem item = e.Item as ToolStripMenuItem;
                if (item == null || item.Width < 4 || item.Height < 4) return;
                Graphics g = e.Graphics;
                float s = ScaleOf(e.ToolStrip);
                int w = item.Width, h = item.Height;
                string label = item.Text ?? "";
                bool danger = label.StartsWith("删除") || label.StartsWith("退出");
                bool active = item.Enabled && (item.Selected || item.Pressed);
                Color ink = !item.Enabled ? Color.FromArgb(162, 181, 205) : danger ? Coral : White;
                Color accent = !item.Enabled ? ink : danger ? Coral : active ? Color.FromArgb(194, 232, 255) : Sky;
                Surface(g, e.ToolStrip, item.Bounds);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                if (active)
                {
                    using (GraphicsPath path = Round(5f * s, 1.1f * s, w - 5.5f * s, h - 2.2f * s, 7.5f * s))
                    using (LinearGradientBrush b = new LinearGradientBrush(new Rectangle(0, 0, w, h),
                        Color.FromArgb(76, 106, 188, 255), Color.FromArgb(51, 83, 151, 238), 15f))
                    using (Pen line = new Pen(Color.FromArgb(43, 185, 223, 255), Math.Max(1f, s * .55f)))
                    {
                        g.FillPath(b, path);
                        g.DrawPath(line, path);
                    }
                }
                GraphicsState before = g.Save();
                g.TranslateTransform(10f * s, h / 2f - 9f * s);
                g.ScaleTransform(.90f * s, .90f * s);
                Symbol(g, label, accent);
                g.Restore(before);

                int start = (int)Math.Round(39f * s), end = (int)Math.Round((item.CheckOnClick ? 48 : 35) * s);
                Rectangle content = new Rectangle(start, 0, Math.Max(1, w - start - end), h);
                TextRenderer.DrawText(g, label, e.ToolStrip.Font, content, ink, TextFormatFlags.SingleLine |
                    TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding |
                    TextFormatFlags.HidePrefix | TextFormatFlags.PreserveGraphicsClipping |
                    TextFormatFlags.PreserveGraphicsTranslateTransform);

                before = g.Save();
                g.TranslateTransform(w - 20f * s, h / 2f);
                g.ScaleTransform(s, s);
                if (item.CheckOnClick || label=="接管设置")
                {
                    using (GraphicsPath toggle = Round(-19, -7.5f, 28, 15, 7.5f))
                    using (SolidBrush b = new SolidBrush(item.Checked ? Color.FromArgb(34, 145, 255) : Color.FromArgb(99, 119, 143)))
                        g.FillPath(b, toggle);
                    g.FillEllipse(Brushes.White, item.Checked ? -4.5f : -17, -5.5f, 11, 11);
                }
                else if (item.HasDropDownItems)
                {
                    using (Pen p = Stroke(ink, 1.5f))
                        Lines(g, p, -1, -4, 3, 0, -1, 4);
                }
                else if (item.Checked)
                {
                    using (Pen p = Stroke(Color.FromArgb(88, 194, 255), 2.1f))
                        Lines(g, p, -5, 0, -1.5f, 3.5f, 5, -4);
                }
                g.Restore(before);
            }

            private static Pen Stroke(Color color, float width)
            {
                return new Pen(color, width) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            }

            private static void Lines(Graphics g, Pen p, params float[] xy)
            {
                PointF[] points = new PointF[xy.Length / 2];
                for (int n = 0; n < points.Length; n++) points[n] = new PointF(xy[2 * n], xy[2 * n + 1]);
                g.DrawLines(p, points);
            }

            private static void Box(Graphics g, Pen p, float x, float y, float w, float h, float r)
            {
                using (GraphicsPath shape = Round(x, y, w, h, r)) g.DrawPath(p, shape);
            }

            private static void Symbol(Graphics g, string text, Color c)
            {
                using (Pen p = Stroke(c, 1.55f))
                using (SolidBrush b = new SolidBrush(c))
                {
                    if (text == "打开应用中心" || text == "原生桌面")
                    {
                        int n = text == "原生桌面" ? 2 : 3;
                        float step = 18f / n;
                        for (int y = 0; y < n; y++)
                        for (int x = 0; x < n; x++)
                        {
                            using (GraphicsPath tile = Round(2 + x * step, 2 + y * step, step - 2, step - 2, 1.15f))
                                g.FillPath(b, tile);
                        }
                    }
                    else if (text == "接管设置")
                    {
                        Box(g,p,1,4,18,12,2);
                        for(int j=0;j<2;j++)for(int i=0;i<5;i++)g.FillRectangle(b,3.35f+3*i,6.3f+3*j,1.5f,1.5f);
                        g.DrawLine(p,7,13,13,13);
                    }
                    else if (text.StartsWith("透明度") || text=="设置")
                    {
                        for (int i = 0; i < 3; i++)
                        {
                            float row = 4 + i * 6, x = i == 1 ? 13 : 6 + i;
                            g.DrawLine(p, 2, row, x - 2, row);
                            g.DrawLine(p, x + 2, row, 18, row);
                            g.DrawEllipse(p, x - 2, row - 2, 4, 4);
                        }
                    }
                    else if (text == "桌面布局" || text == "信息卡和搜索")
                    {
                        Box(g, p, 2, 3, 16, 14, 2);
                        g.DrawLine(p, 9, 3, 9, 17);
                        g.DrawLine(p, 9, 10, 18, 10);
                    }
                    else if (text.StartsWith("刷新"))
                    {
                        g.DrawArc(p, 3, 3, 14, 14, 195, 135);
                        g.DrawArc(p, 3, 3, 14, 14, 15, 135);
                        Lines(g, p, 12, 6.5f, 16.5f, 6.5f, 16.5f, 2);
                        Lines(g, p, 8, 13.5f, 3.5f, 13.5f, 3.5f, 18);
                    }
                    else if (text.StartsWith("任务栏") || text == "极简桌面")
                    {
                        Box(g, p, 2, 3, 16, 13, 2);
                        if (text == "极简桌面") g.DrawLine(p, 7, 18.5f, 13, 18.5f);
                        else { g.DrawLine(p, 2, 12, 18, 12); g.DrawLine(p, 8, 14, 12, 14); }
                    }
                    else if (text.StartsWith("系统窗口"))
                    {
                        Box(g, p, 2, 3, 13, 11, 2);
                        g.DrawLine(p, 2, 6.5f, 15, 6.5f);
                        Lines(g, p, 6, 17, 16, 17, 18, 15, 18, 7);
                    }
                    else if (text.StartsWith("登录"))
                    {
                        g.DrawArc(p, 3, 3, 14, 14, -57, 294);
                        g.DrawLine(p, 10, 1.7f, 10, 9);
                    }
                    else if (text.StartsWith("退出"))
                    {
                        Lines(g, p, 10, 3, 4, 3, 2.5f, 4.5f, 2.5f, 15.5f, 4, 17, 10, 17);
                        g.DrawLine(p, 8, 10, 18, 10);
                        Lines(g, p, 14, 6, 18, 10, 14, 14);
                    }
                    else if (text.StartsWith("删除"))
                    {
                        Lines(g, p, 4, 5, 5, 17, 15, 17, 16, 5);
                        g.DrawLine(p, 2, 5, 18, 5);
                        g.DrawLine(p, 8, 2, 12, 2);
                        g.DrawLine(p, 8, 8.5f, 8, 14);
                        g.DrawLine(p, 12, 8.5f, 12, 14);
                    }
                    else if (text.StartsWith("重命名"))
                    {
                        Lines(g, p, 2, 17.5f, 3, 13, 14, 2, 18, 6, 7, 17, 2, 17.5f);
                        g.DrawLine(p, 11.5f, 4.5f, 15.5f, 8.5f);
                    }
                    else if (text == "打开")
                    {
                        Lines(g, p, 8, 4, 3, 4, 3, 17, 16, 17, 16, 12);
                        Lines(g, p, 11, 2, 18, 2, 18, 9);
                        g.DrawLine(p, 18, 2, 8, 12);
                    }
                    else if (text.EndsWith(" 年") || text.EndsWith(" 月") || text.EndsWith("假期") ||
                        (text.EndsWith("日") && text.Contains("月")))
                    {
                        Box(g,p,2,4,16,14,2);
                        g.DrawLine(p,2,8,18,8);
                        g.DrawLine(p,6,2,6,5);g.DrawLine(p,14,2,14,5);
                        g.DrawLine(p,6,12,8,12);g.DrawLine(p,12,12,14,12);
                    }
                    else
                    {
                        Lines(g, p, 2, 15, 2, 4, 8, 4, 10, 6, 18, 6, 18, 15, 17, 16, 3, 16, 2, 15);
                        if (text.StartsWith("新建") || text.StartsWith("移入"))
                        {
                            g.DrawLine(p, 7, 11, 13, 11);
                            g.DrawLine(p, 10, 8, 10, 14);
                        }
                        else if (text == "移动到分组")
                        {
                            g.DrawLine(p, 6, 11, 13, 11);
                            Lines(g, p, 10.5f, 8.5f, 13, 11, 10.5f, 13.5f);
                        }
                    }
                }
            }
        }
    }
}
