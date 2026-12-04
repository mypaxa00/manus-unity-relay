#requires -Version 5.1
<#
    unity-relay.ps1 - run a Unity CLI command through the Manus Unity Relay.

    Usage (everything that is not a wrapper option goes to `unity` verbatim):
        unity-relay.ps1 editors --format json
        unity-relay.ps1 -Async build . --target StandaloneWindows64
        unity-relay.ps1 -Wait 20261204-111500-123-ab12cd
        unity-relay.ps1 -Timeout 1800 test . -runTests
        unity-relay.ps1 -Cwd J:\UnityProjects\MyProject status
        unity-relay.ps1 -Elevated install-modules 6000.6.8f1 --module android
        unity-relay.ps1 -- --version

    Wrapper options: -Async, -Wait <id>, -Timeout <s>, -Cwd <dir>, -Elevated,
    -Json, -RelayRoot <dir>, -Verbose. Parsing stops at the first other token,
    so Unity's own flags never collide. Exit codes are Unity's own
    (3 = relay not running, 4 = client timeout, 5 = relay error).
#>
[CmdletBinding()]
param(
    [Parameter(ValueFromRemainingArguments = $true)]
    [string[]]$ArgList
)

$ErrorActionPreference = 'Stop'

# ------------------------------------------------------- option parsing ----
$Async     = $false
$Elevated  = $false
$Json      = $false
$Timeout   = 0
$WaitId    = ''
$Cwd       = ''
$RelayRoot = ''
$VerboseRelay = $false

$UnityArgs = New-Object System.Collections.Generic.List[string]
$noMoreOptions = $false

for ($i = 0; $i -lt $ArgList.Count; $i++) {
    $a = $ArgList[$i]
    if ($noMoreOptions) { $UnityArgs.Add($a); continue }
    if ($a -eq '--') { $noMoreOptions = $true; continue }

    if ($a -match '^-(async)$')        { $Async = $true; continue }
    if ($a -match '^-(elevated)$')     { $Elevated = $true; continue }
    if ($a -match '^-(json)$')         { $Json = $true; continue }
    if ($a -match '^-(verbose)$')      { $VerboseRelay = $true; continue }
    if ($a -match '^-(timeout)$')      { $i++; $Timeout = [int]$ArgList[$i]; continue }
    if ($a -match '^-(wait)$')         { $i++; $WaitId = $ArgList[$i]; continue }
    if ($a -match '^-(cwd)$')          { $i++; $Cwd = $ArgList[$i]; continue }
    if ($a -match '^-(relayroot)$')    { $i++; $RelayRoot = $ArgList[$i]; continue }

    $UnityArgs.Add($a)
    for ($j = $i + 1; $j -lt $ArgList.Count; $j++) { $UnityArgs.Add($ArgList[$j]) }
    break
}

# ------------------------------------------------------------ relay root ----
function Find-RelayRoot {
    if ($RelayRoot) { return $RelayRoot }
    if ($env:UNITY_RELAY_ROOT) { return $env:UNITY_RELAY_ROOT }

    # Nearest .manus-relay folder at or above the current directory.
    try { $dir = (Get-Location).ProviderPath } catch { $dir = $null }
    while ($dir) {
        $candidate = Join-Path $dir '.manus-relay'
        if (Test-Path -LiteralPath (Join-Path $candidate 'urc.ps1')) { return $candidate }
        $parent = Split-Path -Path $dir -Parent
        if (-not $parent -or $parent -eq $dir) { break }
        $dir = $parent
    }

    return 'J:\UnityProjects\HoriInputTest\.manus-relay'
}

$root = Find-RelayRoot
$client = Join-Path $root 'urc.ps1'

if (-not (Test-Path -LiteralPath $client)) {
    [Console]::Error.WriteLine("[unity-relay] Relay client not found: $client")
    [Console]::Error.WriteLine('[unity-relay] Set -RelayRoot or $env:UNITY_RELAY_ROOT to the folder holding urc.ps1.')
    exit 3
}

$clientArgs = @()
if (-not $VerboseRelay) { $clientArgs += '-Quiet' }
if ($Timeout -gt 0) { $clientArgs += @('-Timeout', [string]$Timeout) }
if ($Async) { $clientArgs += '-Async' }
if ($Elevated) { $clientArgs += '-Elevated' }
if ($WaitId) { $clientArgs += @('-Wait', $WaitId) }
if ($Cwd) { $clientArgs += @('-Cwd', $Cwd) }
if ($Json) { $clientArgs += '-Json' }
$clientArgs += @('-RelayRoot', $root)
$clientArgs += 'unity'
if ($UnityArgs.Count -gt 0) { $clientArgs += $UnityArgs.ToArray() }

& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $client @clientArgs
exit $LASTEXITCODE
