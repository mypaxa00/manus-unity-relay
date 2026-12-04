<#
.SYNOPSIS
Checks, installs, verifies or removes the Manus Unity CLI Relay package
(com.mypaxa00.manus-unity-relay) in a Unity project.

.DESCRIPTION
Default action (-Check) reports JSON describing four things: whether the package
is in Packages/manifest.json, whether the relay folder was provisioned, whether
the relay process is alive (heartbeat), and whether the relay answers requests.

-Install adds the package from the GitHub URL. It prefers the Unity CLI running
through the relay (unity command package add), which avoids editing the manifest
by hand; if the relay is unavailable it edits Packages/manifest.json directly
(BOM-free, with a backup and a JSON sanity check).

Exit codes: 0 ok / nothing to do, 1 problem, 2 installed but relay not running,
3 not installed.

.EXAMPLE
powershell -NoProfile -ExecutionPolicy Bypass -File relay-setup.ps1 -ProjectPath J:\UnityProjects\MyGame

.EXAMPLE
powershell -NoProfile -ExecutionPolicy Bypass -File relay-setup.ps1 -ProjectPath J:\UnityProjects\MyGame -Install

.EXAMPLE
powershell -NoProfile -ExecutionPolicy Bypass -File relay-setup.ps1 -ProjectPath J:\UnityProjects\MyGame -Uninstall
#>
[CmdletBinding(DefaultParameterSetName = 'Check')]
param(
    [Parameter(Mandatory = $true, Position = 0)]
    [string]$ProjectPath,

    [Parameter(ParameterSetName = 'Install')]
    [switch]$Install,

    [Parameter(ParameterSetName = 'Uninstall')]
    [switch]$Uninstall,

    [string]$PackageRef = 'v1.0.1'
)

$ErrorActionPreference = 'Stop'

$PackageName = 'com.mypaxa00.manus-unity-relay'
$RepoUrl     = 'https://github.com/mypaxa00/manus-unity-relay.git'
$PackageUrl  = $RepoUrl + '?path=/packages/' + $PackageName + '#' + $PackageRef
$MenuRoot    = 'Tools/Manus Unity CLI Relay/'

$Result = [ordered]@{
    project         = $null
    packageEntry    = $null
    packageUrl      = $PackageUrl
    installed       = $false
    installedSource = $null      # 'git' | 'file' | 'other'
    provisioned     = $false
    relayRunning    = $false
    relayReachable  = $false
    relayPid        = $null
    action          = 'none'
    userAction      = $null
    changed         = $false
    backup          = $null
    warnings        = @()
    errors          = @()
}

function Write-Result {
    param([int]$ExitCode)
    $Result | ConvertTo-Json -Depth 6
    exit $ExitCode
}

function Fail {
    param([string]$Message, [int]$Code = 1)
    $Result.errors += $Message
    Write-Result $Code
}

function Write-TextFile {
    param([string]$Path, [string]$Text)
    $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllText($Path, $Text, $utf8NoBom)
}

function Read-TextFile {
    param([string]$Path)
    $bytes = [System.IO.File]::ReadAllBytes($Path)
    if ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF) {
        return [System.Text.Encoding]::UTF8.GetString($bytes, 3, $bytes.Length - 3)
    }
    return [System.Text.Encoding]::UTF8.GetString($bytes)
}

# ---------------------------------------------------------------- resolve --

