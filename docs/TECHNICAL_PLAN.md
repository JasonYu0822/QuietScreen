# 静屏技术方案：Windows-only .NET 10（WPF 引擎 + WinUI 3 设置端）

- 状态：设置端迁移和托盘驻留完成；自动构建、测试和发布通过，Windows 11 与交互式人工验收待完成
- 更新时间：2026-11-25
- 目标平台：Windows 10/11 x64
- 最终技术栈：.NET 10 LTS；引擎/渲染为 WPF，设置端为 WinUI 3 + Windows App SDK 2.7
- 适用范围：设置端、屏保引擎、共享库、构建、测试和发布

本文档是静屏的唯一技术方案。仓库中其它说明与本文件冲突时，先核对当前
代码和用户最新要求，再同步修正，不能保留与最新决策冲突的架构描述。

## 1. 当前状态

发布版本为 `0.2.0.preview`，内部构建号为 `61128`。

已经落地或存在的内容：

- `QuietScreen.sln`、`global.json` 和 `Directory.Build.props`
- `src/QuietScreen.Core` 共享场景模型、校验、存储和运行时约定
- `src/QuietScreen.Rendering` 提供引擎使用的 WPF 场景视图和媒体控件
- `src/QuietScreen.Engine` WPF 引擎，输出 `静屏.exe`
- `settings-app/QuietScreen.Settings` WinUI 3 设置端，输出 `静屏设置.exe`
- `tests/QuietScreen.Core.Tests` 和 `tests/QuietScreen.Rendering.Tests`
- `schema/library.schema.json` 和独立 `validate-library.ps1`
- `build.ps1` 使用系统 `dotnet` 发布两个应用并生成 ZIP
- 后台引擎通知区域托盘、自绘 WinUI 标题栏和真实引擎渲染快照预览

已执行的验证：

- Windows PowerShell 5.1 下运行 `validate-library.ps1` 的临时样本
- 当前用户真实场景库校验通过，0 错误、0 警告
- 合法库退出 0
- 未知类型库退出 0，并输出 `[WARN]`
- 活动场景指向未知类型退出 0，并输出回退警告
- `flipClock: {}` 退出 0
- `text: {}` 退出 0
- `behavior` 缺少可空布尔退出 0
- 已知类型缺少 `flipClock` 对象退出 1
- 已知类型缺少 `text` 对象退出 1
- 已知类型字段类型错误退出 1
- 文本字号超出范围退出 1
- `activeSceneId` 不存在退出 1
- 无效 JSON 退出 1
- JSON Schema Draft 2020-12 校验器对同一批样本的接受/拒绝结果符合预期
- `dotnet build QuietScreen.sln -c Release`：0 错误
- `dotnet test QuietScreen.sln -c Release`：Core 45 个、Rendering 13 个，
  共 58 个测试全部通过
- `build.ps1`：自包含发布、`preview.png` 和 `静屏-Windows.zip` 成功生成
- 发布版引擎 `--render` 输出 1280×720 PNG
- 发布版设置端从 `Settings` 目录启动同级引擎；关闭设置后后台引擎继续运行
- 设置端使用 WinUI 3 与 Windows App SDK 2.7，自包含发布，不要求另装运行时
- 设置端预览来自真实引擎 `--render` 快照，缩略图 320×180，主预览 1280×720
- 设置端单实例，第二个实例会激活已运行窗口
- 后台引擎托盘左键打开设置，右键菜单提供打开屏保、打开屏保设置、退出应用
- 发布包包含 WinUI 必需的 `.xbf`/`.pri` 资源；这是当前技术栈的预期文件
- 设置端自行绘制标题栏和窗口按钮，底层仍是原生 DWM 顶层窗口

仍需人工验收：

- Windows 11
- 多显示器、混合 DPI、125%/150% 缩放
- 空闲自动全屏、立即全屏和输入退出
- 登录启动注册表项的长期行为
- SMTC 媒体标题、歌手、封面和播放状态

这些剩余项不影响当前构建、测试与发布结果，但在标记“完整人工验收通过”
之前仍需在目标机器上逐一检查。

