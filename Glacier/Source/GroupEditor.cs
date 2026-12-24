using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Glacier
{
    internal sealed class GroupEditor : Form
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        static extern IntPtr SendMessageW(IntPtr h, int message, IntPtr wParam, string value);

        readonly float scale;
        readonly Bitmap glass;
        readonly string previous, detail;
        readonly string[] names;
        readonly bool removal;
        readonly TextBox field;
        readonly Rectangle slot;
        readonly Font entryFont;
        readonly ActionButton cancel, accept;
        string error;
        public string Target { get; private set; }
        int D(float v) { return (int)Math.Round(scale * v); }
        Rectangle R(float x, float y, float w, float h) { return new Rectangle(D(x), D(y), D(w), D(h)); }
        Font Face(float size, bool bold) { return new Font("Microsoft YaHei UI", size * scale, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel); }

        public GroupEditor(IWin32Window owner, Groups data, string old, Entry entry, bool deleting)
        {
            previous = old;
            names = data.Names.ToArray();
            removal = deleting;
            bool rename = !String.IsNullOrEmpty(old);
            Form parent = owner as Form;
            Point center = Cursor.Position;
            if (parent != null) center = new Point(parent.Left + parent.Width / 2, parent.Top + parent.Height / 2);
            Screen screen = Screen.FromPoint(center);
            var area = screen.WorkingArea;
            if (parent == null) center = new Point(area.Left + area.Width / 2, area.Top + area.Height / 2);
            scale = Math.Min(GroupActions.ScaleAt(center), Math.Min(area.Width / 440f, area.Height / 265f));
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            DoubleBuffered = true;
            BackColor = Color.FromArgb(18, 37, 57);
            Text = deleting ? "删除分组" : rename ? "重命名分组" : "新建分组";
            detail = deleting ? "应用和原始文件都会保留" : entry != null ? "将移入「" + AppNames.Title(entry) + "」" :
                     rename ? "仅更改分组名称" : "将相关应用和文件放在一起";
            ClientSize = new Size(D(416), D(deleting ? 211 : 233));
            Location = new Point(Math.Max(area.Left, Math.Min(area.Right - Width, center.X - Width / 2)),
                                 Math.Max(area.Top, Math.Min(area.Bottom - Height, center.Y - Height / 2)));
            Load += delegate { WindowEdges.Round(this, D(9)); };
            var src = Bounds;
            src.Offset(-screen.Bounds.X, -screen.Bounds.Y);
            using (var paper = Shell.Wall(screen)) glass = Lens.Make(paper, src, 0, false, true);
            using (var g = Graphics.FromImage(glass))
            using (var shade = new LinearGradientBrush(ClientRectangle, Color.FromArgb(117, 13, 53, 87), Color.FromArgb(205, 8, 21, 42), 62f))
                g.FillRectangle(shade, ClientRectangle);

            slot = R(25, 89, 366, 43);
            if (!deleting)
            {
                entryFont = Face(15, false);
                field = new TextBox { Font = entryFont, BorderStyle = BorderStyle.None, BackColor = Color.FromArgb(243, 249, 255),
                    ForeColor = Color.FromArgb(20, 41, 63), Text = old ?? "", MaxLength = 32, AccessibleName = "分组名称", TabIndex = 0 };
                field.SetBounds(slot.X + D(13), slot.Y + (slot.Height - field.PreferredHeight) / 2, slot.Width - D(75), field.PreferredHeight);
                field.HandleCreated += delegate { SendMessageW(field.Handle, 0x1501, (IntPtr)1, "输入分组名称"); };
                field.TextChanged += delegate { error = null; Invalidate(); };
                field.GotFocus += delegate { Invalidate(); };
                field.LostFocus += delegate { Invalidate(); };
                Controls.Add(field);
            }
            int y = deleting ? 151 : 173;
            cancel = new ActionButton(this, "取消", false) { Bounds = R(174, y, 92, 36), TabIndex = 2, DialogResult = DialogResult.Cancel };
            accept = new ActionButton(this, deleting ? "删除分组" : rename ? "保存" : entry == null ? "创建" : "创建并移入", true)
                { Bounds = R(277, y, 114, 36), TabIndex = 1 };
            Controls.AddRange(new Control[] { cancel, accept });
            accept.Click += delegate { Submit(); };
            CancelButton = cancel;
            AcceptButton = deleting ? cancel : accept;
            Shown += delegate { if (deleting) cancel.Focus(); else { field.Focus(); field.SelectAll(); } };
        }

        void Submit()
        {
            if (removal) { DialogResult = DialogResult.OK; return; }
            string name = field.Text.Trim();
            if (name.Length == 0) error = "请填写分组名称";
            else if (name.Any(Char.IsControl)) error = "请去掉换行和控制字符";
            else if (names.Any(n => !String.Equals(n, previous, StringComparison.OrdinalIgnoreCase) &&
                                    String.Equals(n, name, StringComparison.OrdinalIgnoreCase))) error = "已有同名分组，请换个名称";
            else { Target = name; DialogResult = DialogResult.OK; return; }
            field.Focus();
            field.SelectAll();
            Invalidate();
        }

        void Write(Graphics g, string value, Rectangle r, float size, bool bold, Color color, bool center = false)
        {
            using (var f = Face(size, bold))
            using (var b = new SolidBrush(color))
            using (var fmt = new StringFormat { Alignment = center ? StringAlignment.Center : StringAlignment.Near,
                LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                g.DrawString(value, f, b, r, fmt);
        }

        void Folder(Graphics g)
        {
            var state = g.Save();
            g.TranslateTransform(D(25), D(27));
            g.ScaleTransform(scale, scale);
            using (var tab = Board.Round(new Rectangle(2, 3, 21, 15), 4))
            using (var back = Board.Round(new Rectangle(2, 8, 43, 31), 5))
            using (var tint = new SolidBrush(Color.FromArgb(90, 190, 255)))
            using (var sheet = Board.Round(new Rectangle(5, 11, 37, 20), 3))
            using (var face = Board.Round(new Rectangle(0, 14, 47, 26), 5))
            using (var front = new LinearGradientBrush(new Point(5, 12), new Point(10, 41), Color.FromArgb(112, 224, 255), Color.FromArgb(30, 117, 242)))
            using (var shine = new Pen(Color.FromArgb(126, 227, 250, 255), .9f))
            using (var sign = new Pen(Color.White, 2.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.FillPath(tint, tab); g.FillPath(tint, back);
                g.FillPath(Brushes.WhiteSmoke, sheet); g.FillPath(front, face); g.DrawPath(shine, face);
                if (removal || String.IsNullOrEmpty(previous))
                {
                    g.DrawLine(sign, 18, 27, 29, 27);
                    if (!removal) g.DrawLine(sign, 23.5f, 21.5f, 23.5f, 32.5f);
                }
            }
            g.Restore(state);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.DrawImageUnscaled(glass, 0, 0);
            Folder(g);
            Write(g, Text, R(86, 19, 305, 32), 19, true, Color.White);
            Write(g, detail, R(86, 49, 305, 23), 13, false, Color.FromArgb(222, 236, 251));
            if (removal)
            {
                Write(g, "确定删除「" + previous + "」吗？", R(24, 88, 370, 34), 15, true, Color.White);
                return;
            }
            using (var r = Board.Round(slot, D(9)))
            using (var b = new SolidBrush(field.BackColor))
            using (var p = new Pen(error != null ? Color.LightSalmon : field.Focused ? Color.FromArgb(86, 187, 255) :
                                 Color.FromArgb(90, Color.White), Math.Max(1f, scale * 1.5f)))
            {
                g.FillPath(b, r); g.DrawPath(p, r);
            }
            Write(g, field.Text.Length + " / 32", R(334, 89, 52, 43), 11.5f, false, Color.FromArgb(82, 105, 129), true);
            if (error != null) Write(g, error, R(25, 135, 366, 28), 12.5f, false, Color.FromArgb(255, 192, 173));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (field != null && slot.Contains(e.Location)) field.Focus();
        }

        sealed class ActionButton : Button
        {
            readonly GroupEditor host;
            readonly bool primary;
            public ActionButton(GroupEditor owner, string text, bool main)
            {
                host = owner; primary = main; Text = text;
                Cursor = Cursors.Hand;
                FlatStyle = FlatStyle.Flat;
                FlatAppearance.BorderSize = 0;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque | ControlStyles.OptimizedDoubleBuffer, true);
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.Clear(host.BackColor);
                g.DrawImageUnscaled(host.glass, -Left, -Top);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                var r = Rectangle.Inflate(ClientRectangle, -1, -1);
                bool hot = ClientRectangle.Contains(PointToClient(MousePosition));
                Color a = primary ? host.removal ? Color.FromArgb(233, 92, 95) : Color.FromArgb(34, 152, 251) : Color.FromArgb(42, Color.White);
                Color b = primary ? host.removal ? Color.FromArgb(193, 52, 63) : Color.FromArgb(13, 100, 233) : Color.FromArgb(26, Color.White);
                using (var path = Board.Round(r, host.D(9)))
                using (var fill = new LinearGradientBrush(r, a, b, 90f))
                using (var hover = new SolidBrush(Color.FromArgb(30, Color.White)))
                using (var edge = new Pen(Color.FromArgb(Focused ? 225 : 62, Color.White), Math.Max(1f, host.scale * .8f)))
                {
                    g.FillPath(fill, path);
                    if (hot) g.FillPath(hover, path);
                    g.DrawPath(edge, path);
                }
                host.Write(g, Text, ClientRectangle, 14, primary, Color.White, true);
            }
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (glass != null) glass.Dispose();
                if (entryFont != null) entryFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