if (-not (Test-Path -LiteralPath $ProjectPath -PathType Container)) {
    Fail "Project folder not found: $ProjectPath"
}
$project = (Resolve-Path -LiteralPath $ProjectPath).ProviderPath.TrimEnd('\')
$Result.project = $project

$manifestPath = Join-Path $project 'Packages\manifest.json'
if (-not (Test-Path -LiteralPath $manifestPath -PathType Leaf)) {
    Fail "Not a Unity project (no Packages\manifest.json): $project"
}

$relayRoot   = Join-Path $project '.manus-relay'
$heartbeat   = Join-Path $relayRoot 'state\relay.status.json'
$provisioned = Join-Path $relayRoot 'provision.json'
$urc         = Join-Path $relayRoot 'urc.ps1'

function Get-ManifestEntry {
    param([string]$Path)
    $text = Read-TextFile $Path
    $m = [regex]::Match($text, '"' + [regex]::Escape($PackageName) + '"\s*:\s*"([^"]*)"')
    if ($m.Success) { return $m.Groups[1].Value }
    return $null
}

function Get-RelayState {
    $Result.relayRunning = $false
    $Result.relayReachable = $false
    $Result.relayPid = $null
    if (-not (Test-Path -LiteralPath $heartbeat)) { return }
    $age = ((Get-Date).ToUniversalTime() - (Get-Item -LiteralPath $heartbeat).LastWriteTimeUtc).TotalSeconds
    if ($age -ge 15) { return }
    $Result.relayRunning = $true
    try {
        $json = Get-Content -LiteralPath $heartbeat -Raw
        $m = [regex]::Match($json, '"pid"\s*:\s*(\d+)')
        if ($m.Success) { $Result.relayPid = [int]$m.Groups[1].Value }
    } catch { }
    if (Test-Path -LiteralPath $urc) {
        try {
            & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $urc -Quiet -Timeout 15 status *> $null
            $Result.relayReachable = ($LASTEXITCODE -eq 0)
        } catch { }
    }
}

# ---------------------------------------------------------------- check --

$entry = Get-ManifestEntry $manifestPath
$Result.packageEntry = $entry
if ($entry) {
    $Result.installed = $true
    if ($entry -match '^https?://') { $Result.installedSource = 'git' }
    elseif ($entry -match '^file:')  { $Result.installedSource = 'file' }
    else                             { $Result.installedSource = 'other' }
}
$Result.provisioned = (Test-Path -LiteralPath $provisioned)
Get-RelayState

if ($PSCmdlet.ParameterSetName -eq 'Check') {
    if (-not $Result.installed) {
        $Result.action = 'install'
        $Result.userAction = 'Run this script with -Install, then let the Editor import the package.'
        Write-Result 3
    }
    if (-not $Result.relayRunning) {
        $Result.action = 'ask-user-to-start'
        $Result.userAction = 'Ask the user to start the relay: ' + $MenuRoot + 'Start Manus Unity CLI Relay (or run .manus-relay\Start-Relay.cmd). Do not try to start it yourself.'
        Write-Result 2
    }
    if (-not $Result.relayReachable) {
        $Result.action = 'ask-user-to-restart'
        $Result.userAction = 'Heartbeat is fresh but the relay does not answer. Ask the user to restart it: ' + $MenuRoot + 'Restart Manus Unity CLI Relay.'
        Write-Result 2
    }
    $Result.action = 'ready'
    $Result.userAction = 'None - continue with the unity-relay skill.'
    Write-Result 0
}

# -------------------------------------------------------------- uninstall --

if ($Uninstall) {
    if (-not $entry) {
        $Result.warnings += 'No manifest entry found; nothing to remove.'
        Write-Result 0
    }
    $stamp  = Get-Date -Format 'yyyyMMdd-HHmmss'
    $backup = "$manifestPath.bak-manus-relay-$stamp"
    Copy-Item -LiteralPath $manifestPath -Destination $backup -Force
    $Result.backup = $backup

    $text  = Read-TextFile $manifestPath
    $lines = $text -split "`r?`n"
    $kept  = New-Object System.Collections.Generic.List[string]
    $pattern = '^\s*"' + [regex]::Escape($PackageName) + '"\s*:\s*"[^"]*"\s*,?\s*$'
    foreach ($line in $lines) { if ($line -notmatch $pattern) { $kept.Add($line) } }
    $newText = ($kept -join "`r`n")
    $newText = [regex]::Replace($newText, ',\s*(\r?\n\s*\})', '$1')
    try { $null = $newText | ConvertFrom-Json } catch {
        Copy-Item -LiteralPath $backup -Destination $manifestPath -Force
        Fail 'Edited manifest is not valid JSON - restored the backup.'
    }
    Write-TextFile $manifestPath $newText
    $Result.changed = $true
    $Result.packageEntry = Get-ManifestEntry $manifestPath
    $Result.installed = $false
    $Result.installedSource = $null
    $Result.action = 'uninstalled'
    $Result.userAction = 'Open the project in the Editor once (or run: unity command package resolve) so it unloads. Stop the relay first if it is running.'
    Write-Result 0
}

# ---------------------------------------------------------------- install --

if ($entry -eq $PackageUrl) {
    $Result.action = 'already-installed'
    if (-not $Result.relayRunning) {
        $Result.userAction = 'Ask the user to start the relay: ' + $MenuRoot + 'Start Manus Unity CLI Relay (or run .manus-relay\Start-Relay.cmd).'
        Write-Result 2
    }
    Write-Result 0
}

$installedViaCli = $false
if ($Result.relayRunning -and $Result.relayReachable) {
    # Preferred: let the connected Editor add the package (no manual manifest edit).
    $out = & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $urc -Quiet -Timeout 600 `
        unity command package add --name $PackageUrl --confirm true --wait true --timeout 540 2>&1
    if ($LASTEXITCODE -eq 0 -and ($out -join "`n") -match 'status:\s*completed') {
        $installedViaCli = $true
    } else {
        $Result.warnings += 'unity command package add failed; falling back to editing manifest.json.'
    }
}

