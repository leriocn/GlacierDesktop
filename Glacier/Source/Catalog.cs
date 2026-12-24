using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Glacier
{
    // Entries contain no live COM references. A Shell namespace PIDL is copied
    // into managed memory so the original STA can finish enumerating promptly.
    public sealed class Entry
    {
        public string Name, Path, Group;
        public bool IsApp;
        internal byte[] ItemId;

        public Bitmap LoadIcon(int size)
        {
            return Catalog.IconFor(this, Math.Max(16, Math.Min(512, size)));
        }

        internal bool IsUninstaller
        {
            get
            {
                if (!IsApp) return false;
                string name = Name ?? "", path = Path ?? "";
                return Group == "卸载工具" || name.IndexOf("卸载", StringComparison.Ordinal) >= 0 ||
                    name.IndexOf("Uninstall", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    path.IndexOf(@"\uninstall", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    path.IndexOf(@"\unins000.exe", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    path.IndexOf(@"\uninst.exe", StringComparison.OrdinalIgnoreCase) >= 0;
            }
        }

        public bool Open()
        {
            if (ItemId == null && String.IsNullOrWhiteSpace(Path)) return false;
            try
            {
                if (IsUninstaller &&
                    MessageBox.Show("确定打开“" + Name + "”卸载程序吗？", "应用程序",
                        MessageBoxButtons.OKCancel, MessageBoxIcon.Question,
                        MessageBoxDefaultButton.Button2) != DialogResult.OK) return false;
                // Let Windows resolve shortcuts, packaged apps and their verbs.
                // No command interpreter or command-line concatenation is used.
                if (ItemId != null) Catalog.OpenShellItem(ItemId);
                else
                {
                    // A successful Shell handoff to an existing app need not
                    // create a new process. Dispose only the optional handle.
                    Process launched = Process.Start(new ProcessStartInfo(Path) { UseShellExecute = true });
                    if (launched != null) launched.Dispose();
                }
                return true;
            }
            catch (Win32Exception ex)
            {
                if (ex.NativeErrorCode != 1223) Report(ex);
            }
            catch (Exception ex) { Report(ex); }
            return false;
        }

        private void Report(Exception ex)
        {
            MessageBox.Show("无法打开“" + Name + "”。\r\n" + ex.Message,
                "打开项目", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    public static class Catalog
    {
        private static bool Has(string name, params string[] words)
        {
            foreach (string w in words)
                if (name.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        private static string Category(string name)
        {
            if (Has(name, "开发者", "开发工具", "antigravity", "docker", "finalshell",
                    "idf_", "icpviewer", "harness", "postman", "qoder", "visual studio",
                    "dbeaver", "git ", "tortoisegit", "node.js", "anaconda", "python",
                    "powershell", "wsl", "ssh", "putty", "终端", "命令提示符", "cmd.exe",
                    "ilspy", "sql", "pgadmin", "intellij", "pycharm", "webstorm", "cursor",
                    "android studio", "sublime text", "vscode", "jetbrains", "codeblocks"))
                return "开发工具";
            if (Has(name, "网盘", "云盘", "浏览器", "百度云", "夸克", "chrome", "firefox",
                    "microsoft edge", "clash verge", "localsend", "onedrive", "dropbox",
                    "opera gx", "brave", "vivaldi", "google drive", "icloud", "迅雷",
                    "nightly private", "syncthing", "坚果云", "阿里云")) return "浏览与云盘";
            if (name.Equals("QQ", StringComparison.OrdinalIgnoreCase) ||
                Has(name, "微信", "飞书", "钉钉", "腾讯会议", "邮箱", "邮件", "远程",
                    "办公套件", "远控", "手机连接", "telegram", "wechat", "weixin",
                    "teams", "dingtalk", "outlook", "zoom", "skype", "discord",
                    "mail", "slack", "whatsapp", "wecom", "lark", "pcsuite"))
                return "沟通协作";
            return "效率工具";
        }

        private static int CompareNames(Entry a, Entry b)
        {
            int n = StringComparer.CurrentCultureIgnoreCase.Compare(a.Name, b.Name);
            return n != 0 ? n : StringComparer.OrdinalIgnoreCase.Compare(a.Path, b.Path);
        }

        public static List<Entry> Desktop()
        {
            var result = new List<Entry>();
            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var known in new[] { Environment.SpecialFolder.DesktopDirectory,
                                          Environment.SpecialFolder.CommonDesktopDirectory })
            {
                string dir = Environment.GetFolderPath(known);
                if (String.IsNullOrEmpty(dir)) continue;
                string[] files;
                try { files = Directory.GetFileSystemEntries(dir); }
                catch (IOException) { continue; }
                catch (UnauthorizedAccessException) { continue; }
                foreach (string file in files)
                {
                    FileAttributes attrs;
                    try { attrs = File.GetAttributes(file); }
                    catch (IOException) { continue; }
                    catch (UnauthorizedAccessException) { continue; }
                    if ((attrs & FileAttributes.Hidden) != 0 || !paths.Add(file)) continue;
                    string ext = Path.GetExtension(file).ToLowerInvariant();
                    bool app = (attrs & FileAttributes.Directory) == 0 &&
                        (ext == ".lnk" || ext == ".url" || ext == ".exe" ||
                         ext == ".appref-ms" || ext == ".appcontent-ms");
                    string name = app ? Path.GetFileNameWithoutExtension(file) : Path.GetFileName(file);
                    result.Add(new Entry {
                        Name = name, Path = file, IsApp = app, Group = app ? Category(name) : "桌面文件" });
                }
            }
            result.Add(RecycleBin());
            result.Sort(CompareNames);
            return result;
        }

        // A virtual desktop item has no file path. Resolve its absolute PIDL
        // directly, without enumerating, opening or changing the bin contents.
        private static Entry RecycleBin()
        {
            var item = new Entry { Name = "回收站", Path = "shell:RecycleBinFolder",
                Group = "桌面文件", IsApp = false };
            Guid folder = new Guid("B7534046-3ECB-4C18-BE4E-64CD4CB7D6AC");
            IntPtr id = IntPtr.Zero, label = IntPtr.Zero;
            try
            {
                if (SHGetKnownFolderIDList(ref folder, 0, IntPtr.Zero, out id) >= 0 && id != IntPtr.Zero)
                {
                    item.ItemId = CopyId(id);
                    if (SHGetNameFromIDList(id, 0, out label) >= 0 && label != IntPtr.Zero)
                    {
                        string name = Marshal.PtrToStringUni(label);
                        if (!String.IsNullOrWhiteSpace(name)) item.Name = name;
                    }
                }
            }
            catch (Exception ex) { Trace.WriteLine(ex.Message); }
            finally
            {
                if (label != IntPtr.Zero) Marshal.FreeCoTaskMem(label);
                if (id != IntPtr.Zero) Marshal.FreeCoTaskMem(id);
            }
            return item;
        }

        private static object Call(object com, string member, params object[] args)
        {
            return com.GetType().InvokeMember(member,
                BindingFlags.GetProperty | BindingFlags.InvokeMethod | BindingFlags.OptionalParamBinding,
                null, com, args);
        }

        private static void Release(object com)
        {
            if (com != null && Marshal.IsComObject(com)) Marshal.ReleaseComObject(com);
        }

        private static byte[] CopyId(object item)
        {
            IntPtr ptr = IntPtr.Zero;
            try
            {
                if (SHGetIDListFromObject(item, out ptr) < 0 || ptr == IntPtr.Zero) return null;
                return CopyId(ptr);
            }
            finally { if (ptr != IntPtr.Zero) Marshal.FreeCoTaskMem(ptr); }
        }

        private static byte[] CopyId(IntPtr ptr)
        {
            int length = ILGetSize(ptr);
            if (length < 3 || length > 1048576) return null;
            byte[] id = new byte[length];
            Marshal.Copy(ptr, id, 0, length);
            return id;
        }

        public static List<Entry> AllApps()
        {
            var result = new List<Entry>();
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            object shell = null, folder = null, items = null;
            try
            {
                shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application", true));
                folder = Call(shell, "NameSpace", "shell:AppsFolder");
                items = Call(folder, "Items");
                int count = Convert.ToInt32(Call(items, "Count"));
                for (int i = 0; i < count; i++)
                {
                    object item = null;
                    try
                    {
                        item = Call(items, "Item", i);
                        string id = Convert.ToString(Call(item, "Path"));
                        string name = Convert.ToString(Call(item, "Name"));
                        if (id.StartsWith("windows.immersivecontrolpanel_", StringComparison.OrdinalIgnoreCase))
                            name = "Windows 设置";
                        if (String.IsNullOrWhiteSpace(id) || String.IsNullOrWhiteSpace(name) ||
                            !ids.Add(id)) continue;
                        byte[] pidl = null;
                        try { pidl = CopyId(item); } catch (COMException) { }
                        result.Add(new Entry { Name = name, Path = @"shell:AppsFolder\" + id,
                            ItemId = pidl, Group = Category(name), IsApp = true });
                    }
                    catch (Exception ex) { Trace.WriteLine(ex.Message); }
                    finally { Release(item); }
                }
            }
            catch (Exception ex) { Trace.WriteLine(ex.Message); }
            finally { Release(items); Release(folder); Release(shell); }
            if (result.Count == 0) result.AddRange(Desktop().FindAll(e => e.IsApp));
            result.Sort(CompareNames);
            return result;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct ExecuteInfo
        {
            public int size, mask;
            public IntPtr hwnd, verb, file, parameters, directory;
            public int show;
            public IntPtr instance, idList, className, classKey;
            public int hotKey;
            public IntPtr icon, process;
        }

        internal static void OpenShellItem(byte[] id)
        {
            var pin = GCHandle.Alloc(id, GCHandleType.Pinned);
            try
            {
                ExecuteInfo info = new ExecuteInfo();
                info.size = Marshal.SizeOf(typeof(ExecuteInfo));
                info.mask = 0x0000000C | 0x00000400; // SEE_MASK_INVOKEIDLIST | SEE_MASK_FLAG_NO_UI
                info.show = 1;
                info.idList = pin.AddrOfPinnedObject();
                if (!ShellExecuteExW(ref info)) throw new Win32Exception(Marshal.GetLastWin32Error());
            }
            finally { pin.Free(); }
        }

        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"),
            InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IImageFactory
        {
            [PreserveSig] int GetImage(Size size, uint flags, out IntPtr bitmap);
        }

        internal static Bitmap IconFor(Entry entry, int side)
        {
            IImageFactory factory = null;
            IntPtr hbmp = IntPtr.Zero;
            try
            {
                Guid iid = typeof(IImageFactory).GUID;
                int hr = entry.ItemId == null ?
                    SHCreateItemFromParsingName(entry.Path, IntPtr.Zero, ref iid, out factory) :
                    SHCreateItemFromIDList(entry.ItemId, ref iid, out factory);
                // SIIGBF_ICONONLY | SIIGBF_BIGGERSIZEOK. Don't load document previews.
                if (hr >= 0 && factory != null &&
                    factory.GetImage(new Size(side, side), 5, out hbmp) >= 0 &&
                    hbmp != IntPtr.Zero)
                {
                    Bitmap b = ReadPixels(hbmp);
                    if (b != null) return b;
                }
            }
            catch (Exception ex) { Trace.WriteLine(ex.Message); }
            finally
            {
                if (hbmp != IntPtr.Zero) DeleteObject(hbmp);
                Release(factory);
            }
            return SystemIcons.Application.ToBitmap();
        }

        // Keep the shell's premultiplied alpha. FromHbitmap alone discards it.
        private static Bitmap ReadPixels(IntPtr h)
        {
            BitmapInfo info = new BitmapInfo();
            info.size = Marshal.SizeOf(typeof(BitmapInfo));
            IntPtr dc = GetDC(IntPtr.Zero);
            if (dc == IntPtr.Zero) return null;
            try
            {
                if (GetDIBits(dc, h, 0, 0, null, ref info, 0) == 0) return null;
                int w = info.width, ht = Math.Abs(info.height);
                if (w < 1 || w > 4096 || ht < 1 || ht > 4096) return null;
                info = new BitmapInfo { size = Marshal.SizeOf(typeof(BitmapInfo)),
                    width = w, height = -ht, planes = 1, bits = 32 };
                int[] pixels = new int[w * ht];
                if (GetDIBits(dc, h, 0, ht, pixels, ref info, 0) != ht) return null;
                bool alpha = false;
                for (int i = 0; i < pixels.Length; i++)
                    if ((pixels[i] >> 24) != 0) { alpha = true; break; }
                if (!alpha)
                    for (int i = 0; i < pixels.Length; i++) pixels[i] |= unchecked((int)0xff000000);
                Bitmap output = new Bitmap(w, ht, PixelFormat.Format32bppPArgb);
                BitmapData data = output.LockBits(new Rectangle(0, 0, w, ht),
                    ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
                try { Marshal.Copy(pixels, 0, data.Scan0, pixels.Length); }
                finally { output.UnlockBits(data); }
                return output;
            }
            finally { ReleaseDC(IntPtr.Zero, dc); }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BitmapInfo
        {
            public int size, width, height;
            public short planes, bits;
            public int compression, bytes, xppm, yppm, used, important;
        }

        [DllImport("shell32.dll", ExactSpelling = true)] private static extern int SHGetKnownFolderIDList(
            ref Guid folder, uint flags, IntPtr token, out IntPtr pidl);
        [DllImport("shell32.dll", ExactSpelling = true)] private static extern int SHGetNameFromIDList(
            IntPtr pidl, uint displayFormat, out IntPtr displayName);
        [DllImport("shell32.dll")] private static extern int SHGetIDListFromObject(
            [MarshalAs(UnmanagedType.IUnknown)] object item, out IntPtr id);
        [DllImport("shell32.dll")] private static extern int ILGetSize(IntPtr pidl);
        [DllImport("shell32.dll", SetLastError = true, ExactSpelling = true)]
        private static extern bool ShellExecuteExW(ref ExecuteInfo info);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int SHCreateItemFromParsingName(string path, IntPtr context,
            ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IImageFactory factory);
        [DllImport("shell32.dll", ExactSpelling = true)] private static extern int SHCreateItemFromIDList(
            [In] byte[] pidl, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IImageFactory factory);
        [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr wnd);
        [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr wnd, IntPtr dc);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr h);
        [DllImport("gdi32.dll")] private static extern int GetDIBits(IntPtr dc,
            IntPtr h, int first, int count, [Out] int[] pixels, ref BitmapInfo header, int usage);
    }
}
