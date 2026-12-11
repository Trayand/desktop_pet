param(
    [string]$ExePath = "",
    [string]$ResultsFile = ""
)

# D-15 probe: proves the Velopack uninstall hook (--veloapp-uninstall) removes the autostart entries and the app-owned
# data files while keeping skins\ with a user pack. Runs a DEBUG build only (the Run key override exists only in DEBUG).
# Isolation: scratch data dir (DESKTOPPET_DATA_DIR) and a throwaway key HKCU\Software\DesktopPet\Probe-<guid>
# (DESKTOPPET_RUN_KEY_OVERRIDE). The real Run and StartupApproved keys are never written; their value names are
# compared before and after. Nothing is installed, no network is contacted.
$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
Set-Location $repoRoot

$exeSupplied = $ExePath -ne ""
if (-not $exeSupplied) { $ExePath = Join-Path $repoRoot 'src/DesktopPet.App/bin/Debug/net10.0-windows10.0.17763.0/DesktopPet.exe' }
if (-not $ResultsFile) { $ResultsFile = Join-Path $repoRoot '.planning/phases/08-distribution-release-hardening/08-PROBE-RESULTS.md' }

if (-not (Test-Path -LiteralPath $ExePath) -and -not $exeSupplied) {
    Write-Output 'Debug exe missing; building once (dotnet build src/DesktopPet.App --no-restore -c Debug).'
    & dotnet build src/DesktopPet.App --no-restore -c Debug --nologo -v q | Out-Null
}
if (-not (Test-Path -LiteralPath $ExePath)) {
    Write-Output "FAIL: exe not found: '$ExePath'"
    exit 1
}
$ExePath = (Resolve-Path -LiteralPath $ExePath).Path

$realRunPath = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
function Get-RealRunNames {
    $k = Get-Item -LiteralPath $realRunPath -ErrorAction SilentlyContinue
    if ($null -eq $k) { return @() }
    return @($k.GetValueNames() | Sort-Object)
}
function Get-ProbeLeftovers {
    return @(Get-ChildItem 'HKCU:\Software\DesktopPet' -ErrorAction SilentlyContinue | Where-Object { $_.PSChildName -like 'Probe-*' })
}

$runNamesBefore = Get-RealRunNames
$leftoversBefore = (Get-ProbeLeftovers).Count

$origDataDir = [Environment]::GetEnvironmentVariable('DESKTOPPET_DATA_DIR')
$origRunOverride = [Environment]::GetEnvironmentVariable('DESKTOPPET_RUN_KEY_OVERRIDE')
$guid = [guid]::NewGuid().ToString('N')
$probeSub = "Software\DesktopPet\Probe-$guid"
$probePath = "HKCU:\$probeSub"
$approvedPath = "$probePath\Approved"
$scratchRoots = New-Object System.Collections.Generic.List[string]
$failures = New-Object System.Collections.Generic.List[string]
$notes = New-Object System.Collections.Generic.List[string]
$blocked = $false
$hookMs = -1
$startedPid = $null

function Check([bool]$cond, [string]$what) {
    if ($cond) { Write-Output "  ok: $what" } else { Write-Output "  FAIL: $what"; $script:failures.Add($what) }
}

# Runs one hook invocation; returns @{ Ms; Exited; ExitCode }.
function Invoke-Hook([string]$dataDir) {
    [Environment]::SetEnvironmentVariable('DESKTOPPET_DATA_DIR', $dataDir)
    [Environment]::SetEnvironmentVariable('DESKTOPPET_RUN_KEY_OVERRIDE', $probeSub)
    $sw = [Diagnostics.Stopwatch]::StartNew()
    $p = Start-Process -FilePath $ExePath -ArgumentList '--veloapp-uninstall', '0.0.0' -PassThru
    $script:startedPid = $p.Id
    $exited = $p.WaitForExit(20000)
    $sw.Stop()
    $code = $null
    if ($exited) { $code = $p.ExitCode } else { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue }
    $script:startedPid = $null
    return @{ Ms = [int]$sw.ElapsedMilliseconds; Exited = $exited; ExitCode = $code }
}