## 2. 产品定义

静屏是一个 Windows 全屏展示应用，不是传统 `.scr` 屏保：

- 双击主程序打开设置并启动后台引擎。
- 引擎可以按空闲时间自动全屏，也可以从设置页立即全屏。
- 全屏窗口由应用自己创建，不修改 Windows 屏幕保护程序配置。
- 当前支持翻页时钟和文字留言两类场景。
- 内容库、当前场景和设置保存在同一个 JSON 文件中。
- 登录启动只写入当前用户 `HKCU` 的 `Run` 项。

产品行为：

- 翻页时钟：24 小时制 `HH:mm`、翻页动画、纸纹、阴影、媒体信息、夜间
  调暗。
- 文字留言：彩色表情、标题、说明、三项独立字号、响应式布局。
- 场景库：新建、编辑、复制、删除、设为当前。
- 设置：空闲自动全屏、1–720 分钟、登录启动、在所有显示器上显示屏保，关闭时
  可展开、刷新并手动保存至少一台显示器；颜色模式使用“跟随系统/浅色/深色”预览卡，
  主题色可行内展开选择“跟随系统颜色”或“手动”，支持预设色和自定义取色；侧边栏收起；
  打开屏保快捷键；鼠标移动/关闭按钮/任意点击；键盘退出开关、行内展开的任意按键/快捷键关闭
  单选与单键或组合键录入；
  延时变暗；Windows 系统息屏（交流电/电池分别设置，无电池设备隐藏电池选项）。
- 运行时：SMTC 媒体信息、空闲检测、输入退出、多显示器、单实例。
- 后台驻留：通知区域图标；左键打开设置，右键打开屏保、设置或退出应用。
  右键菜单使用自绘 Fluent 浮层，不使用 WinForms 默认菜单。
- 命令行：`--background`、`--preview`、`--render`、`--time`、
  `--sample-media`。

## 3. 解决方案结构

```text
LeaveScreen/
├─ QuietScreen.sln
├─ global.json
├─ Directory.Build.props
├─ build.ps1
├─ build-installer.ps1
├─ installer/
│  ├─ QuietScreen.iss
│  └─ ChineseSimplified.isl
├─ schema/
│  └─ library.schema.json
├─ validate-library.ps1
├─ src/
│  ├─ QuietScreen.Core/
│  │  ├─ QuietScreen.Core.csproj
│  │  ├─ SceneModels.cs
│  │  ├─ SceneText.cs
│  │  ├─ SceneValidation.cs
│  │  ├─ SceneLibraryStore.cs
│  │  └─ RuntimeContract.cs
│  ├─ QuietScreen.Rendering/
│  │  ├─ QuietScreen.Rendering.csproj
│  │  ├─ SceneViewFactory.cs
│  │  ├─ FlipClockView.cs
│  │  ├─ TextSceneView.cs
│  │  ├─ FlipCard.cs
│  │  ├─ MediaSessionService.cs
│  │  ├─ MediaSnapshot.cs
│  │  ├─ MediaNowLine.cs
│  │  ├─ ColorEmojiView.cs
│  │  ├─ ColorEmojiRenderer.cs
│  │  ├─ PaperTexture.cs
│  │  ├─ Theme.cs
│  │  └─ AssemblyInfo.cs
│  └─ QuietScreen.Engine/
│     ├─ QuietScreen.Engine.csproj
│     ├─ Program.cs
│     ├─ IdleMonitor.cs
│     ├─ ScreensaverController.cs
│     ├─ FullscreenWindow.cs
│     ├─ NativeMethods.cs
│     ├─ SingleInstance.cs
│     ├─ SettingsLauncher.cs
│     ├─ TrayIconService.cs
│     ├─ TrayMenuWindow.cs
│     └─ DiagnosticsLog.cs
├─ settings-app/
│  └─ QuietScreen.Settings/
│     ├─ QuietScreen.Settings.csproj
│     ├─ Services/
│     ├─ ViewModels/
│     ├─ Views/
│     └─ Assets/
├─ tests/
│  ├─ QuietScreen.Core.Tests/
│  └─ QuietScreen.Rendering.Tests/
├─ docs/
└─ assets/
```

