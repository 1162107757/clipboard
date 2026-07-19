# ClipFlow

> 一个轻量、本地优先的 Windows 剪贴板历史工具。

![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078D4)
![.NET](https://img.shields.io/badge/.NET-8.0-512BD4)
![Version](https://img.shields.io/badge/version-0.2.3-7C5CFC)

ClipFlow 会在本地保存复制过的文本，让你可以随时搜索、收藏、再次复制或直接粘贴。它常驻系统托盘，默认使用 `Alt + V` 呼出，也可以在设置中更换快捷键。

**开发作者：hejie**

## 功能特性

### 剪贴板历史

- 自动记录复制过的文本及来源应用
- 相同内容自动合并，并统计复制次数
- 最多保留 5,000 条历史记录
- 自动识别 JSON、URL、时间戳和 Windows 路径
- 按内容、类型或来源应用即时搜索

### 快速取用

- 每条记录提供明确的“复制”按钮
- 选中记录后可按 `Ctrl + C` 再次复制
- 双击记录或按 `Enter`，直接粘贴到之前的窗口
- 收藏常用内容，避免被普通历史记录淹没
- 全流程支持键盘操作

### 系统集成

- 系统托盘常驻
- 自定义全局呼出快捷键
- 可选择是否跟随 Windows 开机启动
- 单实例运行，避免重复启动

### 隐私保护

- 所有历史记录仅保存在本机
- 不包含网络上传、云同步或用户追踪功能
- 默认忽略常见密码管理器来源
- 尝试识别并忽略私钥、AWS Access Key 和带密码的连接字符串

> [!IMPORTANT]
> 敏感内容识别基于规则，只能降低误记录风险，不能替代密码管理器。当前历史文件没有整体加密，请勿使用 ClipFlow 保存密码、私钥或长期有效的访问令牌。

## 使用方法

1. 正常复制一段文本。
2. 按 `Alt + V` 打开 ClipFlow。
3. 搜索或选择一条历史记录。
4. 点击右侧“复制”，然后在目标窗口按 `Ctrl + V`；也可以双击记录直接粘贴。

点击主界面右上角的 `⚙` 可以设置开机自启和全局快捷键。新快捷键保存前会先尝试注册，如果已被其他程序占用，ClipFlow 会保留原快捷键并显示提示。

## 快捷键

| 快捷键 | 功能 |
| --- | --- |
| `Alt + V` | 打开 ClipFlow，默认值，可在设置中修改 |
| `↑` / `↓` | 选择历史记录 |
| `Ctrl + C` | 复制当前选中的历史记录 |
| `Enter` | 直接粘贴到打开 ClipFlow 前的窗口 |
| `Ctrl + Enter` | 复制当前记录并隐藏面板 |
| `Delete` | 删除当前记录 |
| `Esc` | 隐藏面板 |

## 安装

从仓库的 **Releases** 页面下载最新的 `ClipFlow-Setup-*-win-x64.exe`，然后按提示安装。

- 仅支持 Windows 10/11 x64
- 按当前用户安装，不需要管理员权限
- 安装包为自包含版本，目标电脑不需要预装 .NET
- 当前安装包尚未代码签名，Windows SmartScreen 可能显示“未知发布者”

## 从源码运行

环境要求：

- Windows 10/11
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

```powershell
git clone <你的仓库地址>
cd ClipFlow
dotnet build .\ClipFlow.sln
dotnet run --project .\ClipFlow\ClipFlow.csproj
```

## 构建安装包

除 .NET 8 SDK 外，还需要安装 [Inno Setup 6](https://jrsoftware.org/isinfo.php)。

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build-installer.ps1
```

构建流程会：

1. 发布 Windows x64 自包含单文件应用。
2. 使用 Inno Setup 生成按用户安装的安装程序。
3. 将结果输出到 `artifacts\installer`。

`artifacts` 已被 `.gitignore` 忽略。发布新版本时，需要手动把生成的安装包上传到 Git Releases。

## 本地数据

ClipFlow 不依赖服务器，数据保存在：

```text
%LOCALAPPDATA%\ClipFlow\
├── history.json    # 剪贴板文本历史
└── settings.json   # 快捷键和开机自启设置
```

开机自启使用当前用户注册表项：

```text
HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run
```

卸载应用不会自动删除历史记录。如需彻底清理，可以手动删除 `%LOCALAPPDATA%\ClipFlow`。

## 项目结构

```text
ClipFlow/
├── ClipFlow/                    # WPF 应用
│   ├── Models/                  # 历史记录和设置模型
│   ├── Services/                # 剪贴板、热键、存储、托盘和自启服务
│   ├── ViewModels/              # 主界面状态与搜索逻辑
│   ├── MainWindow.xaml          # 剪贴板历史主界面
│   └── SettingsWindow.xaml      # 设置界面
├── Installer/
│   └── ClipFlow.iss             # Inno Setup 安装脚本
├── build-installer.ps1          # 自包含安装包构建脚本
└── ClipFlow.sln
```

## 技术栈

- C# / .NET 8
- WPF
- Windows Clipboard API
- `RegisterHotKey` 全局快捷键
- Windows Forms `NotifyIcon` 系统托盘
- JSON 本地持久化
- Inno Setup 6

项目当前不依赖第三方运行时 NuGet 包。

## 当前限制

- 目前只保存纯文本，不保存图片、文件列表、HTML 或 RTF 格式。
- 搜索为内存匹配，尚未使用 SQLite 全文索引。
- 自动粘贴到管理员权限窗口时可能受 Windows 权限隔离限制。
- 来源应用识别依赖剪贴板所有者，部分程序可能显示为“未知应用”。
- 敏感内容检测可能误判或漏判。

## 路线图

- [ ] 使用 SQLite + FTS5 支持更大规模的全文搜索
- [ ] 支持图片、文件、HTML 和 RTF 剪贴板格式
- [ ] 增加 JSON、URL、Base64 等内容转换操作
- [ ] 增加应用黑名单、保留时间和临时隐私模式
- [ ] 支持历史记录导入与导出
- [ ] 增加自动化测试和正式代码签名

## 参与开发

欢迎提交 Issue 或 Pull Request。提交代码前建议：

1. 确认项目能够在 Windows 上通过 `dotnet build`。
2. 不要在日志、测试数据或截图中提交真实剪贴板内容。
3. 涉及存储格式时，保持对旧版本数据的兼容或提供迁移方案。

## 作者

ClipFlow 由 **hejie** 开发和维护。

## 开源许可

仓库公开前请根据你的发布目标补充 `LICENSE` 文件。未添加许可证时，其他人默认没有复制、修改或分发代码的授权。
