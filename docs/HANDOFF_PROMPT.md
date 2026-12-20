# 静屏开发交接

仓库：`E:\MyDevApp\LeaveScreen`

开始工作前先阅读：

1. `AGENTS.md`
2. `docs/TECHNICAL_PLAN.md`
3. `README.md`
4. `SCENE_FORMAT.md`
5. `AUTHORING.md`
6. `schema/library.schema.json`
7. `build.ps1`
8. `settings-app/BUILD.md`

如代码与文档不一致，以用户最新决策和 `docs/TECHNICAL_PLAN.md` 为准，
并同步修正文档。

## 产品

“静屏”是 Windows 全屏展示应用，不是传统 `.scr` 屏保。

- `静屏.exe`：WPF 引擎、空闲监听、立即全屏、多显示器、输入退出、
  系统托盘驻留。
- `Settings\静屏设置.exe`：WinUI 3 设置端、场景库、编辑、设置。
- 两个 EXE 独立进程，共享 `QuietScreen.Core`；设置端通过引擎 CLI 生成
  真实预览快照，不引用 `QuietScreen.Rendering`。
- 不创建 `.scr`，不修改 Windows 屏幕保护程序注册表。

## 已定技术栈

- Windows-only，`.NET 10 LTS`。
- 引擎和渲染使用 WPF；设置端使用原生 WinUI 3 / Windows App SDK 2.7。
- 不使用 .NET 8、.NET Framework 4.8、SharpDX、WebView 或跨平台抽象。
- `Core` 不引用 WPF；`Rendering` 只引用 WPF 和 `Core`。
- 设置端 UI 必须是真正的 WinUI 3 控件，不保留 WPF 控件或自制 WPF
  风格替代品。
- 设置端预览通过 `静屏.exe --render` 生成 PNG，再在 WinUI `Image`
  中显示，不维护第二套场景渲染器。
- 设置窗口自行绘制标题栏和窗口按钮，但保留真正的 DWM 顶层窗口：
  `OverlappedPresenter.SetBorderAndTitleBar(true, false)`，
  最小化/最大化/还原/关闭使用 presenter，不手写窗口过渡动画。
- 后台引擎使用 `NotifyIcon` 驻留；左键打开设置，右键菜单提供打开屏保、
  打开屏保设置和退出应用。

依赖方向：

```text
Engine   -> Rendering -> Core
Settings -> Core
Core.Tests      -> Core
Rendering.Tests -> Rendering -> Core
```

## 项目和命令

```text
src/QuietScreen.Core
src/QuietScreen.Rendering
src/QuietScreen.Engine
settings-app/QuietScreen.Settings
tests/QuietScreen.Core.Tests
tests/QuietScreen.Rendering.Tests
```

```powershell
dotnet build QuietScreen.sln -c Release
dotnet test QuietScreen.sln -c Release
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

发布输出：

```text
outputs\QuietScreen\静屏.exe
outputs\QuietScreen\Settings\静屏设置.exe
outputs\静屏-Windows.zip
```

`build.ps1` 只使用系统 `dotnet`，保留 `-NoPreview` 和 `-Run`。

## 数据兼容

默认库：

```text
%LOCALAPPDATA%\QuietScreen\library.json
```

开发/测试必须使用 `QUIET_SCREEN_LIBRARY` 指向临时目录，禁止修改用户
真实库。

必须保持：

- `version: 1`、现有字段名、默认值、旧配置迁移。
- 根对象、场景、`flipClock`、`text`、`behavior` 各层未知字段。
- 未知场景类型原样保留，可作为数据保存，但不可激活、编辑、复制或渲染。
- `activeSceneId` 指向未知类型时回退到最近更新的已知场景。
- 可空布尔缺失与显式 `false` 的差异。
- `flipClock`、`text`、`behavior` 内部字段可省略，存在时严格校验类型、
  长度和范围。
- 顶层 `version`、`activeSceneId`、`scenes`、`behavior` 及场景 `type`
  是必需结构；已知类型必须存在对应对象。未知类型按原始字符串精确判断。
- 原子保存：同目录临时文件、Flush、`File.Replace`，失败保留原文件。
- 首次建库使用 `Local\QuietScreen.Library` 互斥体。
- 读取失败先创建 `.invalid-*` 备份；需要修复时创建 `.repair-*` 备份。
  备份按内容哈希去重，加载阶段不覆盖原文件。
- 未知类型即使携带同名但形状不同的 `text`/`flipClock` 负载，也必须
  原样保留，不能导致整库反序列化失败。

格式变更必须同步：

- `src/QuietScreen.Core/SceneModels.cs`
- `src/QuietScreen.Core/SceneDefinitionJsonConverter.cs`
- `src/QuietScreen.Core/SceneLibraryStore.cs`
- `src/QuietScreen.Core/SceneValidation.cs`
- `src/QuietScreen.Core/SceneText.cs`
- `src/QuietScreen.Rendering/SceneViewFactory.cs`
- `settings-app/QuietScreen.Settings/ViewModels/SceneEditorViewModel.cs`
- `settings-app/QuietScreen.Settings/Views/SceneEditorPage.xaml.cs`
- `settings-app/QuietScreen.Settings/Services/PreviewSnapshotService.cs`
- `schema/library.schema.json`
- `validate-library.ps1`
- 两个测试项目
- 根文档和技术方案

## 已通过验证

- `dotnet build QuietScreen.sln -c Release`：成功。
- `dotnet test QuietScreen.sln -c Release`：Core 45 个、Rendering 13 个，
  共 58 个测试通过。
- `build.ps1`：成功生成自包含发布目录、`preview.png` 和 ZIP。
- 发布版引擎 `--render` 输出有效 PNG。
- 发布版设置端能从 `Settings` 启动同级引擎；关闭设置后引擎继续运行。
- 设置端为 WinUI 3，自包含发布，不要求另装 Windows App SDK。
- 后台引擎启动后存在托盘基础设施；设置端单实例激活和关闭流程已验证。
- 当前用户真实场景库校验通过。
- ZIP 包含 WinUI 必需的 `.xbf`/`.pri` 资源；不包含旧 WPF 设置端运行时、
  SharpDX 或旧 WinUI 文件。

## 仍需人工验收

- Windows 11。
- 多显示器和混合 DPI，125%/150% 缩放。
- 空闲自动全屏、立即全屏、500 ms 输入缓冲和输入退出。
- 登录启动项长期行为。
- 实际 SMTC 媒体标题、歌手、封面和播放状态。

## 仓库约束

- 使用四个空格、跨行大括号、UTF-8。
- `src/QuietScreen.Core`、`Rendering`、`Engine` 保持 C# 5 语法兼容；
  Settings 和测试可以使用现代 C#；设置端使用 WinUI 3。
- 不修改 `vendor/` 二进制。
- 不添加版权或许可证头。
- 不提交 Git commit，除非用户明确要求。
- 修改文件使用 `apply_patch`。
