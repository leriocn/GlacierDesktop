# Glacier Desktop · 液态玻璃桌面

把常用应用收进开始按钮，把时间、农历和搜索留在桌面。Glacier Desktop 是一款用 C# 编写的 Windows 11 桌面工具，支持玻璃任务栏、分组启动器和资源管理器整窗纹理。

**[下载 Windows 11 x64 安装包](https://github.com/leriocn/GlacierDesktop/releases/latest/download/Glacier-Setup-x64.exe)**　·　[版本记录与校验文件](https://github.com/leriocn/GlacierDesktop/releases)　·　[中文使用说明](使用说明.md)　·　[MIT](LICENSE)

<table>
  <tr>
    <td width="10%" align="center"><img src="docs/screenshots/taskbar.png" width="100%" alt="左侧玻璃任务栏，保留原生开始、搜索按钮和运行指示器"></td>
    <td width="90%"><img src="docs/screenshots/launcher.png" width="100%" alt="应用中心，左侧为分组，右侧从最近使用开始，下方列出全部应用"></td>
  </tr>
</table>

上图左侧为竖向任务栏局部实拍，右侧为应用中心。任务栏保留原生按钮和运行指示器，不额外添加启动图标。

## 从开始按钮打开应用中心

单按 <kbd>Win</kbd> 或点击开始按钮，会从任务栏一侧展开应用中心。最近打开的应用排在前面，下面是其余应用。选中「全部应用」可以按组浏览，也可以直接搜索应用、文件夹和桌面文件。

| 操作 | 用法 |
| --- | --- |
| 搜索并打开 | 输入关键词，按 <kbd>Enter</kbd> 启动 |
| 整理分组 | 按 <kbd>Ctrl</kbd> + <kbd>N</kbd> 新建分组，把图标拖到左侧组名上 |
| 收起面板 | 点击外部，或按 <kbd>Esc</kbd>。有搜索词时，第一次按键会清空搜索 |
| 使用原生开始菜单 | 在「托盘 → 设置 → 常规」关闭接管，或按 <kbd>Ctrl</kbd> + <kbd>Esc</kbd> |

<kbd>Win</kbd> + <kbd>E</kbd>、<kbd>Win</kbd> + <kbd>D</kbd> 等组合键保留系统功能。应用中心根据所在显示器的任务栏位置，选择从左、右、上或下侧展开。

## 桌面日历与系统材质

| 桌面信息卡 | 系统材质设置 |
| :---: | :---: |
| ![桌面日历显示农历、天气、节气和国庆假期的休班标记](docs/screenshots/calendar.png) | ![设置面板可分别选择开始菜单、快速设置、资源管理器等窗口的材质](docs/screenshots/settings.png) |

截图使用程序实际界面，应用列表、最近使用、日期和天气采用示例数据。应用图标从本机读取，不随项目分发图标包。

- **桌面**可切换信息卡与搜索、极简桌面、原生桌面。切换布局不会移动桌面文件。日历内置 2025–2027 年中国大陆放假调休安排，其他年份不推测休班日。天气取自 Windows 任务栏小组件。
- **任务栏**与**桌面信息卡和搜索栏**各有一条透明度滑块。托盘面板、开始菜单、系统搜索、快速设置、通知与日历等可以分别选择材质。调整立即生效并自动保存。
- **文件资源管理器**选择「玻璃」后，工具栏、左侧目录、文件列表和预览区都会显示同一份柔化壁纸纹理。程序按显示器缓存纹理，缩放时由 Windows 裁剪显示。它不读取背后窗口的内容，也不降低整窗不透明度。叠色会轻微影响图标和图片预览的颜色，需要准确看色时请选择「原样」。

其他系统窗口使用 Windows 提供的背景材质。应用自行绘制的实色部分可能保持原样，实际效果受系统版本、主题和透明效果开关影响。跨屏移动或更换壁纸时，纹理可能短暂重新加载。

## 安装与恢复

1. 在 [Releases](https://github.com/leriocn/GlacierDesktop/releases) 下载 `Glacier-Setup-x64.exe`。安装包未签名，可用下方命令核对下载文件与同一版本的 `SHA256SUMS.txt`。
2. 双击安装包，选择「安装并启动」。程序安装到当前用户目录，首次安装默认启用开始按钮与 Win 键接管，默认关闭登录启动。
3. 右键托盘图标进入「设置」。选择「退出并恢复桌面」可立即撤去效果。完整卸载请在 Windows 的「设置 → 应用 → 已安装的应用」中找到「液态玻璃桌面」。

```powershell
Get-FileHash .\Glacier-Setup-x64.exe -Algorithm SHA256
```

### 本机数据与输入

设置、分组和最近应用保存在当前用户的 `HKCU\Software\GlacierDesktop`。最近使用只记录通过应用中心启动的应用，最多 14 个，可在应用中心清空。开启接管后，程序用 Windows 低级键盘钩子区分单按 Win 与组合键，不保存输入内容。关闭接管会释放钩子。

## 从源码构建

在 Windows 11 x64 上使用 PowerShell 7.4 或更高版本。构建脚本调用 .NET Framework 4.x 自带的 64 位 C# 编译器和系统程序集，无需安装第三方桌面美化软件。

```powershell
git clone https://github.com/leriocn/GlacierDesktop.git
Set-Location GlacierDesktop
pwsh -NoProfile -File .\Glacier\Build.ps1
```

构建产物为仓库根目录下的 `Glacier-Setup-x64.exe`。主程序位于 [Glacier/Source](Glacier/Source)，安装与卸载逻辑位于 [Glacier/Installer](Glacier/Installer)。[构建脚本](Glacier/Build.ps1) 明确列出了系统引用和排除的旧版绘制文件。

## 许可与数据来源

项目源码采用 [MIT 许可证](LICENSE)。截图中出现的第三方应用名称和图标归各自权利人所有。节假日和节气的来源链接见[使用说明](使用说明.md#桌面日历)，对应代码见 [HolidayCalendar.cs](Glacier/Source/HolidayCalendar.cs) 和 [ChineseDates.cs](Glacier/Source/ChineseDates.cs)。
