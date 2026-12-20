[CmdletBinding()]
param(
    [switch]$NoPreview,
    [switch]$Run
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version 2

try {
    [Console]::OutputEncoding = [System.Text.Encoding]::UTF8
}
catch {
}

$repoRoot = $PSScriptRoot
$projectRoot = $PSScriptRoot
$buildRoot = Join-Path $projectRoot "build"
$enginePublish = Join-Path $buildRoot "engine-publish"
$settingsPublish = Join-Path $buildRoot "settings-publish"
$outputRoot = Join-Path $projectRoot "outputs"
$outputDir = Join-Path $outputRoot "QuietScreen"
$settingsOutDir = Join-Path $outputDir "Settings"
$zipPath = Join-Path $outputRoot "静屏-Windows.zip"
$engineProject = Join-Path $projectRoot `
    "src\QuietScreen.Engine\QuietScreen.Engine.csproj"
$settingsProject = Join-Path $projectRoot `
    "settings-app\QuietScreen.Settings\QuietScreen.Settings.csproj"
$engineExe = Join-Path $outputDir "静屏.exe"
$settingsExe = Join-Path $settingsOutDir "静屏设置.exe"
$settingsPri = Join-Path $settingsOutDir "静屏设置.pri"

function Assert-SafeChildPath {
    param(
        [Parameter(Mandatory = $true)][string]$Parent,
        [Parameter(Mandatory = $true)][string]$Child
    )

    $parentFull = [System.IO.Path]::GetFullPath($Parent).TrimEnd(
        [System.IO.Path]::DirectorySeparatorChar,
        [System.IO.Path]::AltDirectorySeparatorChar
    )
    $childFull = [System.IO.Path]::GetFullPath($Child).TrimEnd(
        [System.IO.Path]::DirectorySeparatorChar,
        [System.IO.Path]::AltDirectorySeparatorChar
    )
    $prefix = $parentFull + [System.IO.Path]::DirectorySeparatorChar

    if (-not $childFull.StartsWith(
        $prefix,
        [System.StringComparison]::OrdinalIgnoreCase
    )) {
        throw "拒绝操作目标目录之外的路径: $childFull"
    }
}

function Reset-Directory {
    param(
        [Parameter(Mandatory = $true)][string]$Parent,
        [Parameter(Mandatory = $true)][string]$Path
    )

    Assert-SafeChildPath -Parent $Parent -Child $Path
    if (Test-Path -LiteralPath $Path) {
        Remove-Item -LiteralPath $Path -Recurse -Force
    }

    New-Item -ItemType Directory -Force -Path $Path | Out-Null
}

function Invoke-Dotnet {
    param([Parameter(Mandatory = $true)][string[]]$Arguments)

    Write-Host "dotnet $($Arguments -join ' ')"
    & $script:dotnet @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet 命令失败，退出码: $LASTEXITCODE"
    }
}

$dotnetCommand = Get-Command "dotnet.exe" -ErrorAction SilentlyContinue
if (-not $dotnetCommand) {
    $dotnetCommand = Get-Command "dotnet" -ErrorAction SilentlyContinue
}

$dotnet = $null
if ($dotnetCommand) {
    $dotnet = $dotnetCommand.Source
}

if (-not $dotnet) {
    $fallback = Join-Path $env:ProgramFiles "dotnet\dotnet.exe"
    if (Test-Path -LiteralPath $fallback) {
        $dotnet = $fallback
        Write-Host "PATH 中没有 dotnet，改用 $fallback"
    }
}

if (-not $dotnet) {
    throw "找不到系统 dotnet。请安装 .NET 10 SDK x64 并确认 C:\Program Files\dotnet 已在 PATH 中。"
}
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$env:DOTNET_NOLOGO = "1"

foreach ($required in @(
    $engineProject,
    $settingsProject,
    (Join-Path $projectRoot "assets\AppIcon.ico"),
    (Join-Path $projectRoot "README.md"),
    (Join-Path $projectRoot "SCENE_FORMAT.md"),
    (Join-Path $projectRoot "AUTHORING.md"),
    (Join-Path $projectRoot "validate-library.ps1"),
    (Join-Path $projectRoot "THIRD-PARTY-NOTICES.txt"),
    (Join-Path $projectRoot "schema\library.schema.json")
)) {
    if (-not (Test-Path -LiteralPath $required)) {
        throw "缺少构建依赖: $required"
    }
}

New-Item -ItemType Directory -Force -Path $outputRoot | Out-Null
Reset-Directory -Parent $projectRoot -Path $buildRoot
Reset-Directory -Parent $outputRoot -Path $outputDir
if (Test-Path -LiteralPath $zipPath) {
    Assert-SafeChildPath -Parent $outputRoot -Child $zipPath
    Remove-Item -LiteralPath $zipPath -Force
}

Write-Host "发布静屏引擎（.NET 10 / win-x64 / self-contained）..."
Invoke-Dotnet -Arguments @(
    "publish",
    $engineProject,
    "-c", "Release",
    "-r", "win-x64",
    "--self-contained", "true",
    "-p:PublishSingleFile=false",
    "-p:PublishTrimmed=false",
    "-o", $enginePublish
)

