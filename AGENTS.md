# Repository Guidelines

静屏 is a Windows-only .NET 10 fullscreen display app (not a `.scr` screensaver).
UI text, logs, and docs are Chinese; keep new user-facing strings Chinese.

## Project layout and wiring

Dependency direction is strict:

```text
Engine -> Rendering -> Core
Settings -> Core
```

- `src/QuietScreen.Core/` (`net10.0`): scene models, validation, `System.Text.Json`
  persistence, legacy migration, `RuntimeContract.cs`. No WPF/WinUI references.
- `src/QuietScreen.Rendering/` (WPF): `SceneViewFactory` creates `FlipClockView`
  and `TextSceneView`; media, paper texture, theme, and emoji rendering live here.
  The WinUI settings app must never reference this project.
- `src/QuietScreen.Engine/` (WPF; Windows Forms is referenced only for
  `NotifyIcon` in `TrayIconService.cs` and monitor bounds in `TrayMenuWindow.cs` —
  the tray menu itself is a custom-drawn WPF window, not a WinForms menu): output
  is `静屏.exe`. `Program.cs` parses `--background|--preview|--render`; idle
  monitoring, fullscreen windows, input exit, tray, and settings launching are in
  the sibling classes.
- `settings-app/QuietScreen.Settings/`: WinUI 3 / Windows App SDK 2.7, output is
  `静屏设置.exe`. It renders previews by spawning the engine's `--render`
  command (`Services/PreviewSnapshotService.cs`) — never add a second renderer.
- `tests/QuietScreen.Core.Tests/` (JSON compatibility, migration, validation) and
  `tests/QuietScreen.Rendering.Tests/` (STA WPF rendering).
- `schema/library.schema.json` (Draft 2020-12), `assets/` (engine art),
  `vendor/` (unreferenced legacy binaries — do not edit).
- Namespaces: Core/Rendering/Engine use `QuietScreen`; the settings app uses
  `QuietScreenSettings`. Do not rename projects: runtime code looks up
  `静屏.exe` / `Settings\静屏设置.exe` by name (see `RuntimeContract.cs`), and
  `src/QuietScreen.Rendering/AssemblyInfo.cs` grants `InternalsVisibleTo` to the
  Chinese assembly names `静屏` and `静屏设置`.

## Build and test commands

Windows with the .NET 10 SDK x64. If `dotnet` is not on the shell's `PATH`, call
`& 'C:\Program Files\dotnet\dotnet.exe'` directly. There is no `nuget.config`; restore
uses the machine's default sources (Windows App SDK 2.7 packages are already in
the local NuGet cache here). `global.json` pins SDK `10.0.100` with
`rollForward: latestFeature` (currently resolves to 10.0.404); newer SDKs may be
installed — do not retarget the projects off .NET 10.

