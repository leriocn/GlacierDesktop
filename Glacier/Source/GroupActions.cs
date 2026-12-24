using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Glacier
{
    internal static class GroupActions
    {
        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(Point pt, uint flags);
        [DllImport("shcore.dll")]
        private static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);

        internal static float ScaleAt(Point point)
        {
            try
            {
                uint x, y;
                if (GetDpiForMonitor(MonitorFromPoint(point, 2), 0, out x, out y) == 0 && x > 0)
                    return x / 96f;
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96f;
        }

        private static IWin32Window Live(IWin32Window owner)
        {
            Control c = owner as Control;
            return c != null && (c.IsDisposed || c.Disposing || !c.IsHandleCreated) ? null : owner;
        }

        private static void Problem(IWin32Window owner, string message, Exception ex)
        {
            string detail = ex is UnauthorizedAccessException
                ? "无法保存分组设置，请检查当前账户的写入权限。" : ex.Message;
            MessageBox.Show(Live(owner), message + Environment.NewLine + detail, "应用分组",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private static void Notify(Action<string> changed, string group)
        {
            if (changed != null) changed(group);
        }

        public static void Create(IWin32Window owner, Groups data, Entry entry, Action<string> changed)
        {
            try { Edit(owner, data, null, entry, changed); }
            catch (Exception ex) { Problem(owner, "未能新建分组。", ex); }
        }

        private static void Edit(IWin32Window owner, Groups data, string old, Entry entry, Action<string> changed)
        {
            bool rename = !String.IsNullOrEmpty(old);
            string target;
            using (var dialog = new GroupEditor(Live(owner), data, old, entry, false))
            {
                if (dialog.ShowDialog(Live(owner)) != DialogResult.OK) return;
                target = dialog.Target;
            }
            if (rename)
            {
                if (old == target) return;
                data.Rename(old, target);
            }
            else
            {
                data.Create(target);
                if (entry != null)
                {
                    try { data.Move(entry, target); }
                    catch (Exception ex) { Problem(owner, "分组已创建，但未能移入应用。", ex); }
                }
            }
            Notify(changed, target);
        }

        private sealed class Popup
        {
            private readonly ContextMenuStrip root = new ContextMenuStrip();
            private readonly Control dispatcher = new Control();
            private readonly IWin32Window owner;
            private readonly Action closed;
            private Action selected;
            private bool queued, finished;
            private Font font;

            public Popup(IWin32Window owner, Action closed)
            {
                this.owner = owner;
                this.closed = closed;
            }

            private void Item(ToolStripItemCollection items, string title, Action command)
            {
                ToolStripMenuItem item = new ToolStripMenuItem(title);
                item.Click += delegate
                {
                    selected = command;
                    if (root.Visible) root.Close(ToolStripDropDownCloseReason.ItemClicked);
                    QueueFinish();
                };
                items.Add(item);
            }

            public void Show(Groups data, string name, Entry entry, Point screen, Action<string> changed)
            {
                try
                {
                    if (dispatcher.Handle == IntPtr.Zero) throw new InvalidOperationException("无法创建菜单窗口。");
                    font = new Font("Microsoft YaHei UI", 14f * ScaleAt(screen), FontStyle.Regular, GraphicsUnit.Pixel);
                    root.Font = font;
                    root.ShowImageMargin = false;
                    root.ShowCheckMargin = false;
                    root.Closed += delegate { QueueFinish(); };
                    if (entry != null)
                    {
                        Item(root.Items, "打开", delegate {
                            if (!entry.Open()) return;
                            RecentApps.Remember(entry);
                            var appCenter = owner as Library;
                            if (appCenter != null && !appCenter.IsDisposed) appCenter.Dismiss();
                        });
                        root.Items.Add(new ToolStripSeparator());
                        ToolStripMenuItem move = new ToolStripMenuItem("移动到分组");
                        root.Items.Add(move);
                        foreach (string group in data.Names)
                        {
                            string target = group;
                            bool current = String.Equals(entry.Group, target, StringComparison.OrdinalIgnoreCase);
                            string title = target.Replace("&", "&&");
                            if (current)
                                move.DropDownItems.Add(new ToolStripMenuItem(title + "  （当前）") { Checked = true, Enabled = false });
                            else
                                Item(move.DropDownItems, title, delegate { data.Move(entry, target); Notify(changed, target); });
                        }
                        move.Enabled = move.DropDownItems.Count > 0;
                        Item(root.Items, "移入新分组…", delegate { Create(owner, data, entry, changed); });
                    }
                    if (entry == null || !String.IsNullOrEmpty(name))
                    {
                        if (entry != null) root.Items.Add(new ToolStripSeparator());
                        Item(root.Items, "新建分组…", delegate { Create(owner, data, null, changed); });
                    }
                    if (!String.IsNullOrEmpty(name))
                    {
                        Item(root.Items, "重命名分组…", delegate { Edit(owner, data, name, null, changed); });
                        Item(root.Items, "删除分组…", delegate
                        {
                            using (var dialog = new GroupEditor(Live(owner), data, name, null, true))
                                if (dialog.ShowDialog(Live(owner)) != DialogResult.OK) return;
                            data.Remove(name);
                            Notify(changed, null);
                        });
                    }
                    GlassMenu.Style(root);
                    root.Show(screen);
                    if (!root.Visible) QueueFinish();
                }
                catch (Exception ex)
                {
                    try { Problem(owner, "未能打开分组菜单。", ex); }
                    finally { Finish(); }
                }
            }

            // On some WinForms versions Closed fires just before the item's Click.
            // Collect the command first, then run it on the next UI message. A modal
            // prompt always returns before the owning launcher is allowed to hide.
            private void QueueFinish()
            {
                if (queued || finished) return;
                queued = true;
                dispatcher.BeginInvoke(new MethodInvoker(Finish));
            }

            private void Finish()
            {
                if (finished) return;
                finished = true;
                try
                {
                    if (selected != null) selected();
                }
                catch (Exception ex) { Problem(owner, "未能完成此操作。", ex); }
                finally
                {
                    try
                    {
                        root.Dispose();
                        dispatcher.Dispose();
                        if (font != null) font.Dispose();
                    }
                    finally { if (closed != null) closed(); }
                }
            }
        }

        public static void Menu(IWin32Window owner, Groups data, string name, Entry entry, Point screen,
            Action<string> changed, Action closed)
        {
            new Popup(owner, closed).Show(data, name, entry, screen, changed);
        }
    }
}