if (-not $installedViaCli) {
    $stamp  = Get-Date -Format 'yyyyMMdd-HHmmss'
    $backup = "$manifestPath.bak-manus-relay-$stamp"
    Copy-Item -LiteralPath $manifestPath -Destination $backup -Force
    $Result.backup = $backup

    $text  = Read-TextFile $manifestPath
    $lines = $text -split "`r?`n"

    if ($entry) {
        $pattern = '("' + [regex]::Escape($PackageName) + '"\s*:\s*")[^"]*(")'
        $newText = [regex]::Replace($text, $pattern, ('${1}' + $PackageUrl + '${2}'))
    } else {
        $depsIndex = -1
        for ($i = 0; $i -lt $lines.Count; $i++) {
            if ($lines[$i] -match '^\s*"dependencies"\s*:\s*\{\s*$') { $depsIndex = $i; break }
        }
        if ($depsIndex -lt 0) {
            Copy-Item -LiteralPath $backup -Destination $manifestPath -Force
            Fail 'Could not find a "dependencies": { block in manifest.json - restored the backup.'
        }
        $indent = $null
        for ($j = $depsIndex + 1; $j -lt $lines.Count; $j++) {
            if ($lines[$j] -match '^\s*"') { $indent = [regex]::Match($lines[$j], '^\s*').Value; break }
        }
        if (-not $indent) { $indent = '    ' }
        $newEntry = $indent + '"' + $PackageName + '": "' + $PackageUrl + '",'
        $out = New-Object System.Collections.Generic.List[string]
        for ($k = 0; $k -lt $lines.Count; $k++) {
            $out.Add($lines[$k])
            if ($k -eq $depsIndex) { $out.Add($newEntry) }
        }
        $newText = ($out -join "`r`n")
    }

    try { $null = $newText | ConvertFrom-Json } catch {
        Copy-Item -LiteralPath $backup -Destination $manifestPath -Force
        Fail 'Edited manifest is not valid JSON - restored the backup.'
    }
    Write-TextFile $manifestPath $newText
    $Result.changed = $true
}

$Result.packageEntry = Get-ManifestEntry $manifestPath
$Result.installed = [bool]$Result.packageEntry
$Result.installedSource = 'git'
$Result.action = 'installed'

if (-not $Result.relayRunning) {
    $Result.userAction = 'Package added. Unity resolves it on the next Editor focus/domain reload, then the relay starts automatically (Auto-start With Editor is on by default). If it does not, ask the user to use ' + $MenuRoot + 'Start Manus Unity CLI Relay.'
} else {
    $Result.userAction = 'Package added through the running Editor. Run this script again after a few seconds to confirm relayRunning=true.'
}
Write-Result 0