目标框架：

- `QuietScreen.Core`、`QuietScreen.Core.Tests`：`net10.0`
- `QuietScreen.Rendering`、`QuietScreen.Engine`、
  `QuietScreen.Settings`、`QuietScreen.Rendering.Tests`：
  `net10.0-windows10.0.19041.0`

项目依赖：

```text
QuietScreen.Engine   -> QuietScreen.Rendering -> QuietScreen.Core
QuietScreen.Settings -> QuietScreen.Core
QuietScreen.Core.Tests      -> QuietScreen.Core
QuietScreen.Rendering.Tests -> QuietScreen.Rendering -> QuietScreen.Core
```

约束：

- `Core` 不引用 WPF 或 WinUI。
- `Rendering` 只引用 WPF 和 `Core`。
- `Engine` 不引用 `Settings`。
- `Settings` 不引用 `Engine`。
- `Settings` 不引用 WPF 或 `Rendering`。
- 两个应用共享 `Core`，但不通过项目引用连接。
- 设置端和引擎使用同一套场景模型、校验和 JSON 读写。
- 设置端通过启动引擎 CLI 生成预览快照，不维护第二套场景渲染实现。
- 设置端在深色界面使用可原位更新的强调色画刷；浅色界面保留 WinUI 原生资源。
  跟随系统时使用 Windows 当前主题色。仅颜色模式变化会修改 `RequestedTheme`，
  选择主题色时不切换深浅色模式。
- 设置端的系统息屏通过 `powrprof.dll` 读写当前电源计划的显示关闭超时
  （`PowerRead/WriteACValueIndex`、`PowerRead/WriteDCValueIndex`、
  `PowerSetActiveScheme`），不经过注册表拼写电源 GUID，也不写入
  `library.json`；电池是否存在由 `GetSystemPowerStatus` 判断。
- 引擎使用 WPF、设置端使用 WinUI 3，是有意的双 UI 技术栈；两端仍共享
  `.NET 10` 运行时和 `Core` 数据契约。

## 4. 两个可执行文件

```text
outputs\QuietScreen\
  静屏.exe
  Settings\
    静屏设置.exe
```

保留两个 EXE 的原因：

- 引擎需要独立驻留，设置关闭后仍继续监听空闲。
- 设置窗口崩溃不应导致后台引擎退出。
- 引擎不需要加载设置页和服务。
- 现有命令行、互斥体和用户行为保持兼容。

设置端通过 `AppContext.BaseDirectory` 的父目录查找 `静屏.exe`。部署时
设置端文件必须位于 `Settings` 子目录，不能平铺到引擎目录。

## 5. Core 契约

### 5.1 场景模型

`src/QuietScreen.Core/SceneModels.cs` 定义：

```text
SceneLibrary
SceneDefinition
FlipClockScene
TextScene
BehaviorSettings
```

场景公共字段：

- `id`：GUID 字符串
- `name`：非空，最长 80 个字符
- `type`：`flipClock` 或 `text` 为已知类型
- `createdAt`、`updatedAt`：ISO 8601 时间

已知类型必须存在对应的 `flipClock` 或 `text` 对象。对象内部字段可省略：

- `flipClock` 内三个布尔字段存在时必须是布尔值
- `text` 内六个字段存在时严格校验类型、长度和范围
- `behavior` 内字段存在时严格校验类型和范围
- 空对象 `flipClock: {}`、`text: {}`、`behavior: {}` 合法
- `behavior.accentColor` 必须是 `system` 或 `#RRGGBB`，只影响设置端外观

### 5.2 可空字段语义

可空布尔使用 `bool?` 和 `JsonIgnoreCondition.WhenWritingNull`：

| 字段 | 缺失时运行时值 | 显式 `false` |
|---|---|---|
| `flipClock.animateFlips` | `true` | 保留 `false` |
| `flipClock.showMedia` | `true` | 保留 `false` |
| `flipClock.dimAtNight` | `false` | 保留 `false` |
| `behavior.idleEnabled` | `true` | 保留 `false` |
| `behavior.showOnAllMonitors` | `true` | 保留 `false` |