```powershell
dotnet build QuietScreen.sln -c Release
dotnet test QuietScreen.sln -c Release
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

- Single test / single project:
  `dotnet test tests\QuietScreen.Core.Tests -c Release --filter "FullyQualifiedName~RepairBackup"`
  (Rendering tests need the WPF test project and run via `StaTestRunner`).
- Do not build the settings project concurrently with a solution build: the
  WinUI XAML compiler writes shared files in `obj\`, producing
  `WMC9999: ... App.g.cs/output.json is being used by another process`.
- `build.ps1` publishes both self-contained `win-x64` apps, renders
  `preview.png`, and zips them. Note the script's output root is the repo's
  `outputs` directory (here `C:\LeaveScreen\outputs`), and its `build\`
  staging folders are wiped on every run. It fails if the settings publish lacks
  `静屏设置.pri` — `.pri`/`.xbf` are required WinUI resources, never filter them.
  Switches: `-NoPreview`, `-Run`. The preview render is pointed at
  `build\preview-library.json`, so it never touches the user's real library.
- `build-installer.ps1` (optional) calls `build.ps1` and compiles
  `installer\QuietScreen.iss` with Inno Setup 6.3+ (`ISCC.exe`), producing
  `outputs\静屏-安装程序-<version>.exe` and a `.sha256`. It installs per
  current user without elevation, closes running instances before install or
  uninstall, and preserves `%LOCALAPPDATA%\QuietScreen` unless the user confirms
  deletion. Switches: `-SkipBuild`, `-NoPreview`, `-Version`, `-IsccPath`.

## Runtime gotchas

- The unpackaged WinUI settings app requires the Microsoft Visual C++
  2015-2022 x64 runtime on the target machine; the installer checks for it and
  points to the official download when missing.
- Library path: `%LOCALAPPDATA%\QuietScreen\library.json`, overridable per
  process with `QUIET_SCREEN_LIBRARY`. The background engine re-reads it every
  five seconds. Always point tests and manual runs at a temporary library; never
  modify the user's real one.
- Settings locates the engine as `AppContext.BaseDirectory`'s parent +
  `静屏.exe`. Running the settings exe straight from its `bin\` folder therefore
  fails to find the engine — set `QUIET_SCREEN_ENGINE` to the engine path during
  development.
- Logs (the only way to see failures in these WinExe apps):
  `%LOCALAPPDATA%\QuietScreen\error.log` (engine) and
  `settings-error.log` (settings app) next to it.
- Engine modes: no arguments (`RunInteractive`) opens the settings window and then
  stays resident with a tray icon — it never returns; `--background` is tray-only.
  These coordinate through `Local\QuietScreen.Engine` / `.Settings` /
  `.Presentation`; `--preview` takes the presentation mutex (a second fullscreen
  run exits 0 silently) and `--render` takes none of them. Never add tray icons to
  preview/render modes, and reuse the constants in
  `src/QuietScreen.Core/RuntimeContract.cs` instead of new string literals. Manual
  runs leave a tray process and its mutexes behind (and the running exe blocks
  rebuilds) — kill `静屏.exe` before re-testing.
- Rendering CLI: `静屏.exe --render <png> <width> <height> [sceneId] [--time H:mm] [--sample-media]`.
  Errors exit non-zero (2 for bad arguments/unknown scene) and are only logged.

## Coding style

- Four spaces, braces on new lines, UTF-8, no copyright/license headers.
- `Core`, `Rendering`, and `Engine` set `LangVersion 5`: no string interpolation,
  no `?.`/`??=`/`nameof`, no auto-property initializers, no expression-bodied
  members, no `using` declarations. Settings and tests may use modern C#.
- Nullable and implicit usings are disabled in `Directory.Build.props` (tests
  re-enable them); keep production projects as they are.
- No formatter or linter is configured; match surrounding code.
- Settings UI uses real WinUI 3 controls, not WPF controls or imitations. The
  custom title bar is `OverlappedPresenter.SetBorderAndTitleBar(true, false)`
  over a normal DWM window, with minimize/maximize/restore/close handled by the
  presenter; no layered windows and no hand-written window transitions.

## Scene format and compatibility

Format or schema changes must stay synchronized across all of:

- `src/QuietScreen.Core/SceneModels.cs`
- `src/QuietScreen.Core/SceneDefinitionJsonConverter.cs` (manual per-type reader;
  unknown types must survive conflicting `flipClock`/`text` payload shapes)
- `src/QuietScreen.Core/SceneLibraryStore.cs`
- `src/QuietScreen.Core/SceneValidation.cs`
- `src/QuietScreen.Core/SceneText.cs`
- `src/QuietScreen.Rendering/SceneViewFactory.cs`
- `settings-app/QuietScreen.Settings/ViewModels/SceneEditorViewModel.cs`
- `settings-app/QuietScreen.Settings/Views/SceneEditorPage.xaml.cs`
- `settings-app/QuietScreen.Settings/Services/PreviewSnapshotService.cs`
- `schema/library.schema.json`
- `validate-library.ps1`
- `tests/QuietScreen.Core.Tests/SceneLibraryCompatibilityTests.cs`
- `tests/QuietScreen.Rendering.Tests/RenderingSmokeTests.cs`
- `README.md`, `SCENE_FORMAT.md`, `AUTHORING.md`, `docs/TECHNICAL_PLAN.md`

Invariants: `version` stays 1; root/scene/`flipClock`/`text`/`behavior` extension
data is preserved; new fields are optional with runtime defaults; known types
require their payload object but its fields may be omitted; unknown types are
valid data but cannot be activated, edited, copied, or rendered (active unknown
falls back to the most recently updated known scene); nullable booleans keep
missing-versus-explicit-`false`; saves are atomic (temp file + `File.Replace`) and
a corrupt or normalized-on-load library is backed up as
`library.invalid-<timestamp>-<hash>.json` / `library.repair-<timestamp>-<hash>.json`
(hash-deduplicated) without overwriting the original.

`validate-library.ps1` takes an explicit path (the env var only redirects the
apps), is Windows PowerShell 5.1 compatible, and exits 1 on errors / 0 with
warnings:

```powershell
powershell -ExecutionPolicy Bypass -File .\validate-library.ps1 `
    -Path "$env:TEMP\QuietScreen\library.json"
```

Never create `.scr` files or touch Windows screensaver registry settings; login
startup writes only `HKCU\...\Run\QuietScreen` as `"...静屏.exe" --background`.

## Testing expectations

- Behavior changes: `dotnet test QuietScreen.sln -c Release` (Core + STA WPF
  rendering suites; both run in seconds).
- Scene/schema/storage changes: the validator cases (legal input, unknown-type
  warning, active-unknown warning, missing required objects/fields, type errors,
  out-of-range values) plus tests.
- Render at 1280x720, 800x450, and 480x800; `TextScene` additionally covers
  1280x320. Flip clock tests inject a fixed time and sample media
  (`SetFixedTime`, `SetExternalMedia`) so PNGs are deterministic. Rendering tests
  must run on an STA thread; Core tests disable xUnit parallelization
  (process-wide env vars and temp libraries are shared).
- Manual runtime checks after engine changes: `--preview`, idle-triggered
  fullscreen on primary/all monitors, the three mouse close modes, keyboard close
  (including disabled), 500 ms startup input buffer, tray left-click/menu,
  global hotkey, delayed dimming, and `--render`.

## Docs and version control

- `docs/TECHNICAL_PLAN.md` is declared the single authoritative design; when code
  and prose disagree, verify the code and update the docs in the same change.
  `docs/HANDOFF_PROMPT.md` may contain stale paths and test counts.
- `settings-app/BUILD.md` holds the standalone settings publish command and the
  deployment layout; the settings exe must sit in a `Settings` folder beside the
  engine exe.
- This directory is not a Git repository. Do not init, commit, or push unless the
  user asks.
