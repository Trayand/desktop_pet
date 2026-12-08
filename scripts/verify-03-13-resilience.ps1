# Plan 03-13 end-to-end proof of the resilience work (03-12 + 03-13) against the BUILT RELEASE exe.
# Every app run uses its own temp DESKTOPPET_DATA_DIR; the real %APPDATA%\DesktopPet is never written
# (step "isolation" proves the test suite does not touch it either). Stops only the child it started, by PID.
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path -Parent $PSScriptRoot)

if (Get-Process -Name DesktopPet -ErrorAction SilentlyContinue) {
    Write-Output "FAIL: preamble (a DesktopPet process is already running; close it first)"
    exit 2
}

dotnet build DesktopPet.sln -c Release --nologo -v q | Out-Null
if ($LASTEXITCODE -ne 0) { Write-Output "FAIL: build"; exit 1 }

$exe = (Resolve-Path 'src/DesktopPet.App/bin/Release/net10.0-windows10.0.17763.0/DesktopPet.exe' -ErrorAction SilentlyContinue)
if (-not $exe) { Write-Output "FAIL: exe missing"; exit 1 }
$exe = $exe.Path
# The apphost exe is only rewritten when its template changes, so freshness is judged on the managed DesktopPet.dll next to it.
$dll = Join-Path (Split-Path $exe) 'DesktopPet.dll'
$newestSrc = Get-ChildItem src -Recurse -Filter *.cs | Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' } |
    Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1
if ((Get-Item $dll).LastWriteTimeUtc -lt $newestSrc.LastWriteTimeUtc) {
    Write-Output "FAIL: build is stale ($dll older than $($newestSrc.Name))"; exit 1
}

$script:failed = $false
$script:caseDirs = New-Object System.Collections.Generic.List[string]
function Pass($step) { Write-Output "PASS: $step" }
function Fail($step, $why) { Write-Output "FAIL: $step ($why)"; $script:failed = $true }

function Read-Log($dir) {
    $path = Join-Path $dir 'logs\desktoppet.log'
    if (-not (Test-Path $path)) { return '' }
    $fs = [System.IO.File]::Open($path, 'Open', 'Read', 'ReadWrite')
    try { (New-Object System.IO.StreamReader($fs, [System.Text.Encoding]::UTF8)).ReadToEnd() } finally { $fs.Dispose() }
}

# Polls until every pattern (regex) is present in the log or the time runs out. Returns $true/$false.
function Wait-LogLine($dir, [string[]]$patterns, [int]$maxSeconds) {
    $deadline = (Get-Date).AddSeconds($maxSeconds)
    do {
        $text = Read-Log $dir
        $all = $true
        foreach ($p in $patterns) { if ($text -notmatch $p) { $all = $false; break } }
        if ($all) { return $true }
        Start-Sleep -Milliseconds 250
    } while ((Get-Date) -lt $deadline)
    return $false
}

$envNames = 'DESKTOPPET_DATA_DIR', 'DESKTOPPET_FAULT_INJECT', 'DESKTOPPET_PAUSE_TIMEOUT_SECONDS', 'DESKTOPPET_PROBE', 'DESKTOPPET_TEST_KEEP'

