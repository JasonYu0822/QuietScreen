[CmdletBinding()]
param(
    [switch]$SkipBuild,
    [switch]$NoPreview,
    [string]$Version,
    [string]$IsccPath
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version 2

try {
    [Console]::OutputEncoding = [System.Text.Encoding]::UTF8
}
catch {
}

$projectRoot = $PSScriptRoot
$outputRoot = Join-Path $projectRoot "outputs"
$appDir = Join-Path $outputRoot "QuietScreen"
$issPath = Join-Path $projectRoot "installer\QuietScreen.iss"
$versionProps = Join-Path $projectRoot "Directory.Build.props"

function Find-Iscc {
    param([string]$ExplicitPath)

    if (-not [String]::IsNullOrWhiteSpace($ExplicitPath)) {
        if (-not (Test-Path -LiteralPath $ExplicitPath)) {
            throw "ISCC.exe 不存在: $ExplicitPath"
        }
        return (Resolve-Path -LiteralPath $ExplicitPath).Path
    }

    if (-not [String]::IsNullOrWhiteSpace($env:ISCC)) {
        if (-not (Test-Path -LiteralPath $env:ISCC)) {
            throw "环境变量 ISCC 指向的文件不存在: $($env:ISCC)"
        }
        return (Resolve-Path -LiteralPath $env:ISCC).Path
    }

    $command = Get-Command "ISCC.exe" -ErrorAction SilentlyContinue
    if ($command) {
        return $command.Source
    }

    $candidates = @()
    if (-not [String]::IsNullOrWhiteSpace($env:LOCALAPPDATA)) {
        $candidates += @(
            (Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 6\ISCC.exe"),
            (Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 7\ISCC.exe")
        )
    }
    if (-not [String]::IsNullOrWhiteSpace(${env:ProgramFiles(x86)})) {
        $candidates += @(
            (Join-Path ${env:ProgramFiles(x86)} "Inno Setup 6\ISCC.exe"),
            (Join-Path ${env:ProgramFiles(x86)} "Inno Setup 7\ISCC.exe")
        )
    }
    if (-not [String]::IsNullOrWhiteSpace($env:ProgramFiles)) {
        $candidates += @(
            (Join-Path $env:ProgramFiles "Inno Setup 6\ISCC.exe"),
            (Join-Path $env:ProgramFiles "Inno Setup 7\ISCC.exe")
        )
    }

    foreach ($candidate in $candidates) {
        if (Test-Path -LiteralPath $candidate) {
            return $candidate
        }
    }

    return $null
}

if (-not (Test-Path -LiteralPath $versionProps)) {
    throw "缺少版本文件: $versionProps"
}

[xml]$versionConfig = Get-Content -LiteralPath $versionProps -Raw -Encoding UTF8
$appVersion = $versionConfig.SelectSingleNode("/Project/PropertyGroup/VersionPrefix").InnerText
$channel = $versionConfig.SelectSingleNode("/Project/PropertyGroup/QuietScreenReleaseChannel").InnerText
$buildNumber = $versionConfig.SelectSingleNode("/Project/PropertyGroup/QuietScreenBuildNumber").InnerText
if (-not [String]::IsNullOrWhiteSpace($channel)) {
    $appVersion += ".$channel"
}
if (-not [String]::IsNullOrWhiteSpace($Version)) {
    $appVersion = $Version.Trim()
}

$versionMatch = [regex]::Match($appVersion, '^(\d{1,5}\.\d{1,5}\.\d{1,5})(?:[.-](preview)(?:\.(\d{1,5}))?)?$')
if (-not $versionMatch.Success) {
    throw "版本号必须是 x.y.z 或 x.y.z.preview: $appVersion"
}
if ($versionMatch.Groups[3].Success) {
    $buildNumber = $versionMatch.Groups[3].Value
}
$numericVersion = $versionMatch.Groups[1].Value
$appVersion = if ($versionMatch.Groups[2].Success) { "$numericVersion.preview" } else { $numericVersion }
$versionInfoVersion = "$numericVersion.$buildNumber"
if ($buildNumber -notmatch '^\d{1,5}$' -or
    ($versionInfoVersion.Split('.') | Where-Object { [int]$_ -gt 65535 })) {
    throw "文件版本号的四段必须是 0 到 65535 的整数: $versionInfoVersion"
}

if (-not $SkipBuild) {
    $dotnetCommand = Get-Command "dotnet.exe" -ErrorAction SilentlyContinue
    if (-not $dotnetCommand) {
        $dotnetCommand = Get-Command "dotnet" -ErrorAction SilentlyContinue
    }

    if (-not $dotnetCommand) {
        $fallback = Join-Path $env:ProgramFiles "dotnet\dotnet.exe"
        if (Test-Path -LiteralPath $fallback) {
            $env:PATH = (Split-Path -Parent $fallback) + ";" + $env:PATH
        }
        else {
            throw "找不到系统 dotnet。请安装 .NET 10 SDK x64 后再运行。"
        }
    }

    $buildArguments = @()
    if ($NoPreview) {
        $buildArguments += "-NoPreview"
    }

    Write-Host "运行 build.ps1，生成自包含发布目录..."
    & (Join-Path $projectRoot "build.ps1") @buildArguments
}
else {
    Write-Host "跳过 build.ps1，使用现有发布目录。"
}

if (-not (Test-Path -LiteralPath $issPath)) {
    throw "缺少安装脚本: $issPath"
}

foreach ($required in @(
    (Join-Path $appDir "静屏.exe"),
    (Join-Path $appDir "Settings\静屏设置.exe"),
    (Join-Path $appDir "Settings\静屏设置.pri"),
    (Join-Path $projectRoot "assets\AppIcon.ico"),
    (Join-Path $projectRoot "installer\ChineseSimplified.isl")
)) {
    if (-not (Test-Path -LiteralPath $required)) {
        throw "缺少打包依赖: $required"
    }
}

$iscc = Find-Iscc -ExplicitPath $IsccPath
if (-not $iscc) {
    throw @"
找不到 Inno Setup 命令行编译器 ISCC.exe。
请安装 Inno Setup 6.3 或更高版本（https://jrsoftware.org/isdl.php），
或从命令行指定 ISCC 路径：
    .\build-installer.ps1 -IsccPath "C:\Program Files (x86)\Inno Setup 6\ISCC.exe"
"@
}

New-Item -ItemType Directory -Force -Path $outputRoot | Out-Null

$isccArguments = @(
    "/Qp",
    "/DAppVersion=$appVersion",
    "/DVersionInfoVersion=$versionInfoVersion",
    "/DInstallerSource=$appDir",
    "/DOutputDir=$outputRoot",
    $issPath
)

Write-Host "编译安装程序（Inno Setup）..."
& $iscc @isccArguments
if ($LASTEXITCODE -ne 0) {
    throw "Inno Setup 编译失败，退出码: $LASTEXITCODE"
}

$setupPath = Join-Path $outputRoot "静屏-安装程序-$appVersion.exe"
if (-not (Test-Path -LiteralPath $setupPath)) {
    throw "安装程序未生成: $setupPath"
}

$hash = (Get-FileHash -LiteralPath $setupPath -Algorithm SHA256).Hash
$hashPath = "$setupPath.sha256"
Set-Content -LiteralPath $hashPath -Value $hash -Encoding ASCII

$setupInfo = Get-Item -LiteralPath $setupPath
Write-Host ""
Write-Host "安装程序构建完成"
Write-Host ("  文件: {0}" -f $setupPath)
Write-Host ("  大小: {0:N2} MB" -f ($setupInfo.Length / 1MB))
Write-Host ("  SHA256: {0}" -f $hash)

if ($setupInfo.Length -gt 0) {
    Write-Host ""
    Write-Host "提示：安装包未使用代码签名证书；从网络下载后首次运行时，"
    Write-Host "Windows SmartScreen 可能显示“未知发布者”。"
}
