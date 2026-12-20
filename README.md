# 静屏

当前版本：`0.2.0.preview`（内部构建号 `61128`）。

静屏是一个只面向 Windows 的全屏展示应用，内置翻页时钟和文字留言两类
场景，支持内容库、场景编辑、真实渲染预览、自有全屏、空闲启动和登录
启动。它不是传统 `.scr` 屏保，也不会修改 Windows 屏幕保护程序设置。

技术栈固定为 **Windows + .NET 10 LTS**：

- 引擎和场景渲染使用 WPF。
- 设置端使用 WinUI 3 / Windows App SDK 2.7。
- 两端共享 `QuietScreen.Core` 的场景模型、校验和 JSON 存储，不复制
  数据契约。

## 产品结构

- `静屏.exe` 渲染场景，处理空闲监听、立即全屏和输入退出。
- `Settings\静屏设置.exe` 管理内容库与设置。
- `library.json` 是设置端与渲染端唯一的内容来源。
- `QuietScreen.Core` 提供场景模型、校验、JSON 存储和运行时路径约定。
- `QuietScreen.Rendering` 提供共享的 WPF 场景视图和媒体信息控件。
- 设置端通过静屏引擎的 `--render` 生成真实场景快照，再在 WinUI `Image`
  中显示；不会重新实现翻页钟或文字场景。

两个可执行文件保持独立进程：关闭设置窗口不会停止后台引擎，设置窗口
打开期间后台引擎不会自动抢占画面。

设置端使用原生 WinUI 3 控件，并自行设计客户区标题栏和窗口按钮。窗口
仍是普通 DWM 顶层窗口，保留原生最小化、最大化、还原动画和边缘缩放；
不使用透明分层窗口或自行模拟系统动画。托盘右键菜单是短时浮层，使用
透明背景绘制圆角和阴影，不影响设置窗口的 DWM 行为。

## 后台驻留与托盘

后台引擎常驻通知区域，关闭设置窗口不会退出应用。

- 左键单击托盘图标：打开设置；设置已打开时会恢复并置前。
- 右键菜单：打开屏保、打开屏保设置、退出应用；菜单使用 Fluent/WinUI
  风格的自绘浮层，跟随系统浅色/深色主题。
- `--background` 和交互模式显示托盘图标；`--preview`、`--render`
  不创建托盘图标。

## 运行方式

- 双击 `静屏.exe` 打开设置并启动后台引擎
- `静屏.exe --background` 启动后台引擎、空闲监听和托盘图标
- `静屏.exe --preview` 立即展示当前场景
- `静屏.exe --render <path> <width> <height>` 渲染静态画面
- `静屏.exe --render <path> <width> <height> <sceneId>` 渲染指定场景

渲染附加参数：

- `--time 19:26` 固定翻页时钟时间
- `--sample-media` 使用示例歌曲信息

全屏状态按设置页的策略退出：鼠标可设为移动即退出、仅通过首选全屏窗口
右下角的关闭按钮退出，或任意鼠标按键点击即退出；键盘可设为任意键退出，
也可录入指定单键或组合键。关闭键盘退出后，键盘输入不会结束全屏。
启动后的前 500 毫秒用于稳定窗口和指针位置。

## 场景库

默认位置：

```text
%LOCALAPPDATA%\QuietScreen\library.json
```

开发、测试或迁移时可用环境变量 `QUIET_SCREEN_LIBRARY` 指定其他文件。
后台引擎每五秒重新读取场景库，设置页保存后无需重启引擎。

场景库使用 `System.Text.Json` 读写，并在根对象、场景、`flipClock`、
`text` 和 `behavior` 各层使用 `JsonExtensionData` 保留未知字段。未知
场景类型会原样保留，但不会成为当前场景；如果 `activeSceneId` 指向未知
类型，运行时回退到最近更新的已知场景。

保存使用同目录临时文件和原子替换。写入或替换失败时保留原文件并清理
临时文件；读取失败或需要兼容性修复时不会直接覆盖原场景库，而是尝试
保留 `.invalid-*` 或 `.repair-*` 备份。相同内容的备份会自动复用，避免
后台轮询不断产生重复文件。

场景格式见 `SCENE_FORMAT.md`，编写流程见 `AUTHORING.md`。机器规范位于
`schema\library.schema.json`，独立校验入口为 `validate-library.ps1`。

## 场景

翻页时钟：

- 深色卡纸纹理
- 数字水平与垂直居中
- 中缝翻页动画
- 右下角 SMTC 标题、歌手与圆角专辑封面
- 夜间调暗

文字留言：

- 彩色系统表情
- 标题与说明文字
- 三项独立字号比例
- 自适应横屏与窄屏

## 设置

