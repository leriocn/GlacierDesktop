using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Glacier
{
    internal sealed class Groups
    {
        private const string Key = @"Software\GlacierDesktop";
        private const string Value = "GroupsV1";
        private const string Prefix = @"shell:AppsFolder\";
        private static readonly StringComparer Same = StringComparer.OrdinalIgnoreCase;
        // Route numbers are stable keys in GroupsV1. The display order can
        // differ: append new route 8 without renumbering the uninstaller route.
        private const int DesktopFiles = 8;
        private static readonly string[] Defaults = {
            "沟通协作", "开发工具", "浏览与云盘", "效率工具",
            "系统工具", "影音娱乐", "帮助与文档", "卸载工具", "桌面文件"
        };
        private static readonly string[] Featured = {
            "微信","飞书","企业微信","钉钉","腾讯会议","QQ","Telegram",
            "Visual Studio Code","Docker Desktop","Postman","DBeaver","Qoder","FinalShell","Antigravity",
            "Microsoft Edge","Google Chrome","Firefox","夸克","百度网盘","夸克网盘","LocalSend",
            "WPS Office","Xmind","Snipaste","Everything","元宝","ima","WorkBuddy"
        };

        public List<string> Names = new List<string>();
        public List<Entry> All = new List<Entry>();
        public List<Entry> OnDesktop = new List<Entry>();
        private readonly bool persist;
        private readonly Dictionary<Entry, int> category = new Dictionary<Entry, int>();
        private readonly Dictionary<string, Entry> paths = new Dictionary<string, Entry>(Same);
        private State current;

        public Groups(List<Entry> desktop, List<Entry> apps, bool persist = true)
        {
            this.persist = persist;
            if (desktop == null || apps == null) throw new ArgumentException("应用列表不可为空。");
            var visible = new HashSet<Entry>();
            // Process AppsFolder first, retaining its PIDL and launch verb. A
            // desktop shortcut can then point to that very same entry.
            foreach (Entry e in apps)
            {
                if (!Usable(e) || paths.ContainsKey(e.Path)) continue;
                paths.Add(e.Path, e);
                All.Add(e);
            }
            using (var links = new Links())
            {
                foreach (Entry e in desktop)
                {
                    if (!Usable(e, true)) continue;
                    Entry found;
                    if (!paths.TryGetValue(e.Path, out found))
                    {
                        found = e.IsApp ? links.Match(e, All) : null;
                        if (found == null) { found = e; All.Add(e); }
                        paths.Add(e.Path, found);
                    }
                    if (visible.Add(found)) OnDesktop.Add(found);
                }
            }
            foreach (Entry e in All)
            {
                if (!visible.Contains(e) && (Same.Equals(e.Name, "卸载") || Same.Equals(e.Name, "Uninstall")))
                    LabelUninstaller(e);
                category.Add(e, Classify(e, visible.Contains(e)));
            }
            Comparison<Entry> byName = delegate(Entry a, Entry b) {
                int priority = visible.Contains(b).CompareTo(visible.Contains(a));
                if (priority != 0) return priority;
                if (visible.Contains(a))
                {
                    if (a.IsApp != b.IsApp) return a.IsApp ? -1 : 1;
                    int lhs = Array.IndexOf(Featured, a.Name), rhs = Array.IndexOf(Featured, b.Name);
                    if (lhs != rhs) return (lhs < 0 ? Int32.MaxValue : lhs).CompareTo(rhs < 0 ? Int32.MaxValue : rhs);
                }
                int n = StringComparer.CurrentCultureIgnoreCase.Compare(a.Name, b.Name);
                return n != 0 ? n : Same.Compare(a.Path, b.Path);
            };
            OnDesktop.Sort(byName);
            All.Sort(byName);
            Apply(persist ? Read() : new State());
        }

        private static bool Usable(Entry e, bool desktop = false)
        {
            return e != null && !String.IsNullOrWhiteSpace(e.Name) && !String.IsNullOrWhiteSpace(e.Path) &&
                (desktop || e.IsApp || e.Path.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase));
        }

        private static bool Has(string name, params string[] parts)
        {
            foreach (string part in parts)
                if (name.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        // Some start menu entries are named simply "Uninstall". Include the
        // application folder in the UI and the existing confirmation prompt.
        private static void LabelUninstaller(Entry entry)
        {
            if (!entry.Path.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)) return;
            string[] parts = entry.Path.Substring(Prefix.Length).Split('\\');
            for (int i = parts.Length - 2; i >= 0; i--)
            {
                string part = parts[i];
                if (part.Length == 0 || Has(part, ":", "{", "}") || Same.Equals(part, "Program Files") ||
                    Same.Equals(part, "Program Files (x86)") || Same.Equals(part, "Users")) return;
                if (Same.Equals(part, "uninstall") || Same.Equals(part, "bin") ||
                    Regex.IsMatch(part, @"^[vV]?\d+([._-]\d+)*$")) continue;
                entry.Name += " " + part;
                return;
            }
        }

        private static int Classify(Entry entry, bool desktop)
        {
            // Test the namespace and actual desktop file type before reading
            // a display name, e.g. a document can be called "卸载说明.txt".
            if (Same.Equals(entry.Path, "shell:RecycleBinFolder") || (!entry.IsApp && desktop))
                return DesktopFiles;
            string n = entry.Name;
            if (Has(n, "卸载", "uninstall") || Has(entry.Path, @"\unins000.exe", @"\uninstall.exe", @"\uninst.exe"))
                return 7;
            if (!desktop)
            {
                if (Has(n, "文档", "官网", "网站", "使用指南", "用户指南", "帮助", "入门", "反馈",
                        "documentation", "help", "website", "faq", "release notes", "installation notes"))
                    return 6;
                if (Has(n, "视频", "直播", "录音", "相机", "照片", "音乐", "影音", "游戏", "播放器",
                        "媒体", "听歌", "画图", "solitaire", "media player", "clipchamp", "xbox",
                        "game bar", "dolby", "spotify", "vlc", "steam", "netflix")) return 5;
                if (Has(n, "windows 设置", "windows 工具", "系统", "配置", "设置向导", "运行", "管理器",
                        "控制面板", "管理计算机", "计算机管理", "组件服务", "服务", "任务计划", "辅助",
                        "资源监视", "性能监视", "事件查看", "注册表", "屏幕键盘", "讲述人", "放大镜",
                        "输入法", "词库", "字幕", "语音访问", "字符映射", "驱动器", "磁盘", "内存诊断",
                        "安全", "防火墙", "电脑管家", "火绒", "步骤记录", "系统信息", "快速助手",
                        "备份", "应用商店", "显卡", "远程桌面", "皮肤", "热键", "升级", "恢复",
                        "hyper-v", "windows defender", "iscsi", "hotkeys", "microsoft store",
                        "intel®", "configuration") || Same.Equals(n, "设置") || Same.Equals(n, "Settings"))
                    return 4;
            }
            // Keep the catalog's desktop categories, including services with
            // several distinct launch modes, e.g. 夸克、夸克网盘.
            if (Has(n, "开发者", "开发工具", "qoder", "antigravity", "harness", "docker", "postman",
                    "visual studio", "git ", "tortoisegit", "node.js", "python", "sql", "dbeaver",
                    "终端", "命令提示符", "powershell", "dev home", "pageant", "putty", "odbc",
                    "anaconda", "icpviewer", "finalshell", "wsl", "ilspy", "pgadmin", "jetbrains",
                    "cursor", "android studio", "vscode", "intellij", "pycharm", "webstorm")) return 1;
            if (Has(n, "浏览器", "夸克", "网盘", "云盘", "chrome", "firefox", "microsoft edge",
                    "onedrive", "dropbox", "clash verge", "localsend", "brave", "nightly private",
                    "百度云", "icloud", "迅雷", "google drive", "坚果云", "阿里云")) return 2;
            if (Same.Equals(n, "QQ") || Has(n, "微信", "飞书", "钉钉", "邮箱", "腾讯会议", "远程",
                    "远控", "办公套件", "手机连接", "telegram", "wechat", "mail", "teams", "outlook",
                    "dingtalk", "zoom", "discord", "lark", "slack", "pcsuite", "whatsapp", "skype")) return 0;
            return 3;
        }

        public List<Entry> In(string group, bool desktopOnly = false)
        {
            return (desktopOnly ? OnDesktop : All).FindAll(e => Same.Equals(e.Group, group));
        }

        // Each built-in classification routes to a current name. This lets a
        // rename or deletion apply to apps installed in the future as well.
        private sealed class State
        {
            public List<string> Names = new List<string>(Defaults.Take(7))
                { Defaults[DesktopFiles], Defaults[7] };
            public string[] Route = (string[])Defaults.Clone();
            public Dictionary<string, string> Moves = new Dictionary<string, string>(Same);

            public void InsertGroup(string name)
            {
                int at = Names.Count;
                if (at > 0 && Route[7] == Names[at - 1] && Route.Count(s => s == Route[7]) == 1)
                    at--;
                Names.Insert(at, name);
            }

            public State Copy()
            {
                return new State { Names = new List<string>(Names), Route = (string[])Route.Clone(),
                    Moves = new Dictionary<string, string>(Moves, Same) };
            }

            public void Redirect(string old, string replacement)
            {
                for (int i = 0; i < Route.Length; i++) if (Same.Equals(Route[i], old)) Route[i] = replacement;
                foreach (string id in Moves.Keys.ToArray())
                    if (Same.Equals(Moves[id], old)) Moves[id] = replacement;
            }
        }

        private static string Check(string value)
        {
            string name = (value ?? "").Trim();
            if (name.Length == 0) throw new ArgumentException("请输入分组名称。");
            if (name.Length > 32) throw new ArgumentException("分组名称最多 32 个字符。");
            if (name.Any(Char.IsControl)) throw new ArgumentException("分组名称不能包含换行或控制字符。");
            return name;
        }

        private int Index(string name)
        {
            name = Check(name);
            int pos = current.Names.FindIndex(n => Same.Equals(n, name));
            if (pos < 0) throw new ArgumentException("找不到该分组，请重新选择。");
            return pos;
        }

        public void Create(string name)
        {
            name = Check(name);
            if (current.Names.Contains(name, Same)) throw new ArgumentException("已有同名分组，请换个名称。");
            State copy = current.Copy();
            copy.InsertGroup(name);
            Save(copy, false);
        }

        public void Rename(string old, string name)
        {
            int at = Index(old);
            name = Check(name);
            old = current.Names[at];
            if (old == name) return;
            if (!Same.Equals(old, name) && current.Names.Contains(name, Same))
                throw new ArgumentException("已有同名分组，请换个名称。");
            State copy = current.Copy();
            copy.Names[at] = name;
            copy.Redirect(old, name);
            Save(copy, false);
        }

        public void Remove(string name)
        {
            int at = Index(name);
            if (current.Names.Count <= 1) throw new InvalidOperationException("至少需要保留一个分组。");
            var copy = current.Copy();
            name = copy.Names[at];
            copy.Names.RemoveAt(at);
            copy.Redirect(name, copy.Route[3] != name ? copy.Route[3] : copy.Names[0]);
            Save(copy, false);
        }

        public void Move(Entry e, string group)
        {
            Entry target;
            if (e == null || String.IsNullOrEmpty(e.Path) || !paths.TryGetValue(e.Path, out target))
                throw new ArgumentException("找不到该应用，请刷新应用列表。");
            group = current.Names[Index(group)];
            if (target.Group == group) return;
            State copy = current.Copy();
            if (copy.Route[category[target]] == group) copy.Moves.Remove(target.Path);
            else copy.Moves[target.Path] = group;
            Save(copy, false);
        }

        public void Reset() { Save(new State(), true); }

        private void Apply(State state)
        {
            current = state;
            Names.Clear();
            Names.AddRange(state.Names);
            foreach (Entry e in All)
            {
                string to;
                e.Group = state.Moves.TryGetValue(e.Path, out to) ? to : state.Route[category[e]];
            }
        }

        // Single-value snapshots. Store only group names, route names and
        // identifiers of explicitly moved apps, never shortcut arguments.
        private static State Read()
        {
            try
            {
                string[] rows = Registry.GetValue(@"HKEY_CURRENT_USER\" + Key, Value, null) as string[];
                if (rows == null || rows.Length < 2) return new State();
                State s = new State();
                s.Names.Clear();
                bool filesRouted = false;
                foreach (string line in rows)
                {
                    string[] row = line.Split('\t');
                    if (row.Length == 2 && row[0] == "N")
                    {
                        string name = Check(row[1]);
                        if (s.Names.Contains(name, Same)) return new State();
                        s.Names.Add(name);
                    }
                    else if (row.Length == 3 && row[0] == "R")
                    {
                        int index = Int32.Parse(row[1], CultureInfo.InvariantCulture);
                        s.Route[index] = row[2];
                        if (index == DesktopFiles) filesRouted = true;
                    }
                    else if (row.Length == 3 && row[0] == "M")
                        s.Moves[Uri.UnescapeDataString(row[1])] = row[2];
                    else return new State();
                }
                // Older snapshots only have routes 0 through 7. Add the new
                // group in memory, keeping all earlier names, moves and routes.
                // Never restore a deliberately removed or renamed files group.
                if (!filesRouted && !s.Names.Contains(Defaults[DesktopFiles]))
                    s.InsertGroup(Defaults[DesktopFiles]);
                if (s.Names.Count > 0 && s.Route.All(s.Names.Contains) && s.Moves.Values.All(s.Names.Contains))
                    return s;
            }
            catch (Exception ex) { System.Diagnostics.Trace.WriteLine(ex.Message); }
            return new State();
        }

        private void Save(State next, bool reset)
        {
            if (persist)
            {
                try
                {
                    if (reset)
                    {
                        using (RegistryKey key = Registry.CurrentUser.OpenSubKey(Key, true))
                            if (key != null) key.DeleteValue(Value, false);
                    }
                    else
                    {
                        var rows = next.Names.Select(n => "N\t" + n).ToList();
                        for (int i = 0; i < next.Route.Length; i++)
                            rows.Add("R\t" + i.ToString(CultureInfo.InvariantCulture) + "\t" + next.Route[i]);
                        foreach (var kv in next.Moves)
                            rows.Add("M\t" + Uri.EscapeDataString(kv.Key) + "\t" + kv.Value);
                        using (RegistryKey key = Registry.CurrentUser.CreateSubKey(Key))
                            key.SetValue(Value, rows.ToArray(), RegistryValueKind.MultiString);
                    }
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException("无法保存分组，已保留原设置。请检查当前账户的写入权限。", ex);
                }
            }
            Apply(next);
        }

        // Read Shell properties without opening targets or editing shortcuts.
        // Only source markers can be ignored. Keep profile selection, sites,
        // command arguments and different executable paths distinct.
        private sealed class Links : IDisposable
        {
            private sealed class Info { public string AppId = "", Target = "", Args = ""; }
            private readonly Dictionary<Entry, Info> cache = new Dictionary<Entry, Info>();
            private readonly Dictionary<string, object> folders = new Dictionary<string, object>(Same);
            private object shell;
            private static readonly Regex Marker = new Regex(
                @"(?:^|\s)(?:--source-shortcut-location=|--launch-from=|--scene=|/from=|/run:)(?:desktop|desktopicon|desktop_shortcut|taskbar|start-menu|startmenu|winmenu)(?=\s|$)",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

            private static object Call(object obj, string member, string arg)
            {
                return obj.GetType().InvokeMember(member,
                    BindingFlags.InvokeMethod | BindingFlags.GetProperty | BindingFlags.OptionalParamBinding,
                    null, obj, new object[] { arg });
            }

            private static string Property(object item, string key)
            {
                try { return Convert.ToString(Call(item, "ExtendedProperty", key)) ?? ""; }
                catch (Exception) { return ""; }
            }

            private static void Release(object obj)
            {
                if (obj != null && Marshal.IsComObject(obj)) Marshal.ReleaseComObject(obj);
            }

            private Info Inspect(Entry entry)
            {
                Info info;
                if (cache.TryGetValue(entry, out info)) return info;
                info = new Info();
                cache.Add(entry, info);
                bool native = entry.Path.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase);
                if (native) info.AppId = entry.Path.Substring(Prefix.Length);
                else if (entry.Path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                { info.Target = entry.Path; return info; }
                object item = null;
                try
                {
                    string dir = native ? "shell:AppsFolder" : Path.GetDirectoryName(entry.Path);
                    string file = native ? info.AppId : Path.GetFileName(entry.Path);
                    if (String.IsNullOrEmpty(dir) || String.IsNullOrEmpty(file)) return info;
                    if (shell == null) shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application", true));
                    object folder;
                    if (!folders.TryGetValue(dir, out folder))
                    {
                        folder = Call(shell, "NameSpace", dir);
                        folders.Add(dir, folder);
                    }
                    if (folder == null) return info;
                    item = Call(folder, "ParseName", file);
                    if (item == null) return info;
                    if (!native) info.AppId = Property(item, "System.AppUserModel.ID");
                    info.Target = Property(item, "System.Link.TargetParsingPath");
                    info.Args = Marker.Replace(Property(item, "System.Link.Arguments"), "").Trim();
                }
                catch (Exception ex) { System.Diagnostics.Trace.WriteLine(ex.Message); }
                finally { Release(item); }
                return info;
            }

            public Entry Match(Entry shortcut, List<Entry> candidates)
            {
                Info link = Inspect(shortcut);
                foreach (Entry app in candidates)
                {
                    if (!app.IsApp) continue;
                    bool sameName = Same.Equals(shortcut.Name, app.Name);
                    if (!sameName && (link.AppId.Length == 0 || !Same.Equals(app.Path, Prefix + link.AppId))) continue;
                    Info native = Inspect(app);
                    if (native.Args != link.Args) continue;
                    bool sameId = link.AppId.Length > 0 && Same.Equals(link.AppId, native.AppId);
                    if (link.AppId.Length > 0 && native.AppId.Length > 0 && !sameId) continue;
                    if (link.Target.Length > 0 && native.Target.Length > 0)
                    {
                        if (Same.Equals(link.Target, native.Target) && (sameName || sameId)) return app;
                    }
                    else if (sameId) return app;
                    else if (sameName && link.AppId.Length == 0 && link.Target.Length == 0 &&
                        native.AppId.Contains("!") && candidates.Count(c => c.IsApp && Same.Equals(c.Name, shortcut.Name)) == 1)
                        return app;
                }
                return null;
            }

            public void Dispose()
            {
                foreach (object folder in folders.Values) Release(folder);
                Release(shell);
            }
        }
    }
}
