using System;
using System.Collections.Generic;
using System.Text;

namespace Glacier
{
    internal static class AppNames
    {
        // Only known Shell display labels are localized. The original entry,
        // its launch identity and the names of personal shortcuts stay intact.
        private static readonly Dictionary<string, string> Labels =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Reload Configuration", "重新加载配置" },
            { "Settings", "设置" },
            { "Dev Home", "开发人员主页" },
            { "Anaconda PowerShell Prompt", "Anaconda PowerShell 提示符" },
            { "Anaconda Prompt", "Anaconda 命令提示符" },
            { "Git CMD", "Git 命令提示符" },
            { "Git GUI", "Git 图形界面" },
            { "Install Additional Tools for Node.js", "安装 Node.js 附加工具" },
            { "Node.js command prompt", "Node.js 命令提示符" },
            { "SQL Shell (psql)", "SQL 命令行（psql）" },
            { "WSL Settings", "WSL 设置" },
            { "Nightly Private Browsing", "Nightly 隐私浏览" },
            { "7-Zip File Manager", "7-Zip 文件管理器" },
            { "Application Stack Builder", "Stack Builder 组件安装器" },
            { "Family", "家庭安全" },
            { "LibreOffice Base", "LibreOffice 数据库" },
            { "LibreOffice Calc", "LibreOffice 电子表格" },
            { "LibreOffice Draw", "LibreOffice 绘图" },
            { "LibreOffice Impress", "LibreOffice 演示文稿" },
            { "LibreOffice Math", "LibreOffice 公式编辑器" },
            { "LibreOffice Writer", "LibreOffice 文字处理" },
            { "Microsoft To Do", "Microsoft 待办" },
            { "Microsoft Whiteboard", "Microsoft 白板" },
            { "Power Automate Troubleshooter", "Power Automate 疑难解答" },
            { "Sticky Notes (new)", "便笺（新版）" },
            { "Lenovo Hotkeys", "联想快捷键" },
            { "Microsoft Store", "Microsoft 应用商店" },
            { "Game Bar", "游戏栏" },
            { "Solitaire & Casual Games", "纸牌与休闲游戏" },
            { "Windows Media Player Legacy", "Windows 媒体播放器（旧版）" },
            { "7-Zip Help", "7-Zip 帮助" },
            { "DingTalk Official Website", "钉钉官网" },
            { "Git FAQs (Frequently Asked Questions)", "Git 常见问题" },
            { "Git Release Notes", "Git 发行说明" },
            { "Help", "帮助" },
            { "Installation notes", "安装说明" },
            { "Node.js documentation", "Node.js 文档" },
            { "Node.js website", "Node.js 官网" },
            { "pgAdmin documentation", "pgAdmin 文档" },
            { "PostgreSQL documentation", "PostgreSQL 文档" },
            { "PostgreSQL release notes", "PostgreSQL 发行说明" },
            { "Uninstall", "卸载" }
        };