- 空闲自动全屏
- 空闲分钟数 1 到 720
- 登录时启动
- 在所有显示器上显示屏保；关闭时可展开、刷新并勾选显示器，至少勾选一个才可保存
- 颜色模式通过“跟随系统 / 浅色 / 深色”预览卡片选择；主题色可在展开项内设为
  “跟随系统颜色”或“手动”，并选择预设色或在弹窗内自定义 `#RRGGBB` 颜色
- 侧边栏可收起，收起状态在下次打开时保留
- 打开屏保的全局快捷键可录入、取消或清除
- 鼠标（移动、关闭按钮或任意点击）和键盘的退出策略；键盘退出可整体关闭，
  展开后可单选“任意按键”或“快捷键关闭”；后者需要录入关闭按键或组合键
- 全屏显示一段时间后逐渐变暗；可设定 1 到 120 分钟
- 系统息屏：分别设置“接通电源时”和“使用电池时”的 Windows 关闭屏幕时间；
  设备没有电池（如台式机）时自动隐藏“使用电池时”选项

设置页打开期间后台引擎不会抢占画面。关闭设置后，空闲监听继续运行。
托盘菜单中的“打开屏保”是手动操作，不受空闲开关限制。托盘菜单中的
“退出应用”会关闭当前全屏和设置窗口，然后结束后台引擎。
登录启动只写入当前用户 `HKCU` 的 `Run` 项，不创建 `.scr`，也不修改
Windows 屏幕保护程序注册表。手动主题色只应用到设置端的深色界面，不改变系统主题。
系统息屏设置会写入当前 Windows 电源计划的显式关闭屏幕时间（交流电和使用
电池分别保存），相当于“电源和电池 → 屏幕和睡眠”中的关闭屏幕选项；它不创建
`.scr`，也不会触发静屏的全屏场景。全局快捷键和变暗设置在设置保存后无需重启
后台引擎即可生效。

## 构建与发布

需要 Windows 10/11 x64 和系统安装的 .NET 10 SDK x64。仓库只使用系统
`dotnet`，不依赖仓库外私有 SDK。

```powershell
dotnet --list-sdks
dotnet build QuietScreen.sln -c Release
dotnet test QuietScreen.sln -c Release
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

`build.ps1` 发布两个自包含 `win-x64` 应用。设置端同时自包含 Windows
App SDK 运行时，因此不需要单独安装 Windows App SDK。脚本默认渲染
`preview.png`，并生成：

- `outputs\QuietScreen\静屏.exe`
- `outputs\QuietScreen\Settings\静屏设置.exe`
- `outputs\静屏-Windows.zip`

使用 `-NoPreview` 可跳过预览图，使用 `-Run` 可在构建后启动引擎。设置端
单独发布和部署约定见 `settings-app\BUILD.md`。

### 生成安装程序

仓库内置 Inno Setup 打包脚本。先安装 Inno Setup 6.3 或更高版本（提供
`ISCC.exe`），然后在仓库根目录执行：

```powershell
powershell -ExecutionPolicy Bypass -File .\build-installer.ps1
```

脚本会调用 `build.ps1` 重新生成发布目录，再编译安装程序，输出
`outputs\静屏-安装程序-<版本>.exe` 和同名 `.sha256` 校验文件。使用
`-SkipBuild` 可复用已有发布目录，使用 `-IsccPath` 可指定编译器路径。

安装程序默认安装到当前用户的
`%LOCALAPPDATA%\Programs\QuietScreen`，不要求管理员权限；创建开始菜单
快捷方式和可选桌面快捷方式；登录启动仍由设置页的“登录时启动”开关管理。
设置端是未打包的 WinUI 3 应用，系统需要已安装 Microsoft Visual C++
2015-2022 x64 运行库；安装程序会检测并提示下载。
覆盖安装前会关闭正在运行的静屏；卸载时默认保留
`%LOCALAPPDATA%\QuietScreen` 中的场景库，只有确认后才会删除。安装包未使用
代码签名证书，从网络下载后首次运行可能出现 SmartScreen“未知发布者”提示。

## 开发结构

```text
src\QuietScreen.Core          net10.0 共享模型、存储、校验
src\QuietScreen.Rendering     net10.0-windows10.0.19041.0 / WPF 场景视图
src\QuietScreen.Engine        net10.0-windows10.0.19041.0 / WPF 引擎
settings-app\QuietScreen.Settings
                              net10.0-windows10.0.19041.0 / WinUI 3 设置端
tests\QuietScreen.Core.Tests
tests\QuietScreen.Rendering.Tests
```

`Core` 不引用 WPF 或 WinUI；`Rendering` 只引用 WPF 和 `Core`；引擎引用
`Rendering`，设置端只引用 `Core`。设置端通过引擎 CLI 生成预览快照，
两个应用不通过项目引用连接。
