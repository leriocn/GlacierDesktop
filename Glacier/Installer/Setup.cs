using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("液态玻璃桌面安装程序")]
[assembly: AssemblyProduct("液态玻璃桌面")]
[assembly: AssemblyVersion("1.6.3.0")]
[assembly: AssemblyFileVersion("1.6.3.0")]

namespace GlacierSetup
{
    internal static class Setup
    {
        internal const string Title = "液态玻璃桌面";
        const string Id = "GlacierDesktop", Owner = "GlacierDesktop.9f79d845-073a-458a-b007-b603e62fb202";
        const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Key = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\GlacierDesktop";
        internal static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", Id);
        static readonly string Menu = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), Title);
        static readonly string App = Path.Combine(Root, "Glacier.exe");
        static readonly string Uninstaller = Path.Combine(Root, "Setup.exe");
        static readonly string LaunchLink = Path.Combine(Menu, Title + ".lnk");
        static readonly string RemoveLink = Path.Combine(Menu, "卸载" + Title + ".lnk");
        static readonly string InstallSource = Path.GetFullPath(Application.ExecutablePath);
        static readonly string QuotedApp = "\"" + App + "\"";
        static readonly string Command = "\"" + Uninstaller + "\" /uninstall";
        static readonly string[] Values = { "GlacierOwner", "DisplayName", "DisplayVersion", "DisplayIcon",
            "InstallLocation", "UninstallString", "QuietUninstallString", "NoModify", "NoRepair", "EstimatedSize",
            "GlacierAppHash", "GlacierSetupHash", "GlacierMenuCreated", "GlacierRootCreated" };

        static bool Same(string a, string b)
        {
            return String.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        static void CheckPath(string path)
        {
            FileAttributes attr;
            try { attr = File.GetAttributes(path); }
            catch (FileNotFoundException) { return; }
            catch (DirectoryNotFoundException) { return; }
            if ((attr & FileAttributes.ReparsePoint) != 0)
                throw new IOException("为保护原文件，已停止操作。此位置是链接或重定向目录。\r\n" + path);
        }

        static void CheckLocations()
        {
            CheckPath(Path.GetDirectoryName(Root));
            CheckPath(Root); CheckPath(Menu);
            foreach (string file in new[] { App, Uninstaller, LaunchLink, RemoveLink })
            {
                CheckPath(file);
                if (Directory.Exists(file)) throw new IOException("此位置已有同名文件夹。\r\n" + file);
            }
        }

        static string Digest(byte[] blob)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(blob)).Replace("-", "");
        }

        static bool Owned(RegistryKey k)
        {
            return k != null && (string)k.GetValue("GlacierOwner") == Owner &&
                Same(k.GetValue("InstallLocation") as string, Root);
        }

        static void CheckFile(string file, RegistryKey k, string hash)
        {
            if (!File.Exists(file)) return;
            if (!Owned(k) || !Same(Digest(File.ReadAllBytes(file)), k.GetValue(hash) as string))
                throw new IOException("检测到同名文件或文件已被替换。为保留原文件，已停止操作。\r\n" + file);
        }

        static object Invoke(object obj, string member, BindingFlags flags, params object[] parameters)
        {
            return obj.GetType().InvokeMember(member, flags, null, obj, parameters);
        }

        // The two shortcuts remain ordinary Windows shortcut files. Never follow an
        // unrelated shortcut on upgrade or remove a similarly named user shortcut.
        static void Shortcut(bool remove, string path, string target, string args, bool registered)
        {
            bool exists = File.Exists(path);
            if (!exists && remove) return;
            object shell = null, link = null;
            try
            {
                shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
                link = Invoke(shell, "CreateShortcut", BindingFlags.InvokeMethod, path);
                if (exists)
                {
                    if (!registered ||
                        !Same(Invoke(link, "TargetPath", BindingFlags.GetProperty) as string, target) ||
                        !Same(Invoke(link, "Arguments", BindingFlags.GetProperty) as string, args) ||
                        !Same(Invoke(link, "Description", BindingFlags.GetProperty) as string, Title + " · " + Id))
                    {
                        if (!remove) throw new IOException("开始菜单中有同名项目，已保留原快捷方式。\r\n" + path);
                        return;
                    }
                    if (remove) File.Delete(path);
                    return;
                }
                Invoke(link, "TargetPath", BindingFlags.SetProperty, target);
                Invoke(link, "Arguments", BindingFlags.SetProperty, args);
                Invoke(link, "WorkingDirectory", BindingFlags.SetProperty, Root);
                Invoke(link, "Description", BindingFlags.SetProperty, Title + " · " + Id);
                Invoke(link, "Save", BindingFlags.InvokeMethod);
            }
            finally
            {
                if (link != null) Marshal.FinalReleaseComObject(link);
                if (shell != null) Marshal.FinalReleaseComObject(shell);
            }
        }

        static void StopRunningApp()
        {
            foreach (var p in Process.GetProcessesByName("Glacier"))
            using (p)
            {
                try
                {
                    if (p.HasExited || !Same(p.MainModule.FileName, App)) continue;
                    for (int tries = 0; tries < 12 && !p.HasExited; ++tries)
                    {
                        try { using (var quit = EventWaitHandle.OpenExisting(@"Local\GlacierDesktop.Quit.v1")) quit.Set(); }
                        catch (WaitHandleCannotBeOpenedException) { }
                        if (p.WaitForExit(400)) break;
                    }
                    if (!p.HasExited) throw new IOException("请先从托盘退出液态玻璃桌面，再重试。");
                }
                catch (InvalidOperationException) { if (!p.HasExited) throw; }
                catch (System.ComponentModel.Win32Exception) { if (p.SessionId == Process.GetCurrentProcess().SessionId) throw; }
            }
        }

        internal static bool Starts()
        {
            using (var r = Registry.CurrentUser.OpenSubKey(Run))
                return r != null && Same(r.GetValue(Id) as string, QuotedApp);
        }

        static void SetLogin(bool enable)
        {
            if (!enable && !Starts()) return;
            using (var r = Registry.CurrentUser.CreateSubKey(Run))
            {
                if (r.GetValue(Id) != null && !Same(r.GetValue(Id) as string, QuotedApp))
                    throw new IOException("发现同名登录启动项，已保留原配置。");
                if (enable) r.SetValue(Id, QuotedApp, RegistryValueKind.String);
                else r.DeleteValue(Id, false);
            }
        }

        static void EmptyFolder(string path, bool created)
        {
            if (!created || !Directory.Exists(path)) return;
            CheckPath(path);
            if (!Directory.EnumerateFileSystemEntries(path).Any()) Directory.Delete(path, false);
        }

        static void DropRegistration()
        {
            bool empty;
            using (var k = Registry.CurrentUser.OpenSubKey(Key, true))
            {
                if (k == null) return;
                foreach (string name in Values) k.DeleteValue(name, false);
                empty = k.ValueCount == 0 && k.SubKeyCount == 0;
            }
            if (empty) Registry.CurrentUser.DeleteSubKey(Key, false);
        }

        static void ReplaceFile(string path, byte[] old, byte[] data)
        {
            if (old != null && old.SequenceEqual(data)) return;
            CheckPath(path);
            using (var file = new FileStream(path, old == null ? FileMode.CreateNew : FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                if (old != null)
                {
                    using (var sha = SHA256.Create())
                        if (!Same(BitConverter.ToString(sha.ComputeHash(file)).Replace("-", ""), Digest(old)))
                            throw new IOException("文件在安装期间发生了变化，已停止操作。");
                    file.Position = 0;
                }
                file.Write(data, 0, data.Length);
                file.SetLength(data.Length);
                file.Flush(true);
            }
        }

        static void Install(bool login)
        {
            CheckLocations();
            bool registered, createdMenu = !Directory.Exists(Menu), createdRoot = !Directory.Exists(Root);
            using (var previous = Registry.CurrentUser.OpenSubKey(Key))
            {
                registered = Owned(previous);
                if (!registered && previous != null) throw new IOException("已存在其他程序的同名安装记录。");
                CheckFile(App, previous, "GlacierAppHash");
                CheckFile(Uninstaller, previous, "GlacierSetupHash");
                if (registered)
                {
                    createdMenu |= (int)previous.GetValue("GlacierMenuCreated", 0) == 1;
                    createdRoot |= (int)previous.GetValue("GlacierRootCreated", 0) == 1;
                }
            }
            if (!registered && (File.Exists(LaunchLink) || File.Exists(RemoveLink)))
                throw new IOException("开始菜单中有同名项目，已保留原快捷方式。");
            byte[] app, setup = File.ReadAllBytes(InstallSource);
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Glacier.exe"))
            using (var m = new MemoryStream())
            {
                if (s == null) throw new InvalidDataException("安装包缺少桌面程序。");
                s.CopyTo(m); app = m.ToArray();
            }
            if (registered) StopRunningApp();
            byte[] oldApp = File.Exists(App) ? File.ReadAllBytes(App) : null;
            byte[] oldSetup = File.Exists(Uninstaller) ? File.ReadAllBytes(Uninstaller) : null;
            bool hadLaunch = File.Exists(LaunchLink), hadRemove = File.Exists(RemoveLink), hadLogin = Starts();
            bool wroteApp = false, wroteSetup = false, wroteLogin = false;
            try
            {
                Directory.CreateDirectory(Root);
                Directory.CreateDirectory(Menu);
                ReplaceFile(App, oldApp, app); wroteApp = true;
                ReplaceFile(Uninstaller, oldSetup, setup); wroteSetup = true;
                Shortcut(false, LaunchLink, App, "", registered);
                Shortcut(false, RemoveLink, Uninstaller, "/uninstall", registered);
                SetLogin(login); wroteLogin = true;
                using (var key = Registry.CurrentUser.CreateSubKey(Key))
                {
                    key.SetValue("GlacierOwner", Owner);
                    key.SetValue("InstallLocation", Root);
                    key.SetValue("DisplayName", Title);
                    key.SetValue("DisplayVersion", "1.6.3");
                    key.SetValue("DisplayIcon", "\"" + App + "\",0");
                    key.SetValue("UninstallString", Command);
                    key.SetValue("QuietUninstallString", Command + " /quiet");
                    key.SetValue("NoModify", 1); key.SetValue("NoRepair", 1);
                    key.SetValue("EstimatedSize", (app.Length + setup.Length + 1023) / 1024);
                    key.SetValue("GlacierAppHash", Digest(app)); key.SetValue("GlacierSetupHash", Digest(setup));
                    key.SetValue("GlacierMenuCreated", createdMenu ? 1 : 0);
                    key.SetValue("GlacierRootCreated", createdRoot ? 1 : 0);
                }
            }
            catch
            {
                if (wroteLogin) SetLogin(hadLogin);
                if (!hadLaunch) Shortcut(true, LaunchLink, App, "", true);
                if (!hadRemove) Shortcut(true, RemoveLink, Uninstaller, "/uninstall", true);
                if (wroteApp) { if (oldApp == null) File.Delete(App); else ReplaceFile(App, app, oldApp); }
                if (wroteSetup) { if (oldSetup == null) File.Delete(Uninstaller); else ReplaceFile(Uninstaller, setup, oldSetup); }
                if (!registered) { DropRegistration(); EmptyFolder(Menu, createdMenu); EmptyFolder(Root, createdRoot); }
                throw;
            }
            Process.Start(new ProcessStartInfo(App) { WorkingDirectory = Root, UseShellExecute = false });
        }

        // When launched through Windows Settings our own executable is still mapped.
        // The fixed built-in PowerShell command waits for this process, checks the
        // precise original file again and never uses wildcards or recursive deletion.
        const string FinishRemoval = @"
$ErrorActionPreference='Stop'
try {
 $me = [Diagnostics.Process]::GetProcessById([int]$env:GLACIER_REMOVE_PID)
 if (-not $me.WaitForExit(20000)) {exit 1}
} catch [System.ArgumentException] {}
[Threading.Thread]::Sleep(300)
$root = [IO.Path]::Combine([Environment]::GetFolderPath('LocalApplicationData'),'Programs','GlacierDesktop')
$file = [IO.Path]::Combine($root,'Setup.exe')
if (Test-Path -LiteralPath 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\GlacierDesktop'){exit 0}
foreach ($p in @((Split-Path -Parent $root),$root,$file)) {
 if ((Get-Item -LiteralPath $p -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) {exit 1}
}
$sha=[Security.Cryptography.SHA256]::Create()
$digest=[BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes($file))).Replace('-','')
$sha.Dispose()
if ($digest -ne $env:GLACIER_REMOVE_HASH){exit 1}
for($i=0;$i -lt 12;$i++){
 try { [IO.File]::Delete($file);break } catch { [Threading.Thread]::Sleep(250) }
}
if ($env:GLACIER_REMOVE_EMPTY -eq '1' -and [IO.Directory]::GetFileSystemEntries($root).Length -eq 0) {
 [IO.Directory]::Delete($root,$false)
}";

        static void Uninstall()
        {
            bool menuCreated, rootCreated; string setupHash;
            using (var k = Registry.CurrentUser.OpenSubKey(Key))
            {
                if (k == null) return;
                if (!Owned(k)) throw new IOException("无法核对安装信息，已停止卸载。");
                CheckLocations();
                CheckFile(App, k, "GlacierAppHash"); CheckFile(Uninstaller, k, "GlacierSetupHash");
                setupHash = (string)k.GetValue("GlacierSetupHash");
                menuCreated = (int)k.GetValue("GlacierMenuCreated", 0) == 1;
                rootCreated = (int)k.GetValue("GlacierRootCreated", 0) == 1;
            }
            StopRunningApp();
            SetLogin(false);
            Shortcut(true, LaunchLink, App, "", true);
            Shortcut(true, RemoveLink, Uninstaller, "/uninstall", true);
            EmptyFolder(Menu, menuCreated);
            if (File.Exists(App)) File.Delete(App);
            if (Same(InstallSource, Uninstaller))
            {
                string ps = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
                var last = new ProcessStartInfo(ps, "-NoProfile -NonInteractive -Command \"" + FinishRemoval + "\"") {
                    WorkingDirectory = Environment.SystemDirectory, UseShellExecute = false,
                    CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden };
                last.EnvironmentVariables["GLACIER_REMOVE_PID"] = Process.GetCurrentProcess().Id.ToString(CultureInfo.InvariantCulture);
                last.EnvironmentVariables["GLACIER_REMOVE_HASH"] = setupHash;
                last.EnvironmentVariables["GLACIER_REMOVE_EMPTY"] = rootCreated ? "1" : "0";
                using (Process.Start(last)) { }
            }
            else
            {
                if (File.Exists(Uninstaller)) File.Delete(Uninstaller);
                EmptyFolder(Root, rootCreated);
            }
            const string preferences = @"Software\GlacierDesktop";
            bool empty = false;
            using (var settings = Registry.CurrentUser.OpenSubKey(preferences, true))
            {
                if (settings != null)
                {
                    settings.DeleteValue("GroupsV1", false);
                    settings.DeleteValue("RecentAppsV1", false);
                    settings.DeleteValue("DesktopMode", false);
                    settings.DeleteValue("TransparencyV1", false);
                    settings.DeleteValue("MaterialV2", false);
                    empty = settings.ValueCount == 0 && settings.SubKeyCount == 0;
                }
            }
            if (empty) Registry.CurrentUser.DeleteSubKey(preferences, false);
            DropRegistration();
        }

        internal static void Perform(bool remove, bool login)
        {
            if (remove) Uninstall(); else Install(login);
        }

        [STAThread]
        static int Main(string[] args)
        {
            bool remove = args.Any(a => Same(a, "/uninstall"));
            bool quiet = args.Any(a => Same(a, "/quiet") || Same(a, "/install"));
            try
            {
                bool created;
                using (var mutex = new Mutex(true, @"Local\GlacierDesktop.Setup.v1", out created))
                {
                    if (!created) throw new IOException("另一个安装或卸载操作正在进行。");
                    if (quiet) { Perform(remove, !remove && Starts()); return 0; }
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    using (var window = new Wizard(remove)) return window.ShowDialog() == DialogResult.OK ? 0 : 2;
                }
            }
            catch (Exception ex)
            {
                if (!quiet) MessageBox.Show(ex.Message, Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }
    }

    internal sealed class Wizard : Form
    {
        readonly float scale;
        readonly bool remove;
        readonly StartSwitch login;
        readonly Command apply, cancel, close;
        readonly Font body;
        readonly Icon mark;
        Bitmap glass;
        bool busy;

        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point point, uint flags);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor, int mode, out uint x, out uint y);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        static extern uint PrivateExtractIconsW(string path, int index, int width, int height, out IntPtr icon, out uint id, uint count, uint flags);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr handle);

        int P(float n) { return (int)Math.Round(n * scale); }
        Rectangle Box(float x, float y, float w, float h) { return new Rectangle(P(x), P(y), P(w), P(h)); }
        Font Face(float size, bool bold) { return new Font("Microsoft YaHei UI", size * scale, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel); }
        static GraphicsPath Round(Rectangle r, int radius)
        {
            int d = Math.Max(1, Math.Min(Math.Min(r.Width, r.Height), radius * 2));
            var path = new GraphicsPath();
            path.AddArc(r.Left, r.Top, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        Icon ReadMark()
        {
            IntPtr h = IntPtr.Zero;
            try
            {
                uint id;
                int size = Math.Min(256, P(60));
                if (PrivateExtractIconsW(Application.ExecutablePath, 0, size, size, out h, out id, 1, 0) == 1 && h != IntPtr.Zero)
                    using (var icon = System.Drawing.Icon.FromHandle(h)) return (Icon)icon.Clone();
            }
            catch (EntryPointNotFoundException) { }
            finally { if (h != IntPtr.Zero) DestroyIcon(h); }
            return System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        }

        internal Wizard(bool uninstall)
        {
            remove = uninstall;
            Text = remove ? "卸载" + Setup.Title : Setup.Title;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            MaximizeBox = MinimizeBox = false;
            BackColor = Color.FromArgb(18, 37, 57);
            ForeColor = Color.White;
            DoubleBuffered = true;
            Point cursor = Cursor.Position;
            var screen = Screen.FromPoint(cursor);
            Rectangle work = screen.WorkingArea;
            uint dx, dy;
            float dpi = GetDpiForMonitor(MonitorFromPoint(cursor, 2), 0, out dx, out dy) == 0 && dx > 0 ? dx / 96f : 1;
            scale = Math.Min(dpi, Math.Min(work.Width / 520f, work.Height / 364f));
            body = Face(14, false);
            Font = body;
            ClientSize = new Size(P(488), P(remove ? 254 : 324));
            Location = new Point(work.X + (work.Width - Width) / 2, work.Y + (work.Height - Height) / 2);
            Load += delegate { Glacier.WindowEdges.Round(this, P(9)); };
            mark = ReadMark();
            if (mark != null) Icon = mark;
            MakeGlass(screen);

            login = new StartSwitch(this) {
                Text = "登录时启动", Checked = !remove && Setup.Starts(), Visible = !remove,
                TabIndex = 0, Bounds = Box(26, 177, 436, 56)
            };
            int row = remove ? 189 : 259;
            apply = new Command(this, remove ? "卸载" : "安装并启动", true, false) {
                TabIndex = 1, Bounds = Box(330, row, 132, 40)
            };
            cancel = new Command(this, "取消", false, false) {
                TabIndex = 2, DialogResult = DialogResult.Cancel, Bounds = Box(220, row, 98, 40)
            };
            close = new Command(this, "关闭", false, true) {
                TabIndex = 3, DialogResult = DialogResult.Cancel, Bounds = Box(439, 15, 33, 33)
            };
            Controls.AddRange(new Control[] { login, cancel, apply, close });
            AcceptButton = remove ? cancel : apply;
            CancelButton = cancel;
            Shown += delegate { if (remove) cancel.Focus(); else apply.Focus(); };
            apply.Click += delegate {
                if (busy) return;
                busy = true;
                apply.Enabled = cancel.Enabled = login.Enabled = close.Enabled = false;
                UseWaitCursor = true; Refresh();
                try { Setup.Perform(remove, login.Checked); DialogResult = DialogResult.OK; }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }
                finally
                {
                    UseWaitCursor = false;
                    apply.Enabled = cancel.Enabled = login.Enabled = close.Enabled = true;
                    busy = false;
                }
            };
        }

        // The installer samples the local wallpaper only. A blue-grey gradient
        // keeps the same visual treatment on systems with a solid background.
        void MakeGlass(Screen screen)
        {
            Rectangle rect = ClientRectangle;
            using (var sample = new Bitmap(rect.Width, rect.Height))
            {
                using (var g = Graphics.FromImage(sample))
                using (var baseTone = new LinearGradientBrush(rect, Color.FromArgb(53, 143, 185), Color.FromArgb(31, 52, 108), 38f))
                {
                    g.FillRectangle(baseTone, rect);
                    try
                    {
                        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                                                @"Microsoft\Windows\Themes\TranscodedWallpaper");
                        using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                        using (var paper = Image.FromStream(stream))
                        {
                            Rectangle display = screen.Bounds;
                            float fill = Math.Max(display.Width / (float)paper.Width, display.Height / (float)paper.Height);
                            float x = display.Left - Left + (display.Width - paper.Width * fill) / 2;
                            float y = display.Top - Top + (display.Height - paper.Height * fill) / 2;
                            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                            g.DrawImage(paper, new RectangleF(x, y, fill * paper.Width, fill * paper.Height));
                        }
                    }
                    catch (Exception ex) { Trace.WriteLine(ex.Message); }
                }
                Bitmap next = Glacier.Lens.Make(sample, rect, 0, false, true);
                using (var g = Graphics.FromImage(next))
                using (var shade = new LinearGradientBrush(rect, Color.FromArgb(97, 16, 56, 92), Color.FromArgb(211, 9, 22, 44), 63f))
                {
                    g.FillRectangle(shade, rect);
                }
                if (glass != null) glass.Dispose();
                glass = next;
            }
        }

        // Native caption hit testing allows the user to drag the header without
        // adding a second title bar. The close control owns its own click area.
        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == 0x84 && m.Result == (IntPtr)1 && !busy && close != null)
            {
                Point p = PointToClient(Cursor.Position);
                if (p.Y < P(96) && !close.Bounds.Contains(p)) m.Result = (IntPtr)2;
            }
        }

        protected override void OnResizeEnd(EventArgs e)
        {
            base.OnResizeEnd(e);
            if (glass != null && !busy)
            {
                MakeGlass(Screen.FromControl(this));
                Invalidate(true);
            }
        }

        void Write(Graphics g, string text, Rectangle r, float size, bool bold, Color ink, bool center = false)
        {
            using (var f = Face(size, bold))
            using (var brush = new SolidBrush(ink))
            using (var format = new StringFormat {
                Alignment = center ? StringAlignment.Center : StringAlignment.Near,
                LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap,
                Trimming = StringTrimming.EllipsisCharacter })
                g.DrawString(text, f, brush, r, format);
        }

        void Ground(Graphics g, int x, int y)
        {
            g.Clear(BackColor);
            if (glass != null) g.DrawImageUnscaled(glass, -x, -y);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        }

        void Pane(Graphics g, Rectangle r, int radius, Color top, Color bottom, bool focus)
        {
            using (var path = Round(r, radius))
            using (var fill = new LinearGradientBrush(r, top, bottom, 90f))
            using (var bevel = new LinearGradientBrush(r, Color.FromArgb(focus ? 248 : 123, Color.White),
                       Color.FromArgb(focus ? 192 : 38, 208, 231, 255), 81f))
            using (var edge = new Pen(bevel, Math.Max(1f, scale * (focus ? 1.35f : .85f))))
            {
                g.FillPath(fill, path);
                g.DrawPath(edge, path);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ground(g, 0, 0);
            if (mark != null) g.DrawIcon(mark, Box(24, 24, 60, 60));
            Write(g, Text, Box(96, 22, 337, 36), 22, true, Color.White);
            Write(g, remove ? "当前账户  ·  Windows 11 x64" : "Windows 11 x64  ·  无需管理员权限",
                Box(97, 57, 336, 26), 13, false, Color.FromArgb(207, 229, 247));
            using (var line = new Pen(Color.FromArgb(57, Color.White), Math.Max(1f, scale * .7f)))
                g.DrawLine(line, P(26), P(101), P(462), P(101));
            Write(g, remove ? "卸载会清除当前账户的分组、桌面布局和透明度设置。" : "仅为当前账户安装，保留桌面文件和快捷方式。",
                Box(25, 113, 438, 27), 14, false, Color.White);
            Write(g, remove ? "原有桌面文件、快捷方式和其他应用都会保留。" : "可在系统托盘退出，或在 Windows 设置中卸载。",
                Box(25, 141, 438, 25), 13, false, Color.FromArgb(211, 230, 247));
        }

        sealed class Command : Button
        {
            readonly Wizard host;
            readonly bool primary, cross;
            bool down, hot;
            public Command(Wizard owner, string text, bool accent, bool x)
            {
                host = owner; primary = accent; cross = x;
                Text = AccessibleName = text;
                Cursor = Cursors.Hand;
                FlatStyle = FlatStyle.Flat;
                FlatAppearance.BorderSize = 0;
                SetStyle(ControlStyles.Opaque | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                         ControlStyles.OptimizedDoubleBuffer, true);
            }
            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hot = true; Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hot = false; Invalidate(); }
            protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); down = e.Button == MouseButtons.Left; Invalidate(); }
            protected override void OnMouseUp(MouseEventArgs e) { down = false; base.OnMouseUp(e); Invalidate(); }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                host.Ground(g, Left, Top);
                var r = Rectangle.Inflate(ClientRectangle, -2, -2);
                bool focus = Focused && ShowFocusCues;
                bool hovered = Enabled && hot;
                bool pressed = hovered && down;
                if (cross)
                {
                    if (hovered || focus)
                        host.Pane(g, r, host.P(8), Color.FromArgb(pressed ? 34 : 60, Color.White), Color.FromArgb(24, Color.White), focus);
                    int inset = host.P(11);
                    using (var pen = new Pen(Color.FromArgb(223, Color.White), host.scale * 1.6f) {
                        StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        g.DrawLine(pen, inset, inset, Width - inset, Height - inset);
                        g.DrawLine(pen, Width - inset, inset, inset, Height - inset);
                    }
                    return;
                }
                Color a = primary ? (host.remove ? Color.FromArgb(241, 102, 108) : Color.FromArgb(39, 157, 249)) : Color.FromArgb(45, Color.White);
                Color b = primary ? (host.remove ? Color.FromArgb(185, 50, 64) : Color.FromArgb(15, 96, 222)) : Color.FromArgb(22, Color.White);
                host.Pane(g, r, host.P(9), a, b, focus);
                if (hovered || !Enabled)
                {
                    using (var path = Round(r, host.P(9)))
                    using (var overlay = new SolidBrush(!Enabled ? Color.FromArgb(78, 18, 36, 57) :
                            pressed ? Color.FromArgb(41, Color.Black) : Color.FromArgb(29, Color.White)))
                        g.FillPath(overlay, path);
                }
                host.Write(g, !Enabled && primary ? (host.remove ? "正在卸载…" : "正在安装…") : Text,
                    ClientRectangle, 14, primary, Color.White, true);
            }
        }

        sealed class StartSwitch : CheckBox
        {
            readonly Wizard host;
            public StartSwitch(Wizard owner)
            {
                host = owner;
                Cursor = Cursors.Hand;
                AutoSize = false;
                FlatStyle = FlatStyle.Flat;
                SetStyle(ControlStyles.Opaque | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                         ControlStyles.OptimizedDoubleBuffer, true);
            }
            protected override void OnCheckedChanged(EventArgs e) { base.OnCheckedChanged(e); Invalidate(); }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                host.Ground(g, Left, Top);
                bool hot = Enabled && ClientRectangle.Contains(PointToClient(MousePosition));
                host.Pane(g, Rectangle.Inflate(ClientRectangle, -2, -2), host.P(10),
                    Color.FromArgb(hot ? 42 : 30, Color.White), Color.FromArgb(12, Color.White), Focused && ShowFocusCues);
                host.Write(g, Text, host.Box(15, 0, 295, 56), 14, false, Color.White);
                Rectangle r = host.Box(374, 16, 44, 24);
                host.Pane(g, r, r.Height / 2, Checked ? Color.FromArgb(35, 167, 255) : Color.FromArgb(80, 255, 255, 255),
                    Checked ? Color.FromArgb(13, 105, 230) : Color.FromArgb(51, 255, 255, 255), false);
                int d = host.P(18), pad = (r.Height - d) / 2;
                int x = Checked ? r.Right - d - pad : r.Left + pad;
                using (var shadow = new SolidBrush(Color.FromArgb(43, 9, 22, 41)))
                    g.FillEllipse(shadow, x, r.Top + pad + host.P(1), d, d);
                g.FillEllipse(Brushes.White, x, r.Top + pad, d, d);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (glass != null) glass.Dispose();
                if (mark != null) mark.Dispose();
                if (body != null) body.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