Write-Host "发布静屏设置（.NET 10 / WinUI 3 / win-x64 / self-contained）..."
Invoke-Dotnet -Arguments @(
    "publish",
    $settingsProject,
    "-c", "Release",
    "-r", "win-x64",
    "--self-contained", "true",
    "-p:PublishSingleFile=false",
    "-p:PublishTrimmed=false",
    "-p:WindowsAppSDKSelfContained=true",
    "-o", $settingsPublish
)

Copy-Item -Path (Join-Path $enginePublish "*") `
    -Destination $outputDir `
    -Recurse -Force
New-Item -ItemType Directory -Force -Path $settingsOutDir | Out-Null
Copy-Item -Path (Join-Path $settingsPublish "*") `
    -Destination $settingsOutDir `
    -Recurse -Force

if (-not (Test-Path -LiteralPath $engineExe)) {
    throw "发布输出中缺少静屏.exe: $engineExe"
}

if (-not (Test-Path -LiteralPath $settingsExe)) {
    throw "发布输出中缺少静屏设置.exe: $settingsExe"
}

if (-not (Test-Path -LiteralPath $settingsPri)) {
    throw "发布输出中缺少 WinUI 资源索引: $settingsPri"
}

Copy-Item -LiteralPath (Join-Path $projectRoot "assets\AppIcon.ico") `
    -Destination (Join-Path $outputDir "AppIcon.ico") `
    -Force

$installerSource = Join-Path $projectRoot "install.ps1"
if (Test-Path -LiteralPath $installerSource) {
    Copy-Item -LiteralPath $installerSource `
        -Destination (Join-Path $outputDir "安装静屏.ps1") `
        -Force
}

foreach ($name in @(
    "README.md",
    "SCENE_FORMAT.md",
    "AUTHORING.md",
    "validate-library.ps1",
    "THIRD-PARTY-NOTICES.txt"
)) {
    Copy-Item -LiteralPath (Join-Path $projectRoot $name) `
        -Destination (Join-Path $outputDir $name) `
        -Force
}

Copy-Item -LiteralPath (Join-Path $projectRoot "schema") `
    -Destination $outputDir `
    -Recurse -Force

$nugetRoot = $env:NUGET_PACKAGES
if ([String]::IsNullOrWhiteSpace($nugetRoot)) {
    $nugetRoot = Join-Path $env:USERPROFILE ".nuget\packages"
}
$winuiPackage = Join-Path $nugetRoot `
    "microsoft.windowsappsdk.winui\2.7.0"
$winuiNotice = Join-Path $winuiPackage "NOTICE.txt"
$winuiLicense = Join-Path $winuiPackage "license.txt"
if (Test-Path -LiteralPath $winuiNotice) {
    Copy-Item -LiteralPath $winuiNotice `
        -Destination (Join-Path $outputDir "THIRD-PARTY-NOTICES-WinUI.txt") `
        -Force
}
if (Test-Path -LiteralPath $winuiLicense) {
    Copy-Item -LiteralPath $winuiLicense `
        -Destination (Join-Path $outputDir "LICENSE-WindowsAppSDK.txt") `
        -Force
}

if (-not $NoPreview) {
    Write-Host "生成场景预览..."
    $preview = Join-Path $outputDir "preview.png"
    $previewLibrary = Join-Path $buildRoot "preview-library.json"
    $previousLibrary = $env:QUIET_SCREEN_LIBRARY
    $env:QUIET_SCREEN_LIBRARY = $previewLibrary

    try {
        $render = Start-Process -FilePath $engineExe `
            -ArgumentList @(
                "--render",
                "`"$preview`"",
                "1280",
                "720"
            ) `
            -Wait -PassThru -WindowStyle Hidden
    }
    finally {
        if ([String]::IsNullOrEmpty($previousLibrary)) {
            Remove-Item Env:\QUIET_SCREEN_LIBRARY -ErrorAction SilentlyContinue
        }
        else {
            $env:QUIET_SCREEN_LIBRARY = $previousLibrary
        }
    }

    if ($render.ExitCode -ne 0 -or
        -not (Test-Path -LiteralPath $preview)) {
        throw "场景预览渲染失败，退出码: $($render.ExitCode)"
    }
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory(
    $outputDir,
    $zipPath,
    [System.IO.Compression.CompressionLevel]::Optimal,
    $false
)

$engineInfo = Get-Item -LiteralPath $engineExe
$settingsInfo = Get-Item -LiteralPath $settingsExe
$zipInfo = Get-Item -LiteralPath $zipPath

Write-Host ""
Write-Host "构建完成"
Write-Host ("  引擎: {0} ({1:N2} MB)" -f $engineExe, ($engineInfo.Length / 1MB))
Write-Host ("  设置: {0} ({1:N2} MB)" -f $settingsExe, ($settingsInfo.Length / 1MB))
Write-Host ("  压缩包: {0} ({1:N2} MB)" -f $zipPath, ($zipInfo.Length / 1MB))

if ($Run) {
    Start-Process -FilePath $engineExe
}
