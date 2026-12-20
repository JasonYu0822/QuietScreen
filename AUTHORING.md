# 场景编写流程

静屏把场景内容与展示行为分开。场景描述画面，行为控制什么时候全屏。
日常编辑使用设置页；批量维护或接入其他工具时使用场景库文件。

## 在设置页编写

### 1. 新建

在内容库选择新建，先选择模板：

- 翻页时钟模板
- 文字留言模板

输入场景名称后进入编辑器。

### 2. 编辑

翻页时钟模板编辑三项行为：

- 翻页动画
- 显示歌曲信息
- 夜间调暗

文字留言模板编辑四项内容：

- 表情
- 标题
- 说明文字
- 三项独立字号

设置端的概览页、内容库卡片和编辑器预览都不在设置进程中加载 WPF。
设置端通过 `PreviewSnapshotService` 调用引擎 `--render`，由引擎内的
`QuietScreen.Rendering.SceneViewFactory` 渲染出 PNG 快照，再显示在
WinUI `Image` 中。编辑器修改后经 450 ms 防抖重新生成快照，因此预览
始终来自真实引擎渲染，而不是静态图片或另一套近似实现。

### 3. 校验并保存

保存时统一校验名称、文本长度、字号范围和场景类型。空文本允许保存，
但不会在画面中显示。已知类型必须存在对应的 `flipClock` 或 `text`
对象；对象内部字段可省略，字段存在时必须符合 `SCENE_FORMAT.md` 的
类型和范围。

保存使用 Core 的原子保存：写入同目录临时文件，再替换目标文件。保存
失败时原文件保持不变。

### 4. 设为当前

保存后场景进入内容库。用户可以把任意已知类型场景设为当前场景。当前
场景是后台引擎和立即全屏使用的唯一内容来源。未知类型会保留在库中，
但不能编辑、复制或设为当前。

### 5. 全屏验收

从概览页点击立即全屏。静屏直接打开自己的全屏窗口，不经过 Windows
屏幕保护设置。输入后应立即退出，并保持后台空闲监听可用。

### 6. 持续修订

内容库支持编辑、复制和删除。删除当前场景后自动选择剩余场景中最近
更新的已知场景；如果没有剩余已知场景，则创建默认翻页时钟。

## 使用场景库文件

场景库默认位于：

```text
%LOCALAPPDATA%\QuietScreen\library.json
```

开发或测试时建议设置隔离路径，避免改动真实用户库：

```powershell
$env:QUIET_SCREEN_LIBRARY = Join-Path $env:TEMP "QuietScreen\library.json"
```

批量编写时建议先备份该文件，再按以下顺序操作：

1. 复制 `SCENE_FORMAT.md` 中的对应示例
2. 为每个场景生成新的 GUID，并填写创建与更新时间
3. 把 `activeSceneId` 指向一个存在的已知类型场景
4. 运行校验脚本
5. 在设置页执行立即全屏验收

```powershell
powershell -ExecutionPolicy Bypass -File .\validate-library.ps1 `
    -Path "$env:QUIET_SCREEN_LIBRARY"
```

校验脚本对合法库和只有未知类型警告的库退出 0；对缺失对象、字段类型、
范围错误和无效 `activeSceneId` 退出 1。后台引擎每五秒重新读取场景库，
手动写入后无需重启引擎。正在运行的全屏画面保持当前内容，下一次全屏
才使用新场景。

## 新增场景类型

扩展内容类型时按以下顺序处理，避免设置端、引擎和外部契约分叉。

1. 在 `src\QuietScreen.Core\SceneModels.cs` 增加场景模型、默认值和
   `SceneLibrary.IsKnownType` 判断；需要文本归一化时同步
   `src\QuietScreen.Core\SceneText.cs`
2. 在 `src\QuietScreen.Core\SceneValidation.cs` 增加类型专用校验，在
   `src\QuietScreen.Core\SceneLibraryStore.cs` 确认读写和未知字段保留
3. 在 `src\QuietScreen.Rendering` 增加真实 WPF 视图，并在
   `src\QuietScreen.Rendering\SceneViewFactory.cs` 注册创建与更新分支
4. 在 `settings-app\QuietScreen.Settings\ViewModels\SceneEditorViewModel.cs`
   和 `settings-app\QuietScreen.Settings\Views\SceneEditorPage.xaml.cs`
   中注册编辑字段；预览由
   `settings-app\QuietScreen.Settings\Services\PreviewSnapshotService.cs`
   调用引擎 `--render` 生成，不另写 WinUI 场景渲染器
5. 更新 `schema\library.schema.json`、`validate-library.ps1`、
   `SCENE_FORMAT.md` 和 `AUTHORING.md`
6. 在 `tests\QuietScreen.Core.Tests` 增加兼容性和校验测试，在
   `tests\QuietScreen.Rendering.Tests` 增加渲染冒烟测试
7. 运行 `dotnet build QuietScreen.sln -c Release` 和
   `dotnet test QuietScreen.sln -c Release`
8. 使用 `--render` 生成标准画面，再走一次立即全屏和空闲全屏验收

## 兼容性约束

- `Core`、`Rendering` 和 `Engine` 源码保持 C# 5 语法兼容；设置端和测试
  可以使用现代 C#，但不得把现代语法带入共享公共契约
- 新增字段必须有默认值，旧场景不填写时仍可渲染
- 已知类型必须存在类型对象，但对象内部字段可以省略
- 未知字段和未知类型必须保留，保存后不得丢失
- 未知类型不得激活、编辑、复制或渲染
- 未知字段、可空布尔和字段缺失语义以 `SCENE_FORMAT.md` 为准