设置页的“系统息屏”不写入场景库，而是直接读写 Windows 电源计划的显示关闭
超时；这样不会在 `library.json` 中保存可变化的系统状态，也避免把“永不”和
“0 分钟”混淆。缺失值在保存后仍保持缺失，不会被无条件补写成默认值。显式
`false` 与缺失必须区分。

非可空字段的运行时修复：

- `behavior.idleMinutes` 缺失或非正数时归一化为 `10`
- `behavior.startAtLogin` 缺失时按 `false` 读取
- `text` 文本字段缺失时按空字符串读取
- `text` 字号比例缺失时按 `1.0` 读取

### 5.3 JSON 和未知数据

统一使用 `System.Text.Json`：

- `[JsonPropertyName]` 固定外部字段名。
- 根对象、场景、`flipClock`、`text`、`behavior` 每一层都使用
  `[JsonExtensionData]`。
- 未知字段原样保留。
- 未知场景类型保留原始内容，但不能成为当前场景。
- `version` 保持 `1`。

未知类型语义：

- 未知类型是“有效但不可激活”。
- 设置端显示但不可编辑、复制或设为当前。
- 引擎不渲染未知类型。
- `activeSceneId` 指向未知类型时，运行时回退到最近更新的已知场景；
  没有已知场景时创建默认翻页时钟。
- 外部契约对未知类型给出 `[WARN]`，不拒绝整个库。

### 5.4 存储和恢复

默认路径：

```text
%LOCALAPPDATA%\QuietScreen\library.json
```

覆盖变量：

```text
QUIET_SCREEN_LIBRARY
```

后台引擎每五秒读取一次。

保存流程：

1. 在目标文件同目录创建临时文件。
2. 使用 UTF-8 写出缩进 JSON，并执行 Flush。
3. 目标存在时优先 `File.Replace`，否则使用 `File.Move`。
4. 任意步骤失败时清理临时文件，原文件保持不变。

读取失败时：

- 返回默认库并记录错误。
- 尝试创建 `library.invalid-*.json` 备份。
- 不在加载阶段直接覆盖无法解析的原文件。

加载时需要归一化或修复时：

- 返回修复后的内存库并标记 `Repaired`。
- 保存前尝试创建 `library.repair-*.json` 备份。
- 备份文件名包含内容哈希；同一内容重复读取时复用已有备份，避免引擎
  五秒轮询造成无限备份。

顶层 `version`、`activeSceneId`、`scenes`、`behavior` 缺失会导致读取
失败并进入备份/默认库路径，而不是被构造函数默认值掩盖。场景
`type` 缺失、空白或已知类型缺少对应对象同样视为无效输入。未知类型
按原始字符串精确判断，`" text "` 不会被归一化为已知 `text`。

首次建库使用 `Local\QuietScreen.Library` 互斥体避免设置端和引擎并发
覆盖。旧配置迁移保留：

```text
%LOCALAPPDATA%\NightFlipClock\settings.json
%LOCALAPPDATA%\QuietScreenSaver\settings.json
```

## 6. 外部格式规范

`schema/library.schema.json`：

- `version` 固定为 `1`
- 顶层要求 `version`、`activeSceneId`、`scenes` 和 `behavior` 对象
- 场景公共字段必填
- 已知类型必须有对应 `flipClock` 或 `text` 对象
- 对象内部字段可选，存在时严格校验
- 未知 `type` 有效，但不能激活
- 所有对象保持 `additionalProperties: true`

标准 JSON Schema 无法表达 `activeSceneId` 与 `scenes[]` 的跨数组引用，
因此以下语义由 `validate-library.ps1` 补充：

- `activeSceneId` 不存在：`[ERROR]`，退出 1
- `activeSceneId` 指向未知类型：`[WARN]`，退出 0，并说明回退规则

`validate-library.ps1`：

- 兼容 Windows PowerShell 5.1
- 独立运行，不加载 `Core` 或其它程序集
- 输出 UTF-8
- 输出文件路径、场景数、警告数和错误数
- 合法库或只有警告的库退出 0
- 解析、结构、类型或范围错误退出 1

