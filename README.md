# GameVault Launcher

GameVault Launcher 是一个面向 Windows 的本地游戏启动器，用来集中整理、搜索和启动已经安装在电脑上的游戏。

它适合游戏目录很多、Steam 和非 Steam 游戏混在一起、想按分类快速查找的人。项目重点不是下载、安装或管理云数据，而是把本机已有游戏库变成一个清晰、可搜索、可维护的本地平台。

## 演示视频

[![GameVault Launcher Demo](https://img.youtube.com/vi/jcgcV1L0dJo/maxresdefault.jpg)](https://youtu.be/jcgcV1L0dJo)

## 项目亮点

- 本地优先：数据保存在用户自己的电脑上，不依赖云服务。
- 快速查找：支持游戏名、目录名、分类、标签、路径搜索。
- 分类管理：左侧分类筛选，适合大型本地游戏库。
- 一键启动：支持 Steam AppId、本地 exe、打开目录，并可对 Steam 条目尝试本地 exe 启动。
- 自动扫描：可从配置的游戏根目录发现新游戏。
- 手动维护：支持新增、编辑、重扫启动程序、删除数据库记录。
- 访问控制：受限内容默认隐藏，需要密码解锁后才显示。
- 数据安全：删除记录不会删除真实游戏文件，恢复数据库前会创建安全备份。
- 开源友好：公开文档使用占位符路径，不记录个人真实游戏目录。

## 适用场景

- 电脑里有多个游戏目录，希望统一入口启动。
- Steam 游戏和非 Steam 游戏混在不同磁盘或目录里。
- 游戏数量多，靠资源管理器查找效率低。
- 想给部分分类加应用内访问控制。
- 想把本地游戏清单从 Markdown 导入到桌面程序。

## 功能概览

| 功能 | 状态 |
| --- | --- |
| Markdown 游戏清单导入 | 已完成 |
| Steam manifest 匹配 | 已完成 |
| 本地 exe 候选扫描 | 已完成 |
| 分类、搜索、收藏筛选 | 已完成 |
| Steam / exe / 目录启动 | 已完成 |
| Steam 条目本地 exe fallback | 已完成 |
| 受限内容访问控制 | 已完成 |
| 新增、编辑、删除记录 | 已完成 |
| 单条和批量重扫 | 已完成 |
| 路径异常筛选 | 已完成 |
| 数据库备份与恢复入口 | 已完成 |
| 默认视觉资源和详情面板 | 已完成 |
| 游戏真实图标自动提取与替换 | 已完成 |
| Windows 发布包 | 已完成 |

## 快速开始

### 1. 运行发布包

进入发布目录，双击：

```text
GameLauncher.App.exe
```

首次启动会自动创建运行数据目录：

```text
<data-root>
```

其中包含配置、数据库、日志、备份和封面缓存。

游戏图标会自动从 exe 提取并缓存。也可以在 `<data-root>\covers\icons` 中放置 `default-game-icon.png` 替换全局默认图标，或放置 `custom-game-{id}.png` 替换单个游戏图标。

### 2. 配置本机路径

编辑：

```text
<data-root>\appsettings.json
```

配置用户自己的 Markdown 清单和扫描根目录：

```json
{
  "DefaultMarkdownPath": "<game-list.md>",
  "ScanRoots": [
    "<game-root>",
    "<steam-library>\\steamapps\\common"
  ]
}
```

修改配置后重启应用。

### 3. 导入游戏

使用发布包导入：

```powershell
& "<app>" --import-markdown "<game-list.md>"
```

也可以进入应用后通过新增、编辑、自动发现功能维护游戏库。

## 命令行工具

应用支持一些本地维护命令：

```powershell
& "<app>" --init-only
& "<app>" --import-markdown "<game-list.md>"
& "<app>" --catalog-stats
& "<app>" --query-games "<keyword>"
& "<app>" --steam-diagnostics
& "<app>" --launch-game-id <id>
& "<app>" --launch-local-game-id <id>
& "<app>" --backup-db
& "<app>" --list-backups
& "<app>" --list-discovery-roots
```

注意：当前应用类型是 Windows `WinExe`，命令结果主要写入日志，不保证在控制台直接打印。Steam 游戏启动会优先调用 `steam.exe -applaunch <appid>`；这只能证明启动请求已发送，Steam 客户端仍需要已登录且网络可用。`--launch-local-game-id` 会尝试直接运行游戏目录 exe，但不能保证绕过 Steam 依赖。

## 技术栈

- .NET 8
- WPF
- SQLite
- Microsoft.Extensions.DependencyInjection
- Microsoft.Extensions.Configuration
- WPF-UI

项目分层：

```text
src
├─ GameLauncher.App
├─ GameLauncher.Core
└─ GameLauncher.Data
```

## 构建和发布

构建：

```powershell
dotnet build GameLauncher.sln
```

发布自包含 Windows x64 包：

```powershell
dotnet publish src\GameLauncher.App\GameLauncher.App.csproj -c Release -r win-x64 --self-contained true -o releases\GameLauncher-win-x64
```

## 文档

- [文档索引](docs/00-文档索引.md)
- [用户使用说明](docs/15-用户使用说明.md)
- [开发者文档](docs/16-开发者文档.md)
- [测试验收与发布方案](docs/11-测试验收与发布方案.md)
- [开源隐私清理清单](docs/17-开源隐私清理清单.md)

## 许可证

本项目基于 MIT License 开源，详见 [LICENSE](LICENSE)。

## 隐私和边界

GameVault Launcher 是应用内管理工具，不是磁盘加密工具。

- 不上传游戏数据。
- 不保存访问密码明文。
- 不删除真实游戏文件。
- 不隐藏资源管理器中的真实目录。
- 不在公开文档中记录个人真实路径。

公开文档统一使用占位符：

- `<repo>`：项目仓库根目录。
- `<data-root>`：运行数据目录。
- `<game-list.md>`：用户自己的 Markdown 游戏清单。
- `<game-root>`：普通本地游戏目录。
- `<steam-library>`：Steam 库目录。
- `<app>`：发布包中的 `GameLauncher.App.exe`。

## 当前状态

第 0 批到第 8 批主体功能已经完成，已生成可验证的 Windows 发布包。

仍建议后续补齐：

- 单元测试项目。
- 更完整的自动化 UI 验收。
- 真实封面缓存和手动封面选择。
- 更完整的图标体系。
- 更完整的开源发布说明。
