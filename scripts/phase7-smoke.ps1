param(
    [string]$ExePath = "src/DesktopPet.App/bin/Debug/net10.0-windows10.0.17763.0/DesktopPet.exe",
    [int]$SaveWaitSeconds = 20,
    [switch]$SelfCheck
)

# Phase 7 smoke (shipped state: every prank kind is verified by owner decision of 2026-12-11, but a prank flag without
# its consent acknowledgement is forced off, and with default settings nothing may act). No case ever writes an
# acknowledgement, so no prank can run against the real cursor, windows or desktop.
# Safety (D-14/D-16/D-17): each case starts the app with DESKTOPPET_SHELL=none (the inert shell: the app never reads or
# writes the owner's desktop through Explorer) and a fresh temp DESKTOPPET_DATA_DIR. It refuses to run when DesktopPet
# is already running, kills only the PID it started, sets no prank flag true in any file it keeps, never writes the
# registry (autostart stays off), sends no keystrokes (so no hotkey is exercised), reads no window titles and prints no
# coordinates. Both environment variables are set in this process scope only and restored in finally.
# -SelfCheck only parses this script and launches nothing.
$ErrorActionPreference = 'Stop'

if ($SelfCheck) {
    $errors = $null
    $tokens = $null
    [void][System.Management.Automation.Language.Parser]::ParseFile($PSCommandPath, [ref]$tokens, [ref]$errors)
    if ($errors -and $errors.Count -gt 0) { Write-Output "FAIL phase7-smoke selfcheck ($($errors[0].Message))"; exit 1 }
    Write-Output "OK phase7-smoke selfcheck"
    exit 0
}

Add-Type -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class P7Native {
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    public static IntPtr[] FindByClass(string cls, uint ownerPid) {
        var list = new List<IntPtr>();
        EnumWindows((h, l) => {
            var sb = new StringBuilder(256);
            GetClassName(h, sb, 256);
            if (sb.ToString() == cls) {
                uint pid; GetWindowThreadProcessId(h, out pid);
                if (pid == ownerPid) list.Add(h);
            }
            return true;
        }, IntPtr.Zero);
        return list.ToArray();
    }
}
"@

function Fail([string]$why) { throw $why }

if (-not (Test-Path $ExePath)) { Write-Output "FAIL phase7-smoke (exe not found: $ExePath)"; exit 1 }
if (Get-Process -Name DesktopPet -ErrorAction SilentlyContinue) {
    Write-Output "FAIL phase7-smoke (a DesktopPet process is already running; close it first, this script does not kill foreign instances)"
    exit 1
}

# Keep these texts identical to Phase7SmokeSampleTests (a unit test checks both against the real journal parser).
$ValidJournal = '{"schemaVersion":1,"phase":"Applied","createdUtc":"2026-11-06T09:00:00Z","layout":"phase7-smoke-layout","icons":[{"nameHash":"0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef","fromX":100,"fromY":100,"toX":300,"toY":200,"state":"Moved"}],"windows":[]}'
$MalformedJournal = '{not json'
$OversizedBytes = 70000

$script:pet = $null
$script:dataDir = $null
$priorShell = $env:DESKTOPPET_SHELL
$priorData = $env:DESKTOPPET_DATA_DIR

function Write-Plain([string]$path, [string]$text) {
    [System.IO.File]::WriteAllText($path, $text, (New-Object System.Text.UTF8Encoding($false)))
}

function Start-Case([string]$name, $settingsText, $journalText) {
    $script:dataDir = Join-Path $env:TEMP ('dp-p7-' + $name + '-' + [guid]::NewGuid())
    New-Item -ItemType Directory -Path $script:dataDir | Out-Null
    $env:DESKTOPPET_DATA_DIR = $script:dataDir
    $env:DESKTOPPET_SHELL = 'none'
    if ($null -ne $settingsText) { Write-Plain (Join-Path $script:dataDir 'settings.json') $settingsText }
    if ($null -ne $journalText) { Write-Plain (Join-Path $script:dataDir 'prank-journal.json') $journalText }
    $script:pet = Start-Process -FilePath $ExePath -PassThru
    $deadline = (Get-Date).AddSeconds(20)
    while ((Get-Date) -lt $deadline) {
        if ($script:pet.HasExited) { Fail "case ${name}: app exited during startup" }
        $w = @([P7Native]::FindByClass('DesktopPet.PetWindow', [uint32]$script:pet.Id))
        if ($w.Count -ge 1) { return $script:pet }  # existence is enough: the pet hides itself while a fullscreen app runs on the owner PC
        Start-Sleep -Milliseconds 200
    }
    Fail "case ${name}: pet window not created within 20 s"
}

function Stop-Case {
    if ($script:pet -and -not $script:pet.HasExited) { Stop-Process -Id $script:pet.Id -Force -ErrorAction SilentlyContinue }
    Start-Sleep -Milliseconds 500
    if ($script:dataDir) { Remove-Item -Recurse -Force $script:dataDir -ErrorAction SilentlyContinue }
    $script:pet = $null
    $script:dataDir = $null
}

function Read-Settings([string]$path) {
    try { return (Get-Content -Raw -Path $path | ConvertFrom-Json) } catch { return $null }
}

function Wait-Settings([string]$path, [scriptblock]$ready, [int]$seconds) {
    $deadline = (Get-Date).AddSeconds($seconds)
    while ((Get-Date) -lt $deadline) {
        if ($script:pet.HasExited) { Fail "app exited while waiting for settings save" }
        $s = Read-Settings $path
        if ($null -ne $s -and (& $ready $s)) { return $s }
        Start-Sleep -Milliseconds 500
    }
    return $null
}