## 7. 渲染与预览

`QuietScreen.Rendering` 包含：

- 翻页时钟布局和动画
- 文字场景和响应式布局
- 彩色表情渲染
- 媒体行、封面和播放状态
- 纸纹、主题和阴影
- `SceneViewFactory`

引擎通过工厂创建视图：

```csharp
FrameworkElement view = SceneViewFactory.Create(scene, media);
```

设置端不引用 WPF，也不能在 WinUI 视觉树中嵌入 WPF `FrameworkElement`。
设置端通过以下流程获得真实预览：

1. 将当前场景或未保存草稿交给引擎 `--render`。
2. 引擎使用相同的 `SceneViewFactory` 渲染 PNG。
3. WinUI 使用原生 `Image` 显示 PNG 快照。
4. 编辑器草稿写入 `%TEMP%` 下的单场景 library，并通过
   `QUIET_SCREEN_LIBRARY` 交给引擎。

缩略图为 320×180，主预览和编辑预览为 1280×720。请求串行执行、可取消、
30 秒超时；生成期间显示 WinUI `ProgressRing`。设置端不维护独立的时钟、
文字或自制预览实现。

`SceneViewFactory` 对未知类型抛出异常；调用方必须在调用前检查
`SceneLibrary.IsKnownType`，保证未知类型不会被渲染。

## 8. 引擎

项目：`src/QuietScreen.Engine/QuietScreen.Engine.csproj`

- `net10.0-windows10.0.19041.0`
- `UseWPF=true`
- `UseWindowsForms=true`（仅用于系统托盘 `NotifyIcon`）
- `OutputType=WinExe`
- `AssemblyName=静屏`
- `RuntimeIdentifier=win-x64`
- 自包含、非单文件、非裁剪
- 保留 `app.manifest`、纸纹嵌入资源和应用图标

必须保留：

- `--background`：只运行后台引擎。
- `--preview`：立即全屏当前场景。
- `--render`：输出 PNG。
- `--time`、`--sample-media`：渲染辅助参数。
- 五秒重读场景库。
- 设置页打开时不自动抢占画面。
- 在所有显示器上显示屏保，或按 `behavior.monitorIds` 选择一台或多台显示器；
  选择为空或没有匹配当前显示器时回退到主屏。
  首选全屏窗口为匹配结果中的主屏，主屏不在其中时改用首台选中的显示器。
- 500 ms 输入缓冲和输入退出；缓冲期内持续刷新鼠标/输入基线。
- 低级键盘钩子处理全屏期间的键盘退出；前台窗口的 `PreviewKeyDown` 提供兜底。
  快捷键关闭支持单键及带修饰键的组合键，组合键要求修饰键完全匹配。
- `Local\QuietScreen.Engine`、`Local\QuietScreen.Settings`、
  `Local\QuietScreen.Presentation`、`Local\QuietScreen.Library` 互斥体。
- HKCU 登录启动项。
- 通知区域驻留：`--background` 和交互模式显示托盘图标，
  `--preview`/`--render` 不显示。
- 托盘左键打开或唤醒设置；右键菜单为“打开屏保”“打开屏保设置”“退出应用”，
  使用自绘 Fluent 浮层，不使用 WinForms 默认菜单。菜单打开时首项不预先
  高亮；键盘导航时才显示焦点背景。该菜单是短时浮层，使用透明背景绘制
  圆角和阴影；此处的 `AllowsTransparency` 不涉及设置主窗口的 DWM 行为。
- 托盘“打开屏保”为手动操作，不受空闲开关和设置窗口打开状态限制，
  但仍遵守 `Local\QuietScreen.Presentation` 互斥体和场景库校验。
- 托盘“退出应用”关闭当前全屏、向设置窗口发送 `CloseMainWindow`，
  然后释放托盘并关闭后台引擎。
- 不创建 `.scr`，不修改 Windows 屏保注册表。

## 9. 设置端

项目：`settings-app/QuietScreen.Settings/QuietScreen.Settings.csproj`