        // These names are searchable, but are never used to label or launch an app.
        private static readonly Dictionary<string, string> Aliases =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "微信", "WeChat Weixin" },
            { "企业微信", "WeCom WXWork WeChat Work" },
            { "飞书", "Feishu Lark" },
            { "钉钉", "DingTalk DingDing" },
            { "腾讯会议", "Tencent Meeting WeMeet" },
            { "QQ", "腾讯QQ" },
            { "QQ音乐", "QQ Music" },
            { "网易邮箱大师", "MailMaster Netease Mail" },
            { "Outlook", "微软邮箱 电子邮件 日历" },
            { "Telegram", "电报 纸飞机" },
            { "UU远程", "GameViewer 远程桌面" },
            { "Microsoft Edge", "微软浏览器 微软Edge 边缘浏览器" },
            { "Microsoft Edge Beta", "微软浏览器测试版 微软Edge 测试版" },
            { "Google Chrome", "谷歌浏览器 谷歌Chrome 铬浏览器" },
            { "Firefox", "火狐浏览器 Mozilla" },
            { "Firefox 隐私浏览", "火狐浏览器 无痕浏览 private browsing" },
            { "Nightly Private Browsing", "火狐浏览器 Firefox 无痕浏览" },
            { "百度网盘", "Baidu Netdisk BaiduYun" },
            { "夸克", "Quark 浏览器" },
            { "夸克网盘", "Quark Cloud Drive" },
            { "OneDrive", "微软云盘 微软网盘" },
            { "LocalSend", "局域网传输 文件传输" },
            { "WPS Office", "金山办公 文档 表格 演示" },
            { "Word", "微软文字处理 文档" },
            { "Excel", "微软电子表格 表格" },
            { "PowerPoint", "PPT 微软演示文稿 幻灯片" },
            { "OneNote", "微软笔记 笔记本" },
            { "Xmind", "思维导图 脑图" },
            { "Snipaste", "截图 贴图" },
            { "Everything", "文件搜索 文件查找" },
            { "ChatGPT", "OpenAI 人工智能 智能助手" },
            { "DeepSeek Harness", "深度求索" },
            { "元宝", "Tencent Yuanbao" },
            { "Copilot", "微软智能助手" },
            { "Microsoft To Do", "微软待办 待办事项 任务清单" },
            { "Microsoft Whiteboard", "微软白板" },
            { "Microsoft Store", "微软商店 微软应用商店 应用市场" },
            { "Sticky Notes (new)", "便签 便利贴" },
            { "便笺", "便签 便利贴 Sticky Notes" },
            { "Power Automate", "自动化 流程自动化" },
            { "Power Automate Troubleshooter", "自动化 故障排除" },
            { "Visual Studio Code", "VSCode 代码编辑器" },
            { "Docker Desktop", "容器 桌面版" },
            { "DBeaver", "数据库 数据管理" },
            { "Postman", "接口测试 API 调试" },
            { "FinalShell", "SSH 远程终端" },
            { "Git Bash", "命令行 终端" },
            { "Git GUI", "图形客户端" },
            { "微信开发者工具", "WeChat DevTools 微信小程序" },
            { "WSL", "Linux 子系统" },
            { "WSL Settings", "Linux 子系统设置" },
            { "Application Stack Builder", "PostgreSQL 扩展安装器 应用程序堆栈构建器" },
            { "7-Zip File Manager", "压缩 解压" },
            { "Windows 设置", "Windows Settings 系统设置" },
            { "文件资源管理器", "File Explorer 文件管理器" },
            { "控制面板", "Control Panel" },
            { "任务管理器", "Task Manager taskmgr" },
            { "注册表编辑器", "Registry Editor regedit" },
            { "命令提示符", "CMD Command Prompt 命令行" },
            { "终端", "Windows Terminal" },
            { "远程桌面连接", "Remote Desktop mstsc" },
            { "计算器", "Calculator calc" },
            { "记事本", "Notepad" },
            { "截图工具", "Snipping Tool" },
            { "画图", "Paint mspaint" },
            { "照片", "Photos 相册" },
            { "相机", "Camera" },
            { "时钟", "Clock 闹钟" },
            { "天气", "Weather" },
            { "媒体播放器", "Media Player" },
            { "Game Bar", "Xbox 游戏录制" },
            { "Solitaire & Casual Games", "纸牌 接龙" },
            { "Lenovo Hotkeys", "联想热键" }
        };

        public static string Title(Entry e)
        {
            if (e == null) return String.Empty;
            string name = e.Name ?? String.Empty;
            if (!e.IsApp || (!String.IsNullOrEmpty(e.Path) &&
                !e.Path.StartsWith(@"shell:AppsFolder\", StringComparison.OrdinalIgnoreCase))) return name;
            string translated;
            if (Labels.TryGetValue(name, out translated)) return translated;
            const string uninstall = "Uninstall ";
            if (name.StartsWith(uninstall, StringComparison.OrdinalIgnoreCase))
                return "卸载 " + name.Substring(uninstall.Length);
            return name;
        }

        private static string Compact(string text)
        {
            var value = new StringBuilder(text.Length);
            foreach (char c in text)
                if (!Char.IsWhiteSpace(c) && "-_.()（）".IndexOf(c) < 0) value.Append(c);
            return value.ToString();
        }

        private static bool Contains(string text, string token, string compact)
        {
            return !String.IsNullOrEmpty(text) &&
                (text.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0 ||
                 (compact.Length > 0 && Compact(text).IndexOf(compact, StringComparison.OrdinalIgnoreCase) >= 0));
        }

        public static bool Matches(Entry e, string term)
        {
            if (e == null) return false;
            if (String.IsNullOrWhiteSpace(term)) return true;
            string name = e.Name ?? String.Empty, title = Title(e), aliases = null;
            if (e.IsApp)
            {
                Aliases.TryGetValue(name, out aliases);
                if (name.EndsWith(" - Chrome", StringComparison.OrdinalIgnoreCase))
                    aliases = Aliases["Google Chrome"];
                if (name.StartsWith("卸载", StringComparison.Ordinal))
                    aliases = "Uninstall " + name.Substring(2).Trim();
            }
            else if (String.Equals(e.Path, "shell:RecycleBinFolder", StringComparison.OrdinalIgnoreCase))
                aliases = "回收站 Recycle Bin";
            foreach (string token in term.Split((char[])null, StringSplitOptions.RemoveEmptyEntries))
            {
                string compact = Compact(token);
                if (!Contains(name, token, compact) && !Contains(title, token, compact) &&
                    !Contains(aliases, token, compact)) return false;
            }
            return true;
        }
    }
}
