[CmdletBinding()]
param(
    [Parameter(Mandatory = $true, Position = 0)]
    [string]$Path
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version 2

try {
    $utf8 = New-Object System.Text.UTF8Encoding($false)
    [Console]::OutputEncoding = $utf8
    $OutputEncoding = $utf8
}
catch {
}

$errors = New-Object System.Collections.Generic.List[string]
$warnings = New-Object System.Collections.Generic.List[string]
$sceneCount = 0

function Add-ValidationError {
    param([string]$Message)
    $script:errors.Add($Message)
}

function Add-ValidationWarning {
    param([string]$Message)
    $script:warnings.Add($Message)
}

function Test-IsObject {
    param([object]$Value)
    return $Value -is [System.Management.Automation.PSCustomObject]
}

function Has-Property {
    param(
        [object]$Object,
        [string]$Name
    )

    if ($null -eq $Object) {
        return $false
    }

    return $null -ne $Object.PSObject.Properties[$Name]
}

function Test-IsString {
    param([object]$Value)
    return $Value -is [string]
}

function Test-IsBoolean {
    param([object]$Value)
    return $Value -is [bool]
}

function Test-IsNumber {
    param([object]$Value)

    return (
        $Value -is [byte] -or
        $Value -is [sbyte] -or
        $Value -is [int16] -or
        $Value -is [uint16] -or
        $Value -is [int32] -or
        $Value -is [uint32] -or
        $Value -is [int64] -or
        $Value -is [uint64] -or
        $Value -is [single] -or
        $Value -is [double] -or
        $Value -is [decimal]
    )
}

function Test-IsShortcut {
    param([string]$Value)

    if ([string]::IsNullOrWhiteSpace($Value)) {
        return $false
    }

    $control = $false
    $alt = $false
    $shift = $false
    $win = $false
    $key = $null

    foreach ($partValue in $Value.Split('+')) {
        $part = $partValue.Trim()
        if ($part.Length -eq 0) {
            return $false
        }

        if ($part -match '^(Ctrl|Control)$') {
            $control = $true
        }
        elseif ($part -match '^Alt$') {
            $alt = $true
        }
        elseif ($part -match '^Shift$') {
            $shift = $true
        }
        elseif ($part -match '^(Win|Windows)$') {
            $win = $true
        }
        elseif ($null -eq $key -and (Test-IsKeyName $part)) {
            $key = $part
        }
        else {
            return $false
        }
    }

    return ($null -ne $key -and
        ($control -or $alt -or $shift -or $win))
}

function Test-IsKeyName {
    param([string]$Value)

    if ([string]::IsNullOrWhiteSpace($Value)) {
        return $false
    }

    if ($Value -cmatch '^[A-Za-z0-9]$') {
        return $true
    }

    $names = @(
        "Escape",
        "Esc",
        "Space",
        "Enter",
        "Return",
        "Tab",
        "Backspace",
        "Delete",
        "Home",
        "End",
        "PageUp",
        "PageDown",
        "Up",
        "Down",
        "Left",
        "Right"
    )

    if ($names -contains $Value) {
        return $true
    }

    return $Value -match '^F([1-9]|1[0-9]|2[0-4])$'
}

function Test-IsInteger {
    param([object]$Value)

    if (-not (Test-IsNumber $Value)) {
        return $false
    }

    try {
        $number = [decimal]$Value
        return [decimal]::Truncate($number) -eq $number
    }
    catch {
        return $false
    }
}

function Test-IsArray {
    param([object]$Value)
    return $Value -is [System.Array]
}

function Test-Timestamp {
    param(
        [object]$Value,
        [string]$Label
    )

    if (-not (Test-IsString $Value) -or
        [string]::IsNullOrWhiteSpace([string]$Value)) {
        Add-ValidationError (
            "$Label must be an ISO 8601 timestamp"
        )
        return
    }

    $parsed = [DateTimeOffset]::MinValue
    if (-not [DateTimeOffset]::TryParse(
        [string]$Value,
        [Globalization.CultureInfo]::InvariantCulture,
        [Globalization.DateTimeStyles]::RoundtripKind,
        [ref]$parsed
    )) {
        Add-ValidationError (
            "$Label is not a valid ISO 8601 timestamp"
        )
    }
}

function Test-Scale {
    param(
        [object]$Value,
        [string]$Label
    )

    if (-not (Test-IsNumber $Value)) {
        Add-ValidationError "$Label must be a number"
        return
    }

    try {
        $number = [double]$Value
    }
    catch {
        Add-ValidationError "$Label must be a number"
        return
    }

    if ([double]::IsNaN($number) -or
        [double]::IsInfinity($number) -or
        $number -lt 0.65 -or
        $number -gt 1.75) {
        Add-ValidationError (
            "$Label must be between 0.65 and 1.75"
        )
    }
}

function Test-FlipClockScene {
    param(
        [object]$Scene,
        [string]$Prefix
    )

    if (-not (Has-Property $Scene "flipClock") -or
        $null -eq $Scene.flipClock) {
        Add-ValidationError "$Prefix.flipClock is required"
        return
    }

    $flipClock = $Scene.flipClock
    if (-not (Test-IsObject $flipClock)) {
        Add-ValidationError "$Prefix.flipClock must be an object"
        return
    }

    foreach ($name in @("animateFlips", "showMedia", "dimAtNight")) {
        if ((Has-Property $flipClock $name) -and
            -not (Test-IsBoolean $flipClock.$name)) {
            Add-ValidationError (
                "$Prefix.flipClock.$name must be a boolean"
            )
        }
    }
}

function Test-TextScene {
    param(
        [object]$Scene,
        [string]$Prefix
    )

    if (-not (Has-Property $Scene "text") -or
        $null -eq $Scene.text) {
        Add-ValidationError "$Prefix.text is required"
        return
    }

    $text = $Scene.text
    if (-not (Test-IsObject $text)) {
        Add-ValidationError "$Prefix.text must be an object"
        return
    }

    $limits = @{
        emoji = 32
        title = 200
        description = 2000
    }

    foreach ($name in @("emoji", "title", "description")) {
        if (-not (Has-Property $text $name)) {
            continue
        }

        $value = $text.$name
        if (-not (Test-IsString $value)) {
            Add-ValidationError "$Prefix.text.$name must be a string"
            continue
        }

        if (([string]$value).Length -gt $limits[$name]) {
            Add-ValidationError (
                "$Prefix.text.$name exceeds " +
                "$($limits[$name]) characters"
            )
        }
    }

    foreach ($name in @(
        "emojiScale",
        "titleScale",
        "descriptionScale"
    )) {
        if (-not (Has-Property $text $name)) {
            continue
        }

        Test-Scale $text.$name "$Prefix.text.$name"
    }
}

function Complete-Validation {
    param(
        [string]$ResolvedPath,
        [int]$SceneCount
    )

    foreach ($validationWarning in $script:warnings) {
        Write-Host ("[WARN] " + $validationWarning)
    }

    foreach ($validationError in $script:errors) {
        Write-Host ("[ERROR] " + $validationError)
    }

    Write-Host ""
    Write-Host "Validation summary"
    Write-Host ("  File     : {0}" -f $ResolvedPath)
    Write-Host ("  Scenes   : {0}" -f $SceneCount)
    Write-Host ("  Warnings : {0}" -f $script:warnings.Count)
    Write-Host ("  Errors   : {0}" -f $script:errors.Count)

    if ($script:errors.Count -gt 0) {
        $failureFormat =
            "[ERROR] Validation failed with {0} error(s) and " +
            "{1} warning(s); the library must be fixed before saving."
        Write-Host ($failureFormat -f
            $script:errors.Count, $script:warnings.Count)
        exit 1
    }

    if ($script:warnings.Count -gt 0) {
        $warningFormat =
            "[WARN] Validation passed with {0} warning(s); " +
            "the library can be saved."
        Write-Host ($warningFormat -f $script:warnings.Count)
    }
    else {
        Write-Host (
            "[OK] Validation passed; the library can be saved."
        )
    }

    exit 0
}

$resolvedPath = $Path
try {
    $resolvedPath = [System.IO.Path]::GetFullPath($Path)
}
catch {
}

if (-not [System.IO.File]::Exists($resolvedPath)) {
    Add-ValidationError ("File not found: " + $resolvedPath)
    Complete-Validation -ResolvedPath $resolvedPath -SceneCount 0
}

$library = $null
try {
    $text = [System.IO.File]::ReadAllText(
        $resolvedPath,
        [System.Text.Encoding]::UTF8
    )
    $library = ConvertFrom-Json -InputObject $text
}
catch {
    $parseMessage = [string]$_.Exception.Message
    $parseMessage = $parseMessage.Replace("`r", " ").Replace("`n", " ")
    Add-ValidationError (
        "Unable to read or parse JSON: " + $parseMessage
    )
    Complete-Validation -ResolvedPath $resolvedPath -SceneCount 0
}

if (-not (Test-IsObject $library)) {
    Add-ValidationError "The root value must be a JSON object"
    Complete-Validation -ResolvedPath $resolvedPath -SceneCount 0
}

if (-not (Has-Property $library "version")) {
    Add-ValidationError "version is required"
}
else {
    $version = $library.version
    if (-not (Test-IsInteger $version)) {
        Add-ValidationError "version must be the integer 1"
    }
    elseif (-not ([decimal]$version -eq 1)) {
        Add-ValidationError "version must be 1"
    }
}

$hasActiveSceneId = $false
$activeSceneId = $null
if (-not (Has-Property $library "activeSceneId")) {
    Add-ValidationError "activeSceneId is required"
}
else {
    $activeSceneId = $library.activeSceneId
    if (-not (Test-IsString $activeSceneId) -or
        [string]::IsNullOrWhiteSpace([string]$activeSceneId)) {
        Add-ValidationError "activeSceneId must be a non-empty string"
    }
    else {
        $activeSceneId = [string]$activeSceneId
        $hasActiveSceneId = $true
    }
}

if (-not (Has-Property $library "behavior") -or
    $null -eq $library.behavior) {
    Add-ValidationError "behavior is required"
}
else {
    $behavior = $library.behavior
    if (-not (Test-IsObject $behavior)) {
        Add-ValidationError "behavior must be an object"
    }
    else {
        foreach ($name in @(
            "idleEnabled",
            "startAtLogin",
            "showOnAllMonitors",
            "keyboardCloseEnabled",
            "dimEnabled"
        )) {
            if ((Has-Property $behavior $name) -and
                -not (Test-IsBoolean $behavior.$name)) {
                Add-ValidationError (
                    "behavior.$name must be a boolean"
                )
            }
        }

        if (Has-Property $behavior "idleMinutes") {
            if (-not (Test-IsInteger $behavior.idleMinutes)) {
                Add-ValidationError (
                    "behavior.idleMinutes must be an integer"
                )
            }
            else {
                $idleMinutes = [decimal]$behavior.idleMinutes
                if ($idleMinutes -lt 1 -or $idleMinutes -gt 720) {
                    Add-ValidationError (
                        "behavior.idleMinutes must be between 1 and 720"
                    )
                }
            }
        }

        if (Has-Property $behavior "colorMode") {
            $colorMode = $behavior.colorMode
            if (-not (Test-IsString $colorMode) -or
                @("auto", "light", "dark") -notcontains $colorMode) {
                Add-ValidationError (
                    "behavior.colorMode must be auto, light or dark"
                )
            }
        }

        if (Has-Property $behavior "accentColor") {
            $accentColor = $behavior.accentColor
            if (-not (Test-IsString $accentColor) -or
                ($accentColor -cne "system" -and
                $accentColor -notmatch '^#[0-9A-Fa-f]{6}$')) {
                Add-ValidationError (
                    "behavior.accentColor must be system or #RRGGBB"
                )
            }
        }

        if (Has-Property $behavior "monitorIds") {
            $monitorIds = $behavior.monitorIds
            if ($null -eq $monitorIds -or
                -not ($monitorIds -is [System.Array])) {
                Add-ValidationError (
                    "behavior.monitorIds must be an array"
                )
            }
            else {
                for ($i = 0; $i -lt $monitorIds.Count; $i++) {
                    $monitorId = $monitorIds[$i]
                    if (-not (Test-IsString $monitorId) -or
                        $monitorId.Length -lt 1 -or
                        $monitorId.Length -gt 128) {
                        Add-ValidationError (
                            "behavior.monitorIds[$i] must be a " +
                            "non-empty string of at most 128 characters"
                        )
                    }
                }
            }
        }

        if (Has-Property $behavior "openScreensaverShortcut") {
            $shortcut = $behavior.openScreensaverShortcut
            if (-not (Test-IsString $shortcut)) {
                Add-ValidationError (
                    "behavior.openScreensaverShortcut must be a string"
                )
            }
            elseif (-not [string]::IsNullOrWhiteSpace($shortcut) -and
                -not (Test-IsShortcut $shortcut)) {
                Add-ValidationError (
                    "behavior.openScreensaverShortcut must contain a " +
                    "modifier and a supported key"
                )
            }
        }

        if (Has-Property $behavior "mouseCloseMode") {
            $mouseMode = $behavior.mouseCloseMode
            if (-not (Test-IsString $mouseMode) -or
                @("move", "button", "click") -notcontains $mouseMode) {
                Add-ValidationError (
                    "behavior.mouseCloseMode must be move, button or click"
                )
            }
        }

        if (Has-Property $behavior "keyboardCloseMode") {
            $keyboardMode = $behavior.keyboardCloseMode
            if (-not (Test-IsString $keyboardMode) -or
                @("any", "key") -notcontains $keyboardMode) {
                Add-ValidationError (
                    "behavior.keyboardCloseMode must be any or key"
                )
            }
        }

        if (Has-Property $behavior "keyboardCloseKey") {
            $closeKey = $behavior.keyboardCloseKey
            if (-not (Test-IsString $closeKey) -or
                (-not (Test-IsKeyName $closeKey) -and
                 -not (Test-IsShortcut $closeKey))) {
                Add-ValidationError (
                    "behavior.keyboardCloseKey must be a supported key or shortcut"
                )
            }
        }

        if (Has-Property $behavior "dimAfterMinutes") {
            if (-not (Test-IsInteger $behavior.dimAfterMinutes)) {
                Add-ValidationError (
                    "behavior.dimAfterMinutes must be an integer"
                )
            }
            else {
                $dimMinutes = [decimal]$behavior.dimAfterMinutes
                if ($dimMinutes -lt 1 -or $dimMinutes -gt 120) {
                    Add-ValidationError (
                        "behavior.dimAfterMinutes must be between 1 and 120"
                    )
                }
            }
        }
    }
}

$scenes = @()
if (-not (Has-Property $library "scenes")) {
    Add-ValidationError "scenes is required"
}
elseif (-not (Test-IsArray $library.scenes)) {
    Add-ValidationError "scenes must be an array"
}
else {
    $scenes = @($library.scenes)
    $sceneCount = $scenes.Count

    if ($sceneCount -eq 0) {
        Add-ValidationError "scenes must contain at least one scene"
    }
}

$ids = New-Object "System.Collections.Generic.HashSet[string]" (
    [System.StringComparer]::OrdinalIgnoreCase
)
$activeMatchCount = 0
$activeSceneType = $null
$activeSceneTypeIsUnknown = $false

for ($index = 0; $index -lt $scenes.Count; $index++) {
    $scene = $scenes[$index]
    $prefix = "scenes[$index]"

    if (-not (Test-IsObject $scene)) {
        Add-ValidationError "$prefix must be an object"
        continue
    }

    $sceneIdText = $null
    if (-not (Has-Property $scene "id")) {
        Add-ValidationError "$prefix.id is required"
    }
    elseif (-not (Test-IsString $scene.id)) {
        Add-ValidationError "$prefix.id must be a GUID string"
    }
    else {
        $sceneIdText = [string]$scene.id
        $parsedId = [Guid]::Empty
        if (-not [Guid]::TryParse(
            $sceneIdText,
            [ref]$parsedId
        )) {
            Add-ValidationError "$prefix.id must be a GUID"
        }
        elseif (-not $ids.Add($parsedId.ToString("D"))) {
            Add-ValidationError "$prefix.id duplicates another scene"
        }
    }

    if (-not (Has-Property $scene "name") -or
        -not (Test-IsString $scene.name) -or
        [string]::IsNullOrWhiteSpace([string]$scene.name)) {
        Add-ValidationError "$prefix.name must not be empty"
    }
    elseif (([string]$scene.name).Length -gt 80) {
        Add-ValidationError "$prefix.name exceeds 80 characters"
    }

    if (-not (Has-Property $scene "createdAt")) {
        Add-ValidationError "$prefix.createdAt is required"
    }
    else {
        Test-Timestamp $scene.createdAt "$prefix.createdAt"
    }

    if (-not (Has-Property $scene "updatedAt")) {
        Add-ValidationError "$prefix.updatedAt is required"
    }
    else {
        Test-Timestamp $scene.updatedAt "$prefix.updatedAt"
    }

    $sceneType = $null
    $sceneTypeIsUnknown = $false

    if (-not (Has-Property $scene "type")) {
        Add-ValidationError "$prefix.type is required"
    }
    elseif (-not (Test-IsString $scene.type) -or
        [string]::IsNullOrWhiteSpace([string]$scene.type)) {
        Add-ValidationError "$prefix.type must be a non-empty string"
    }
    else {
        $sceneType = [string]$scene.type

        if ($sceneType -ceq "flipClock") {
            Test-FlipClockScene $scene $prefix
        }
        elseif ($sceneType -ceq "text") {
            Test-TextScene $scene $prefix
        }
        else {
            $sceneTypeIsUnknown = $true
            Add-ValidationWarning (
                "$prefix.type '$sceneType' is unknown; the scene " +
                "will be preserved but cannot be activated"
            )
        }
    }

    if ($hasActiveSceneId -and
        $null -ne $sceneIdText -and
        [string]::Equals(
            $sceneIdText,
            $activeSceneId,
            [StringComparison]::OrdinalIgnoreCase
        )) {
        $activeMatchCount++
        $activeSceneType = $sceneType
        $activeSceneTypeIsUnknown = $sceneTypeIsUnknown
    }
}

if ($hasActiveSceneId) {
    if ($activeMatchCount -eq 0) {
        Add-ValidationError (
            "activeSceneId '$activeSceneId' does not match any scene"
        )
    }
    elseif ($activeMatchCount -gt 1) {
        Add-ValidationError (
            "activeSceneId '$activeSceneId' matches more than one scene"
        )
    }
    elseif ($activeSceneTypeIsUnknown) {
        Add-ValidationWarning (
            "activeSceneId points to unknown scene type " +
            "'$activeSceneType'; the runtime will not activate it and " +
            "will fall back to the most recently updated known scene, " +
            "or create a default flip clock if no known scene exists"
        )
    }
}

Complete-Validation -ResolvedPath $resolvedPath -SceneCount $sceneCount