- `net10.0-windows10.0.19041.0`
- WinUI 3 / `UseWinUI=true`
- `Microsoft.WindowsAppSDK.WinUI` 2.7.0
- `Microsoft.Windows.SDK.BuildTools` 10.0.26100.9457
- `WindowsPackageType=None`
- `WindowsAppSDKSelfContained=true`
- `OutputType=WinExe`
- `AssemblyName=静屏设置`
- `win-x64`
- 自包含、非单文件、非裁剪

现有代码分层：

- `App.xaml.cs`：生命周期、单实例、激活事件和启动
- `MainWindow`：自绘 WinUI 标题栏、NavigationView 和自定义窗口按钮
- `Services/`：场景库、引擎运行、预览快照、对话框和诊断
- `ViewModels/`：场景卡片、编辑器草稿和展示文本
- `Views/`：屏幕保护、屏保库、设置和场景编辑页面

设置端必须：

- 使用 `Core` 的场景模型、校验和保存。
- 只引用 `Core`，不引用 WPF 或 `Rendering`。
- 通过 `EngineRuntimeService` 启动 `--preview` 和 `--background`。
- 使用真正的 WinUI 3 控件：`NavigationView`、`Expander`、`ListView`、`TextBox`、
  `NumberBox`、`ToggleSwitch`、`ContentDialog`、`InfoBar`、
  `ProgressRing` 等；不引入第三方 UI 替代控件。
- 使用 `PreviewSnapshotService` 调用真实引擎 `--render` 生成预览快照。
  首页预览等比居中，侧栏变化时根据视口大小平滑缩放，不重新渲染场景。
- 启动时无条件确保 `静屏.exe --background` 正在运行，保证关闭设置后
  仍有托盘驻留。
- 使用命名激活事件 `Local\QuietScreen.Settings.Activate` 实现单实例唤醒，
  第二个实例不弹错误框并退出。
- 保留键盘焦点、可访问性和系统浅色/深色主题适配。
- 自行设计 WinUI 客户区标题栏和最小化、最大化/还原、关闭按钮。通过
  `OverlappedPresenter.SetBorderAndTitleBar(true, false)` 移除系统标题栏/
  caption buttons，保留原生边框、缩放和 DWM 动画；不使用
  `WS_EX_LAYERED`、`AllowsTransparency` 或假窗口动画。
- 标题栏通过 `WM_NCLBUTTONDOWN`/`HTCAPTION` 拖动，双击自行切换最大化；
  窗口按钮调用 `Minimize`、`Maximize`、`Restore` 和 `Close`。
- 不维护第二套场景格式或预览实现。

设置端实际 UI 入口和页面完成度以该目录当前代码和构建结果为准；
`docs/TECHNICAL_PLAN.md` 不替代构建验证。

## 10. 构建和发布

前提：

- Windows 10/11 x64
- 系统 .NET 10 SDK x64
- `dotnet` 位于 `PATH`，或安装在 `C:\Program Files\dotnet`
- 未打包 WinUI 设置端要求 Microsoft Visual C++ 2015-2022 x64 运行库
- 生成安装程序时需要 Inno Setup 6.3+ 的 `ISCC.exe`

```powershell
dotnet --list-sdks
dotnet build QuietScreen.sln -c Release
dotnet test QuietScreen.sln -c Release
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

`build.ps1`：

- 只使用系统 `dotnet`。
- `dotnet publish` 引擎。
- `dotnet publish` 设置端，并传入 `WindowsAppSDKSelfContained=true`。
- 校验 `Settings\静屏设置.pri` 存在；它是 WinUI 必需资源，不能过滤。
- 复制文档、schema、校验脚本和第三方许可。
- 默认生成 `preview.png`；`-NoPreview` 跳过。预览渲染通过
  `QUIET_SCREEN_LIBRARY` 使用 `build\preview-library.json`，不会读取或修改
  用户真实场景库。
- 生成 ZIP。
- 支持 `-Run`。

单独发布引擎：

```powershell
dotnet publish .\src\QuietScreen.Engine\QuietScreen.Engine.csproj `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=false `
    -p:PublishTrimmed=false `
    -o .\build\engine-publish
```