$code = 1
try {
    # C1: hand-edited settings with every prank flag true but no acknowledgement -> flags forced false on first-run save
    Start-Case 'C1' '{"schemaVersion":2,"pranks":{"icons":true,"cursor":true,"windows":true}}' $null | Out-Null
    $sp = Join-Path $script:dataDir 'settings.json'
    $s = Wait-Settings $sp { param($x) $x.firstRunDone -eq $true } $SaveWaitSeconds
    $logText = ''
    $logPath = Join-Path $script:dataDir 'logs/desktoppet.log'
    if (Test-Path $logPath) { try { $logText = Get-Content -Raw -Path $logPath } catch { } }
    if ($null -eq $s -and $logText -match 'Fullscreen hide' -and -not $script:pet.HasExited -and -not (Test-Path ($sp + '.bad'))) {
        # The pet hides itself while a fullscreen app runs on this PC, and the first-run save only happens once the pet
        # appears. That is correct app behaviour, so the file check cannot run. Say so instead of claiming a pass.
        Stop-Case
        Write-Output "SKIP phase7-smoke case C1 (pet hidden by a fullscreen app on this PC, so the first-run save never happened; the flags check did not run)"
    }
    else {
        if ($null -eq $s) { Fail "C1: first-run save did not happen within $SaveWaitSeconds s" }
        if ($s.pranks.icons -or $s.pranks.cursor -or $s.pranks.windows) { Fail "C1: a prank flag is true although it was never acknowledged" }
        if (Test-Path ($sp + '.bad')) { Fail "C1: settings.json.bad exists" }
        if ($script:pet.HasExited) { Fail "C1: process died" }
        Stop-Case
        Write-Output "PASS phase7-smoke case C1"
    }

    # C2: a planted valid journal is kept (the inert shell cannot restore, so it stays for a later start)
    Start-Case 'C2' $null $ValidJournal | Out-Null
    $jp = Join-Path $script:dataDir 'prank-journal.json'
    Start-Sleep -Seconds 10
    if ($script:pet.HasExited) { Fail "C2: process died" }
    if (-not (Test-Path $jp)) { Fail "C2: the valid journal was deleted" }
    $j = Get-Content -Raw -Path $jp | ConvertFrom-Json
    if ($j.schemaVersion -ne 1) { Fail "C2: journal schemaVersion changed" }
    if (@($j.icons).Count -ne 1) { Fail "C2: journal icon count changed" }
    Stop-Case
    Write-Output "PASS phase7-smoke case C2"

    # C3: a planted oversized journal is kept untouched
    $big = $ValidJournal + (' ' * ($OversizedBytes - $ValidJournal.Length))
    Start-Case 'C3' $null $big | Out-Null
    $jp = Join-Path $script:dataDir 'prank-journal.json'
    Start-Sleep -Seconds 10
    if ($script:pet.HasExited) { Fail "C3: process died" }
    if (-not (Test-Path $jp)) { Fail "C3: the oversized journal was deleted" }
    if ((Get-Item $jp).Length -ne $OversizedBytes) { Fail "C3: the oversized journal was changed" }
    Stop-Case
    Write-Output "PASS phase7-smoke case C3"

    # C4: a planted malformed journal is kept untouched
    Start-Case 'C4' $null $MalformedJournal | Out-Null
    $jp = Join-Path $script:dataDir 'prank-journal.json'
    Start-Sleep -Seconds 10
    if ($script:pet.HasExited) { Fail "C4: process died" }
    if (-not (Test-Path $jp)) { Fail "C4: the malformed journal was deleted" }
    if ([System.IO.File]::ReadAllText($jp) -ne $MalformedJournal) { Fail "C4: the malformed journal was changed" }
    Stop-Case
    Write-Output "PASS phase7-smoke case C4"

    # C5: defaults -> no journal appears, no .bad, app idles alive
    Start-Case 'C5' $null $null | Out-Null
    $sp = Join-Path $script:dataDir 'settings.json'
    Start-Sleep -Seconds 12
    if ($script:pet.HasExited) { Fail "C5: process died" }
    $c5j = Join-Path $script:dataDir 'prank-journal.json'
    if (Test-Path $c5j) {
        $dj = $null; try { $dj = Get-Content -Raw -Path $c5j | ConvertFrom-Json } catch { }
        $dl = ""; try { $dl = (Get-Content -Path (Join-Path $script:dataDir "logs/desktoppet.log") -Tail 12) -join " / " } catch { }
        Fail ("C5: a prank journal was created with default settings (bytes={0} head={1}) log: {2}" -f (Get-Item $c5j).Length, ([System.IO.File]::ReadAllText($c5j)).Substring(0, [Math]::Min(300, (Get-Item $c5j).Length)), $dl)
    }
    if (Test-Path ($sp + '.bad')) { Fail "C5: settings.json.bad exists" }
    Stop-Case
    Write-Output "PASS phase7-smoke case C5"

    if (Get-Process -Name DesktopPet -ErrorAction SilentlyContinue) { Fail "a DesktopPet process remains at the end" }
    Write-Output "PASS phase7-smoke"
    $code = 0
}
catch {
    Write-Output "FAIL phase7-smoke ($($_.Exception.Message))"
    $code = 1
}
finally {
    Stop-Case
    if ($null -eq $priorShell) { Remove-Item Env:DESKTOPPET_SHELL -ErrorAction SilentlyContinue } else { $env:DESKTOPPET_SHELL = $priorShell }
    if ($null -eq $priorData) { Remove-Item Env:DESKTOPPET_DATA_DIR -ErrorAction SilentlyContinue } else { $env:DESKTOPPET_DATA_DIR = $priorData }
}
exit $code
