# 静屏设置构建

设置端是原生 WinUI 3 应用，目标框架为
`net10.0-windows10.0.19041.0`，输出 `静屏设置.exe`。它使用
`Microsoft.WindowsAppSDK.WinUI` 2.7，只引用 `QuietScreen.Core`。

预览通过调用同级目录中的 `静屏.exe --render` 生成真实 PNG 快照，
WinUI 页面只负责显示图片，不在设置进程中加载 WPF。

## 前提

- Windows 10/11 x64
- 系统 .NET 10 SDK x64
- `dotnet` 位于 `PATH`
- 首次还原需要 NuGet 源，或已有 Windows App SDK 2.7 包缓存

```powershell
dotnet --list-sdks
```

## 单独发布设置端

在仓库根目录执行：

```powershell
dotnet publish .\settings-app\QuietScreen.Settings\QuietScreen.Settings.csproj `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:WindowsAppSDKSelfContained=true `
    -p:PublishSingleFile=false `
    -p:PublishTrimmed=false `
    -o .\build\settings-publish
```

发布目录包含 `静屏设置.exe`、Windows App SDK 自包含运行时、
`静屏设置.pri` 和 XBF 资源。`.pri`/`.xbf` 是 WinUI 必需文件，构建脚本
不得过滤；这与旧 WPF 设置端的发布结构不同。

设置端进程约 170 MB 发布体积，其中大部分是 Windows App SDK 和 .NET
自包含运行库。

## 完整构建

从仓库根目录运行：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

脚本使用系统 `dotnet` 分别发布引擎和设置端，然后组装：

```text
outputs\QuietScreen\
  静屏.exe
  Settings\
    静屏设置.exe
    静屏设置.pri
    ...
  README.md
  SCENE_FORMAT.md
  AUTHORING.md
  validate-library.ps1
  schema\library.schema.json
  THIRD-PARTY-NOTICES.txt
  THIRD-PARTY-NOTICES-WinUI.txt
  LICENSE-WindowsAppSDK.txt
  preview.png
outputs\静屏-Windows.zip
```

使用 `-NoPreview` 可跳过 `preview.png`，使用 `-Run` 可在构建完成后启动
`静屏.exe`。启动引擎会显示系统托盘图标。

## 部署布局

设置端必须位于引擎同级的 `Settings` 目录：

```text
QuietScreen\
  静屏.exe
  Settings\
    静屏设置.exe
    静屏设置.pri
    ...
```

设置端通过 `AppContext.BaseDirectory` 的父目录查找 `静屏.exe`。开发时
也可以设置 `QUIET_SCREEN_ENGINE` 指向引擎可执行文件。场景快照仍通过
`QUIET_SCREEN_LIBRARY` 指向临时库，不能写入用户真实库。

## 运行约定

- 设置端持有 `Local\QuietScreen.Settings` 互斥体。
- 第二个设置实例通过 `Local\QuietScreen.Settings.Activate` 事件唤醒已
  运行窗口，然后退出。
- 设置端启动后无条件确保 `静屏.exe --background` 正在运行。
- 引擎使用 `Local\QuietScreen.Engine`、`Local\QuietScreen.Presentation`
  和 `Local\QuietScreen.Library` 协调生命周期。
- 后台引擎托盘左键打开设置；右键菜单提供打开屏保、打开屏保设置、
  退出应用。
- 登录启动写入
  `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`
  的 `QuietScreen` 值，内容为 `"静屏.exe绝对路径" --background`。
- 设置端不创建 `.scr`，也不修改 Windows 屏幕保护注册项。

开发测试可设置临时场景库：

```powershell
$env:QUIET_SCREEN_LIBRARY = Join-Path $env:TEMP "QuietScreen\library.json"
```

修改场景格式后，除设置端构建外还必须运行根目录的
`validate-library.ps1` 和 `dotnet test QuietScreen.sln -c Release`。