单独发布设置端：

```powershell
dotnet publish .\settings-app\QuietScreen.Settings\QuietScreen.Settings.csproj `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=false `
    -p:PublishTrimmed=false `
    -p:WindowsAppSDKSelfContained=true `
    -o .\build\settings-publish
```

最终输出：

```text
outputs\QuietScreen\
  静屏.exe
  Settings\静屏设置.exe
  Settings\静屏设置.pri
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

安装程序（可选）：

```powershell
powershell -ExecutionPolicy Bypass -File .\build-installer.ps1
```

- `build-installer.ps1` 默认先调用 `build.ps1`，再编译
  `installer\QuietScreen.iss`；`-SkipBuild` 复用现有发布目录。
- `Directory.Build.props` 集中定义发布版本、渠道和内部构建号；文件版本使用
  `主版本.次版本.修订号.构建号`，两个应用的清单与文件版本同步。
  安装器可通过 `-Version` 覆盖发布版本名称；
  `-IsccPath` 或环境变量 `ISCC` 可指定 Inno Setup 编译器。
- 安装包按当前用户安装到 `%LOCALAPPDATA%\Programs\QuietScreen`，
  不请求管理员权限（也可在命令行用 `/ALLUSERS` 切换到管理员安装）。
- 安装器不写登录启动项；登录启动由设置页统一管理，避免与
  `library.json` 中的 `behavior.startAtLogin` 状态不一致。
- 安装前检查 VC++ 2015-2022 x64 运行库；缺失时提示官方下载并退出。
- 卸载默认保留 `%LOCALAPPDATA%\QuietScreen` 场景库与日志，确认后才删除；
  安装/卸载前通过 `taskkill` 结束正在运行的引擎和设置进程。
- 输出 `outputs\静屏-安装程序-<版本>.exe` 与同名 `.sha256` 文件。

## 11. 测试

自动化：

- `tests/QuietScreen.Core.Tests`
  - 合法库解析和序列化
  - 未知字段保留
  - 未知场景类型保留但不能激活
  - 活动场景回退到最近更新的已知场景
  - 可空布尔缺失和显式 `false`
  - 文本长度、字号和行为范围归一化
  - 旧配置迁移
  - 原子保存失败保留原文件
  - `QUIET_SCREEN_LIBRARY` 临时路径
- `tests/QuietScreen.Rendering.Tests`
  - STA 线程创建真实 `FlipClockView` 和 `TextSceneView`
  - 设置端和引擎使用同一 `SceneViewFactory`
  - 1280×720、800×450、480×800、1280×320 渲染
  - 更新视图后像素结果变化

外部契约：

- `validate-library.ps1` 合法样本
- 未知类型警告
- 活动场景未知警告
- `flipClock: {}`
- `text: {}`
- `behavior` 缺可空布尔
- 已知类型缺对象错误
- 字段类型错误
- 范围错误
- `activeSceneId` 不存在错误
- 无效 JSON 错误
- JSON Schema 接受/拒绝结果与样本预期一致

运行时手工验收：

- `--preview`、`--background` 启动和退出
- 空闲启动
- 多显示器和混合 DPI
- 输入退出
- SMTC 标题、歌手、封面和播放状态
- 设置端新建、编辑、复制、删除、设为当前

所有使用场景库的自动化和手工测试都应指向临时路径，不得修改用户真实
场景库。

## 12. 后续验证清单

已完成并记录：

1. `dotnet build QuietScreen.sln -c Release`
2. `dotnet test QuietScreen.sln -c Release`
3. `build.ps1` 完整发布、`preview.png` 和 ZIP 结构检查
4. 发布版引擎 `--render` 与 `--background` 冒烟
5. 设置端启动、引擎启动链和原生窗口样式检查
6. 现有用户场景库和未知字段/未知类型兼容

仍需人工验收：

1. `--preview` 和 500 ms 输入退出
2. 空闲自动全屏
3. 多显示器和混合 DPI
4. 登录启动项长期行为
5. 实际 SMTC 媒体信息
6. Windows 11 运行

剩余人工项完成前，不宣称完整验收通过。
