# 静屏场景格式

机器可读规范位于 `schema\library.schema.json`。手工修改场景库后，使用
独立脚本校验；脚本不依赖设置端、引擎或其它程序集。

```powershell
powershell -ExecutionPolicy Bypass -File .\validate-library.ps1 `
    -Path "$env:LOCALAPPDATA\QuietScreen\library.json"
```

## 文件位置

默认路径：

```text
%LOCALAPPDATA%\QuietScreen\library.json
```

开发或测试可通过环境变量 `QUIET_SCREEN_LIBRARY` 覆盖。后台引擎每五秒
读取一次该文件，设置端保存后无需重启引擎。

## 顶层结构

```json
{
  "version": 1,
  "activeSceneId": "11111111-1111-1111-1111-111111111111",
  "scenes": [
    {
      "id": "11111111-1111-1111-1111-111111111111",
      "name": "示例场景",
      "type": "flipClock",
      "createdAt": "2026-11-22T12:00:00+08:00",
      "updatedAt": "2026-11-22T12:00:00+08:00",
      "flipClock": {}
    }
  ],
  "behavior": {
    "idleEnabled": true,
    "idleMinutes": 10,
    "startAtLogin": false,
    "showOnAllMonitors": true
  }
}
```

顶层对象要求：

- `version` 固定为整数 `1`
- `activeSceneId` 是非空字符串，并应指向 `scenes` 中存在的场景
- `scenes` 是非空数组
- `behavior` 是对象；其字段按下方规则可选

所有层都允许未知字段。`System.Text.Json` 使用 `JsonExtensionData` 在
根对象、场景、`flipClock`、`text` 和 `behavior` 中保留这些字段。

## 公共场景字段

每个场景都必须包含：

- `id`：稳定的 GUID 字符串，不区分大小写唯一
- `name`：非空场景名称，最长 80 个字符
- `type`：非空类型字符串，当前内置 `flipClock` 和 `text`
- `createdAt`：ISO 8601 时间
- `updatedAt`：ISO 8601 时间

已知类型的场景还必须包含对应的 `flipClock` 或 `text` 对象。对象内部的
字段可省略；字段存在时按本文严格校验类型、长度和范围。

## 翻页时钟

```json
{
  "id": "11111111-1111-1111-1111-111111111111",
  "name": "夜间翻页钟",
  "type": "flipClock",
  "createdAt": "2026-11-22T12:00:00+08:00",
  "updatedAt": "2026-11-22T12:00:00+08:00",
  "flipClock": {
    "animateFlips": true,
    "showMedia": true,
    "dimAtNight": false
  }
}
```

`flipClock` 对象要求：

- 对象本身必须存在
- `animateFlips`、`showMedia`、`dimAtNight` 均可省略
- 字段存在时必须是布尔值
- 空对象 `"flipClock": {}` 合法

运行时缺省值：

- `animateFlips` 缺失时为 `true`
- `showMedia` 缺失时为 `true`
- `dimAtNight` 缺失时为 `false`

显式 `false` 与缺失不同，会覆盖对应默认值。保存时未填写的可空布尔
保持缺失，不会被自动补成默认值。

## 文字留言

```json
{
  "id": "22222222-2222-2222-2222-222222222222",
  "name": "吃饭留言",
  "type": "text",
  "createdAt": "2026-11-22T12:00:00+08:00",
  "updatedAt": "2026-11-22T12:00:00+08:00",
  "text": {
    "emoji": "🍚",
    "title": "这个人吃饭去了",
    "description": "没下班，没跑路，一会儿就回来。",
    "emojiScale": 1.0,
    "titleScale": 1.0,
    "descriptionScale": 1.0
  }
}
```

`text` 对象要求：

- 对象本身必须存在
- 六个字段均可省略
- `emoji`、`title`、`description` 存在时必须是字符串
- `emoji` 最长 32 个字符，`title` 最长 200 个字符，`description`
  最长 2000 个字符
- `emojiScale`、`titleScale`、`descriptionScale` 存在时必须是数字，
  范围为 0.65 到 1.75
- 空对象 `"text": {}` 合法

缺失的文本字段按空字符串读取，缺失的字号比例按 `1.0` 读取。

## 行为设置

```json
{
  "idleEnabled": true,
  "idleMinutes": 10,
  "startAtLogin": false,
  "showOnAllMonitors": true,
  "monitorIds": [
    "\\\\.\\DISPLAY1"
  ],
  "colorMode": "auto",
  "accentColor": "system",
  "openScreensaverShortcut": "Ctrl+Alt+L",
  "mouseCloseMode": "move",
  "keyboardCloseEnabled": true,
  "keyboardCloseMode": "any",
  "keyboardCloseKey": "Escape",
  "dimEnabled": false,
  "dimAfterMinutes": 10
}
```

`behavior` 对象必须存在，字段均可省略。字段存在时：

- `idleEnabled`、`startAtLogin`、`showOnAllMonitors` 必须是布尔值
- `monitorIds` 必须是字符串数组，每项为 1 到 128 个字符的显示器设备名；
  `showOnAllMonitors` 为 `true` 时不使用，为 `false` 时表示要显示屏保的
  显示器集合
- `idleMinutes` 必须是 1 到 720 之间的整数
- `colorMode` 必须是 `auto`、`light` 或 `dark`
- `accentColor` 必须是 `system`（跟随系统主题色）或 `#RRGGBB` 形式的
  十六进制颜色；手动主题色只应用到设置端的深色界面，不改变系统主题或场景画面