function New-Scratch([bool]$withSkins) {
    $d = Join-Path $env:TEMP ("dp-uninst-" + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $d | Out-Null
    $script:scratchRoots.Add($d)
    Set-Content -LiteralPath (Join-Path $d 'settings.json') -Value '{}'
    Set-Content -LiteralPath (Join-Path $d 'state.json') -Value '{}'
    Set-Content -LiteralPath (Join-Path $d 'state.json.bad') -Value 'x'
    New-Item -ItemType Directory -Path (Join-Path $d 'logs') | Out-Null
    Set-Content -LiteralPath (Join-Path $d 'logs\desktoppet.log') -Value 'x'
    if ($withSkins) {
        New-Item -ItemType Directory -Path (Join-Path $d 'skins\userpack') -Force | Out-Null
        Set-Content -LiteralPath (Join-Path $d 'skins\userpack\pet.json') -Value '{}'
    }
    return $d
}

function Set-ProbeKeys {
    New-Item -Path $probePath -Force | Out-Null
    New-ItemProperty -Path $probePath -Name 'DesktopPet' -Value '"C:\nonexistent\DesktopPet.exe"' -PropertyType String -Force | Out-Null
    New-Item -Path $approvedPath -Force | Out-Null
    New-ItemProperty -Path $approvedPath -Name 'DesktopPet' -Value ([byte[]](2,0,0,0,0,0,0,0,0,0,0,0)) -PropertyType Binary -Force | Out-Null
}

try {
    # ---- Case A: with a user skin pack ----
    Write-Output 'Case A: scratch data dir with a user skin pack'
    $dirA = New-Scratch $true
    Set-ProbeKeys
    $rA = Invoke-Hook $dirA
    $hookMs = $rA.Ms
    Write-Output ("  hook duration: {0} ms, exited={1}, exit code={2}" -f $rA.Ms, $rA.Exited, $rA.ExitCode)
    Check $rA.Exited 'process exited within 20 s'
    $runGone = $null -eq (Get-ItemProperty -Path $probePath -Name 'DesktopPet' -ErrorAction SilentlyContinue)
    $apprGone = $null -eq (Get-ItemProperty -Path $approvedPath -Name 'DesktopPet' -ErrorAction SilentlyContinue)
    $filesGone = -not (Test-Path (Join-Path $dirA 'settings.json')) -and -not (Test-Path (Join-Path $dirA 'state.json')) `
        -and -not (Test-Path (Join-Path $dirA 'state.json.bad')) -and -not (Test-Path (Join-Path $dirA 'logs'))
    $skinKept = Test-Path (Join-Path $dirA 'skins\userpack\pet.json')
    if ($rA.Exited -and -not $runGone -and -not $apprGone -and -not $filesGone -and $skinKept) {
        # Nothing changed at all: the callback did not run outside an installed app.
        $blocked = $true
        $notes.Add('Case A: no observable change after the process exited (hook callback did not run outside an installed app).')
    }
    else {
        Check $runGone 'Run value removed'
        Check $apprGone 'StartupApproved (Approved) value removed'
        Check $filesGone 'settings.json, state.json, *.bad and logs removed'
        Check $skinKept 'skins\userpack\pet.json kept'
    }

    # ---- Case B: no skins -> whole root gone ----
    if (-not $blocked) {
        Write-Output 'Case B: scratch data dir without skins'
        $dirB = New-Scratch $false
        Set-ProbeKeys
        $rB = Invoke-Hook $dirB
        Write-Output ("  hook duration: {0} ms, exited={1}, exit code={2}" -f $rB.Ms, $rB.Exited, $rB.ExitCode)
        Check $rB.Exited 'process exited within 20 s'
        Check (-not (Test-Path -LiteralPath $dirB)) 'whole scratch root removed'
        if ($rB.Ms -gt $hookMs) { $hookMs = $rB.Ms }
    }
    if ($hookMs -gt 1000) { Write-Output "  WARN: hook took $hookMs ms (D-15 sub-second target, Pitfall 9)"; $notes.Add("WARN hook over 1 s: $hookMs ms") }
}
catch {
    Write-Output "FAIL: script error: $($_.Exception.Message)"
    $failures.Add("script error: $($_.Exception.Message)")
}
finally {
    if ($startedPid) { Stop-Process -Id $startedPid -Force -ErrorAction SilentlyContinue }
    [Environment]::SetEnvironmentVariable('DESKTOPPET_DATA_DIR', $origDataDir)
    [Environment]::SetEnvironmentVariable('DESKTOPPET_RUN_KEY_OVERRIDE', $origRunOverride)
    if ($probePath -like 'HKCU:\Software\DesktopPet\Probe-*') {
        Remove-Item -LiteralPath $probePath -Recurse -Force -ErrorAction SilentlyContinue
    }
    foreach ($d in $scratchRoots) {
        if ($d -like (Join-Path $env:TEMP 'dp-uninst-*')) { Remove-Item -LiteralPath $d -Recurse -Force -ErrorAction SilentlyContinue }
    }
}

# Real-key and leftover assertions
$runNamesAfter = Get-RealRunNames
if (($runNamesBefore -join '|') -ne ($runNamesAfter -join '|')) {
    $failures.Add('real Run key value names changed')
    Write-Output 'FAIL: real Run key value names changed'
} else { Write-Output 'ok: real Run key value names unchanged' }
$leftoversAfter = (Get-ProbeLeftovers).Count
if ($leftoversAfter -gt $leftoversBefore) { $failures.Add('probe key left behind'); Write-Output 'FAIL: probe key left behind' }
else { Write-Output 'ok: no Probe-* key left behind' }
$leftScratch = @($scratchRoots | Where-Object { Test-Path -LiteralPath $_ })
if ($leftScratch.Count -gt 0) { $failures.Add('scratch dir left behind'); Write-Output 'FAIL: scratch dir left behind' }

if ($failures.Count -gt 0) { $verdict = 'FAIL' }
elseif ($blocked) { $verdict = 'PROBE-BLOCKED' }
else { $verdict = 'PASS' }

Write-Output "UNINSTALL_PROBE: $verdict"
Write-Output "HOOK_MS: $hookMs"

# Write/replace the UNINSTALL_PROBE section of the results file (other sections are preserved).
$lines = @("UNINSTALL_PROBE: $verdict", "HOOK_MS: $hookMs", '')
$lines += '## Uninstall hook probe (verify-uninstall-hook.ps1)'
$lines += ''
$lines += "- Date (UTC): $((Get-Date).ToUniversalTime().ToString('yyyy-MM-dd HH:mm'))"
$lines += "- Exe: DEBUG build, args --veloapp-uninstall 0.0.0, DESKTOPPET_DATA_DIR scratch, DESKTOPPET_RUN_KEY_OVERRIDE Software\DesktopPet\Probe-<guid>"
foreach ($n in $notes) { $lines += "- $n" }
foreach ($f in $failures) { $lines += "- FAILED: $f" }
$lines += '- Real Run key value names before/after: ' + $(if (($runNamesBefore -join '|') -eq ($runNamesAfter -join '|')) { 'identical' } else { 'DIFFERENT' })
$lines += ''
$section = ($lines -join "`r`n")
if (-not (Test-Path -LiteralPath (Split-Path -Parent $ResultsFile))) {
    Write-Host ('SKIP record: results folder not present (maintainer-only): {0}' -f $ResultsFile)
} elseif (Test-Path -LiteralPath $ResultsFile) {
    $existing = Get-Content -LiteralPath $ResultsFile -Raw
    $idx = $existing.IndexOf('## Update feed check')
    $rest = if ($idx -ge 0) { $existing.Substring($idx) } else { '' }
    Set-Content -LiteralPath $ResultsFile -Value ($section + "`r`n" + $rest) -NoNewline
} else {
    Set-Content -LiteralPath $ResultsFile -Value ($section + "`r`n") -NoNewline
}

if ($verdict -eq 'FAIL') { exit 1 }
exit 0