# One helper for every app run: fresh temp data dir, clean env, child stopped by PID, env restored.
function Invoke-Case([hashtable]$vars, [scriptblock]$body) {
    $orig = @{}
    foreach ($n in $envNames) { $orig[$n] = [Environment]::GetEnvironmentVariable($n) }
    $p = $null
    $dir = Join-Path $env:TEMP ('dp-0313-' + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $dir | Out-Null
    $script:caseDirs.Add($dir)
    try {
        foreach ($n in $envNames[1..4]) { [Environment]::SetEnvironmentVariable($n, $null) }
        [Environment]::SetEnvironmentVariable('DESKTOPPET_DATA_DIR', $dir)
        foreach ($k in $vars.Keys) { [Environment]::SetEnvironmentVariable($k, [string]$vars[$k]) }
        if (Get-Process -Name DesktopPet -ErrorAction SilentlyContinue) { throw "a DesktopPet process already exists" }
        $p = Start-Process -FilePath $exe -PassThru
        & $body $p $dir
    }
    finally {
        if ($p -and -not $p.HasExited) { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue }
        # Wait until the child is really gone: its single-instance mutex must be released before the next case starts,
        # otherwise the next launch exits silently as a "second instance" (the 03-12 flaky first smoke run).
        if ($p) { $null = $p.WaitForExit(10000) }
        foreach ($n in $envNames) { [Environment]::SetEnvironmentVariable($n, $orig[$n]) }
    }
}

# --- (1) isolation ------------------------------------------------------------------------------
try {
    $tempRoot = [System.IO.Path]::GetTempPath()
    $before = @(Get-ChildItem $tempRoot -Directory -Filter 'DesktopPetTests-*' -ErrorAction SilentlyContinue | ForEach-Object Name)
    $realLog = Join-Path $env:APPDATA 'DesktopPet\logs\desktoppet.log'
    $snap = if (Test-Path $realLog) { $i = Get-Item $realLog; "$($i.Length)|$($i.LastWriteTimeUtc.Ticks)" } else { 'absent' }
    $savedDir = [Environment]::GetEnvironmentVariable('DESKTOPPET_DATA_DIR')
    try {
        [Environment]::SetEnvironmentVariable('DESKTOPPET_DATA_DIR', $null)
        [Environment]::SetEnvironmentVariable('DESKTOPPET_TEST_KEEP', '1')
        dotnet test DesktopPet.sln -c Release --nologo 2>&1 | Out-Null
        $testExit = $LASTEXITCODE
    }
    finally {
        [Environment]::SetEnvironmentVariable('DESKTOPPET_DATA_DIR', $savedDir)
        [Environment]::SetEnvironmentVariable('DESKTOPPET_TEST_KEEP', $null)
    }
    $after = if (Test-Path $realLog) { $i = Get-Item $realLog; "$($i.Length)|$($i.LastWriteTimeUtc.Ticks)" } else { 'absent' }
    $newDirs = @(Get-ChildItem $tempRoot -Directory -Filter 'DesktopPetTests-*' -ErrorAction SilentlyContinue | Where-Object { $before -notcontains $_.Name })
    $withLines = @($newDirs | Where-Object {
        $l = Join-Path $_.FullName 'logs\desktoppet.log'
        (Test-Path $l) -and ((Get-Content $l -ErrorAction SilentlyContinue | Measure-Object).Count -gt 0)
    })
    if ($testExit -ne 0) { Fail 'isolation' "dotnet test exit $testExit" }
    elseif ($snap -ne $after) { Fail 'isolation' "real log changed ($snap -> $after)" }
    elseif ($withLines.Count -lt 1) { Fail 'isolation' 'no NEW DesktopPetTests-* dir with log lines (vacuous)' }
    else { Pass "isolation (real log unchanged: $snap; $($newDirs.Count) new temp dirs, $($withLines.Count) with log lines)" }
    foreach ($d in $newDirs) { Remove-Item $d.FullName -Recurse -Force -ErrorAction SilentlyContinue }
} catch { Fail 'isolation' $_.Exception.Message }

# --- (2) tick -----------------------------------------------------------------------------------
try {
    Invoke-Case @{ DESKTOPPET_FAULT_INJECT = 'tick' } {
        param($p, $dir)
        $ok = Wait-LogLine $dir @('Tick failed', 'InvalidCastException') 30
        $t = Read-Log $dir
        if (-not $ok) { Fail 'tick' 'no Tick failed + InvalidCastException'; return }
        if ($t -notmatch 'Start pid=' -or $t -notmatch 'Fault injection active: tick') { Fail 'tick' 'Start/injection line missing'; return }
        if ($p.HasExited) { Fail 'tick' 'process died'; return }
        Pass 'tick'
    }
} catch { Fail 'tick' $_.Exception.Message }

# --- (2b) ui-throw ------------------------------------------------------------------------------
try {
    Invoke-Case @{ DESKTOPPET_FAULT_INJECT = 'ui-throw' } {
        param($p, $dir)
        $ok = Wait-LogLine $dir @('UI thread unhandled exception', 'injected ui-throw') 30
        if (-not $ok) { Fail 'ui-throw' 'log lines missing'; return }
        Start-Sleep -Seconds 1
        if ($p.HasExited) { Fail 'ui-throw' 'process died'; return }
        Pass 'ui-throw'
    }
} catch { Fail 'ui-throw' $_.Exception.Message }

# --- (2c) task-throw ----------------------------------------------------------------------------
try {
    Invoke-Case @{ DESKTOPPET_FAULT_INJECT = 'task-throw' } {
        param($p, $dir)
        $ok = Wait-LogLine $dir @('Unobserved task exception', 'injected task-throw') 30
        if (-not $ok) { Fail 'task-throw' 'log lines missing'; return }
        Start-Sleep -Seconds 1
        if ($p.HasExited) { Fail 'task-throw' 'process died'; return }
        Pass 'task-throw'
    }
} catch { Fail 'task-throw' $_.Exception.Message }

# --- (2d) appdomain-throw -----------------------------------------------------------------------
try {
    Invoke-Case @{ DESKTOPPET_FAULT_INJECT = 'appdomain-throw' } {
        param($p, $dir)
        $exited = $p.WaitForExit(30000)
        $t = Read-Log $dir
        if (-not $exited) { Fail 'appdomain-throw' 'process did not exit'; return }
        if ($t -notmatch 'AppDomain unhandled exception' -or $t -notmatch 'injected appdomain-throw') { Fail 'appdomain-throw' 'log lines missing'; return }
        Pass 'appdomain-throw'
    }
} catch { Fail 'appdomain-throw' $_.Exception.Message }

# --- (3) tick-always fatal ----------------------------------------------------------------------
try {
    Invoke-Case @{ DESKTOPPET_FAULT_INJECT = 'tick-always' } {
        param($p, $dir)
        $exited = $p.WaitForExit(60000)
        $t = Read-Log $dir
        if (-not $exited) { Fail 'tick-always fatal' 'process did not exit by itself'; return }
        $fatal = @($t -split "`r?`n" | Where-Object { $_ -match '^\S+ FATAL Failure budget exhausted' }).Count
        if ($t -notmatch 'Quit reason=fatal') { Fail 'tick-always fatal' 'no Quit reason=fatal'; return }
        if ($fatal -ne 1) { Fail 'tick-always fatal' "FATAL budget lines = $fatal"; return }
        Pass 'tick-always fatal (exactly one FATAL line, Quit reason=fatal, exited by itself)'
    }
} catch { Fail 'tick-always fatal' $_.Exception.Message }

# --- (4) displayoff -----------------------------------------------------------------------------
try {
    Invoke-Case @{ DESKTOPPET_FAULT_INJECT = 'displayoff'; DESKTOPPET_PAUSE_TIMEOUT_SECONDS = 2 } {
        param($p, $dir)
        $ok = Wait-LogLine $dir @('System pause enter: DisplayOff', 'Stuck pause recovered') 16
        if (-not $ok) { Fail 'displayoff' 'enter/recovered lines missing'; return }
        if ($p.HasExited) { Fail 'displayoff' 'process died'; return }
        Pass 'displayoff'
    }
} catch { Fail 'displayoff' $_.Exception.Message }

# --- (4b) lock-displayoff-unlock ----------------------------------------------------------------
try {
    Invoke-Case @{ DESKTOPPET_FAULT_INJECT = 'lock-displayoff-unlock'; DESKTOPPET_PAUSE_TIMEOUT_SECONDS = 2 } {
        param($p, $dir)
        $ok = Wait-LogLine $dir @('System pause enter: DisplayOff', 'System pause exit.*mask=None') 16
        $t = Read-Log $dir
        if (-not $ok) { Fail 'lock-displayoff-unlock' 'enter/exit mask=None missing'; return }
        # Give the 2 s recovery timer a chance to (wrongly) fire before judging.
        Start-Sleep -Seconds 4
        $t = Read-Log $dir
        if ($t -match 'Stuck pause recovered') { Fail 'lock-displayoff-unlock' 'unexpected Stuck pause recovered'; return }
        if ($p.HasExited) { Fail 'lock-displayoff-unlock' 'process died'; return }
        Pass 'lock-displayoff-unlock'
    }
} catch { Fail 'lock-displayoff-unlock' $_.Exception.Message }

# --- (5) normal launch --------------------------------------------------------------------------
try {
    Invoke-Case @{} {
        param($p, $dir)
        Start-Sleep -Seconds 8
        $t = Read-Log $dir
        if ($p.HasExited) { Fail 'normal launch' 'process exited'; return }
        if ($t -notmatch 'Start pid=') { Fail 'normal launch' 'no Start line'; return }
        if ($t -match 'Fault injection') { Fail 'normal launch' 'Fault injection line present'; return }
        Pass 'normal launch'
    }
} catch { Fail 'normal launch' $_.Exception.Message }

# --- (6) log-shape (allow-list; app-run case dirs only) -----------------------------------------
try {
    $prefixes = @(
        'World event handling failed', 'WorldEvent handler failed', 'Shell_TrayWnd absent', "Animation '", 'Pack load failed', "Pack '",
        'WTSRegisterSessionNotification', 'RegisterPowerSettingNotification', 'Built-in pack', 'Pet art failed', 'power setting read failed',
        'Start pid=', 'Exit code=', 'Quit reason=', 'Quit:', 'System pause', 'Stuck pause recovered', 'Stuck pause self-healed', 'User pause',
        'Revalidate:', 'Tick failed', 'Mouse handler failed', 'Revalidate failed', 'UI thread unhandled exception', 'Unobserved task exception',
        'AppDomain unhandled exception', 'Fault injection active', 'Failure budget', 'failures suppressed',
        'away on', 'away off',
    'first run shown', 'Panic hotkey', 'Hotkey ', 'skin swap', 'skin swapped', 'activity ', 'pet scale ', 'settings.json', 'Settings folder', 'settings backup', 'Shell: null', 'session: disconnect lock cleared', 'prank toggle failed'
    )
    $bad = New-Object System.Collections.Generic.List[string]
    $lineCount = 0
    foreach ($d in $script:caseDirs) {
        foreach ($line in ((Read-Log $d) -split "`r?`n")) {
            if ($line -eq '') { continue }
            $lineCount++
            $m = [regex]::Match($line, '^\d{4}-\d\d-\d\dT[\d:.]+Z (INFO|WARN|ERROR|FATAL) (.*)$')
            if ($m.Success) {
                $msg = $m.Groups[2].Value
                $okp = $false
                foreach ($pf in $prefixes) { if ($msg.StartsWith($pf)) { $okp = $true; break } }
                if (-not $okp) { $bad.Add($line) }
            }
            elseif ($line -match '^(\s|System\.|Microsoft\.|Avalonia\.|DesktopPet\.|---|   at |\w+(\.\w+)*Exception)') { }
            else { $bad.Add($line) }
        }
    }
    if ($lineCount -eq 0) { Fail 'log-shape' 'no log lines scanned' }
    elseif ($bad.Count -gt 0) { Fail 'log-shape' ("unexpected: " + ($bad | Select-Object -First 3 | Out-String).Trim()) }
    else { Pass "log-shape ($lineCount lines in $($script:caseDirs.Count) app-run dirs)" }
} catch { Fail 'log-shape' $_.Exception.Message }

foreach ($d in $script:caseDirs) { Remove-Item $d -Recurse -Force -ErrorAction SilentlyContinue }
if (Get-Process -Name DesktopPet -ErrorAction SilentlyContinue) { Write-Output "FAIL: a DesktopPet process is still running" ; $script:failed = $true }
if ($script:failed) { exit 1 }
exit 0