- `openScreensaverShortcut` 必须为空字符串，或包含至少一个修饰键
  （`Ctrl`、`Alt`、`Shift`、`Win`）和一个受支持的按键
- `mouseCloseMode` 必须是 `move`、`button` 或 `click`；`button` 表示移动
  鼠标不会退出，仅首选全屏窗口右下角的关闭按钮会退出；`click` 表示任意鼠标按键
  点击都会退出
- `keyboardCloseMode` 必须是 `any` 或 `key`
- `keyboardCloseEnabled` 必须是布尔值；`false` 时键盘输入不会关闭全屏，
  即使同时配置了 `keyboardCloseMode` 和 `keyboardCloseKey`
- `keyboardCloseKey` 支持单键（如 `Escape`、`F1`）或组合键（如
  `Ctrl+Shift+F1`）；组合键要求修饰键和主键均匹配
- `dimEnabled` 必须是布尔值
- `dimAfterMinutes` 必须是 1 到 120 之间的整数

运行时缺省值：

- `idleEnabled` 缺失时为 `true`
- `idleMinutes` 缺失或小于等于 0 时归一化为 `10`
- `startAtLogin` 缺失时为 `false`
- `showOnAllMonitors` 缺失时为 `true`
- `showOnAllMonitors` 为 `false` 且 `monitorIds` 缺失、为空或没有匹配到当前
  显示器时，回退到主屏
- `colorMode` 缺失或非法时为 `auto`
- `accentColor` 缺失或非法时为 `system`
- `openScreensaverShortcut` 缺失或非法时为空字符串（不注册快捷键）
- `mouseCloseMode` 缺失或非法时为 `move`
- `keyboardCloseMode` 缺失或非法时为 `any`
- `keyboardCloseEnabled` 缺失时为 `true`
- `keyboardCloseKey` 缺失或非法时为 `Escape`
- `dimEnabled` 缺失时为 `false`
- `dimAfterMinutes` 缺失或越界时归一化为 `10`

其中 `idleEnabled`、`showOnAllMonitors` 和 `keyboardCloseEnabled` 是可空
布尔，缺失状态在读写过程中保留。`monitorIds`、`colorMode`、`accentColor`、
快捷键、鼠标/键盘关闭方式、`keyboardCloseKey` 和变暗设置同样在缺失时保持缺失，
由运行时按上面的缺省值解释；
`startAtLogin` 和 `idleMinutes` 是非可空值，保存时会写出。

## 未知类型

未知 `type` 是有效但不可激活的数据：

- 场景仍需具备全部公共字段，`type` 必须是非空字符串
- 未知类型不需要 `flipClock` 或 `text` 对象
- 类型专属内容和任意未知字段原样保留
- 校验脚本对每个未知类型输出 `[WARN]`，退出码仍为 0
- 设置端显示未知类型但不能编辑、复制或设为当前场景
- 引擎和设置端都不会调用 `SceneViewFactory` 渲染未知类型

如果 `activeSceneId` 指向未知类型，校验脚本输出 `[WARN]`，说明运行时
不会激活它，而是回退到最近更新的已知场景；如果没有已知场景，则创建
默认翻页时钟。

未知字段和未知类型都可保存。校验警告不会阻止保存，只有 `[ERROR]` 会
导致退出码 1。

## 校验规则

`validate-library.ps1` 兼容 Windows PowerShell 5.1，独立运行，输出
UTF-8、文件路径、场景数、警告数和错误数。

退出码：

- `0`：合法库，或只有未知类型等可保存警告
- `1`：读取、解析或结构校验错误

结构规则：

- `version` 必须为 `1`
- `activeSceneId` 必须非空
- `activeSceneId` 不存在于 `scenes` 时为 `[ERROR]`
- `activeSceneId` 指向未知类型时为 `[WARN]`，并说明运行时回退
- `scenes` 必须是非空数组
- 场景 `id` 必须是 GUID，且不区分大小写唯一
- 场景名称不能为空，最长 80 个字符
- 时间字段必须是有效 ISO 8601 时间
- 已知类型必须存在对应 `flipClock` 或 `text` 对象
- 已知类型的可选字段只要存在，就必须通过类型、长度和范围校验
- 布尔值、字符串、数字类型必须与本文一致

`schema\library.schema.json` 无法表达 `activeSceneId` 与数组元素的跨
引用，因此“存在性”和“未知当前场景”的语义由校验脚本补充。脚本和
`Core` 的运行时校验都不作为第二套场景模型，只校验外部文件契约。

## 保存和恢复

Core 的保存流程：

1. 在目标文件同目录创建临时文件
2. 使用 UTF-8 写出缩进 JSON，并执行 Flush
3. 目标存在时优先 `File.Replace`，否则使用 `File.Move`
4. 任意步骤失败时清理临时文件，原文件保持不变

读取无法解析的场景库时，应用返回默认库并尝试创建
`library.invalid-*.json` 备份，不会在加载阶段直接覆盖原文件。加载时
需要归一化或修复的库会创建 `library.repair-*.json` 备份。备份文件名含
内容哈希，相同内容重复读取时复用已有备份，后台每五秒重读不会无限
堆积副本。

## 旧配置迁移

首次创建 `library.json` 时，静屏会读取两个旧设置文件并各生成一个场景：

```text
%LOCALAPPDATA%\NightFlipClock\settings.json
%LOCALAPPDATA%\QuietScreenSaver\settings.json
```

如果没有旧设置，则创建默认翻页时钟和默认文字留言两个场景。
