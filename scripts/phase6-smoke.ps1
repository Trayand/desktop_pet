param(
    [string]$ExePath = "src/DesktopPet.App/bin/Debug/net10.0-windows10.0.17763.0/DesktopPet.exe",
    [int]$SaveWaitSeconds = 20,
    [switch]$SelfCheck
)

# Phase 6 smoke (SHELL panic hide, D-22 settings robustness, PRANK-01 default off, D-14 first-run save).
# Starts the app per case with a temp DESKTOPPET_DATA_DIR and a prepared settings.json. Never touches the real
# %APPDATA%\DesktopPet or HKCU, refuses to run if DesktopPet is already running, kills only PIDs it started,
# reads no window titles and prints no coordinates. -SelfCheck only parses this script.
$ErrorActionPreference = 'Stop'

if ($SelfCheck) {
    $errors = $null
    $tokens = $null
    [void][System.Management.Automation.Language.Parser]::ParseFile($PSCommandPath, [ref]$tokens, [ref]$errors)
    if ($errors -and $errors.Count -gt 0) { Write-Output "FAIL phase6-smoke selfcheck ($($errors[0].Message))"; exit 1 }
    Write-Output "OK phase6-smoke selfcheck"
    exit 0
}

Add-Type -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class P6Native {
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
Add-Type -AssemblyName System.Windows.Forms

function Fail([string]$why) { throw $why }

if (-not (Test-Path $ExePath)) { Write-Output "FAIL phase6-smoke (exe not found: $ExePath)"; exit 1 }
if (Get-Process -Name DesktopPet -ErrorAction SilentlyContinue) {
    Write-Output "FAIL phase6-smoke (a DesktopPet process is already running; close it first, this script does not kill foreign instances)"
    exit 1
}

$script:pet = $null
$script:dataDir = $null

function Start-Case([string]$name, [string]$settingsText) {
    $script:dataDir = Join-Path $env:TEMP ('dp-p6-' + $name + '-' + [guid]::NewGuid())
    New-Item -ItemType Directory -Path $script:dataDir | Out-Null
    $env:DESKTOPPET_DATA_DIR = $script:dataDir
    if ($null -ne $settingsText) {
        Set-Content -Path (Join-Path $script:dataDir 'settings.json') -Value $settingsText -Encoding UTF8
    }
    $script:pet = Start-Process -FilePath $ExePath -PassThru
    $deadline = (Get-Date).AddSeconds(20)
    while ((Get-Date) -lt $deadline) {
        if ($script:pet.HasExited) { Fail "case ${name}: app exited during startup" }
        $w = @([P6Native]::FindByClass('DesktopPet.PetWindow', [uint32]$script:pet.Id))
        if ($w.Count -ge 1 -and [P6Native]::IsWindowVisible($w[0])) { return $script:pet }
        Start-Sleep -Milliseconds 200
    }
    Fail "case ${name}: pet window not visible within 20 s"
}

function Stop-Case {
    if ($script:pet -and -not $script:pet.HasExited) { Stop-Process -Id $script:pet.Id -Force -ErrorAction SilentlyContinue }
    Start-Sleep -Milliseconds 500
    Remove-Item Env:DESKTOPPET_DATA_DIR -ErrorAction SilentlyContinue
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
    # A1: v1 file accepted, saved as schema 2, confirmQuit preserved
    Start-Case 'A1' '{"schemaVersion":1,"confirmQuit":false}' | Out-Null
    $sp = Join-Path $script:dataDir 'settings.json'
    $s = Wait-Settings $sp { param($x) $x.schemaVersion -eq 2 -and $x.firstRunDone -eq $true } $SaveWaitSeconds
    if ($null -eq $s) { Fail "A1: settings.json did not reach schemaVersion 2 with firstRunDone within $SaveWaitSeconds s" }
    if ($s.confirmQuit -ne $false) { Fail "A1: confirmQuit not preserved as false" }
    if (Test-Path ($sp + '.bad')) { Fail "A1: settings.json.bad exists" }
    Stop-Case
    Write-Output "PASS phase6-smoke case A1"

    # A2: hand-edited values normalised, pranks off (flags without an acknowledgement are forced off; no case writes an
    # acknowledgement, so no prank can run against the real desktop, cursor or windows)
    Start-Case 'A2' '{"schemaVersion":2,"petScale":999,"activity":"zzz","sound":{"enabled":true,"volume":-5},"pranks":{"icons":true,"cursor":true,"windows":true}}' | Out-Null
    $sp = Join-Path $script:dataDir 'settings.json'
    Start-Sleep -Seconds 8
    if ($script:pet.HasExited) { Fail "A2: process died" }
    $s = Wait-Settings $sp { param($x) $x.firstRunDone -eq $true } $SaveWaitSeconds
    if ($null -eq $s) { Fail "A2: first-run save did not happen within $SaveWaitSeconds s" }
    if (Test-Path ($sp + '.bad')) { Fail "A2: settings.json.bad exists" }
    if ($s.petScale -ne 150) { Fail "A2: petScale not normalised to 150 (the largest pet size)" }
    if ($s.activity -ne 'normal') { Fail "A2: activity not normalised to normal" }
    if ($s.sound.volume -ne 0) { Fail "A2: sound.volume not normalised to 0" }
    if ($s.pranks.icons -or $s.pranks.cursor -or $s.pranks.windows) { Fail "A2: a prank flag is true although it was never acknowledged" }
    if (Test-Path ($sp + '.bad')) { Fail "A2: settings.json.bad appeared after the first-run save" }
    Stop-Case
    Write-Output "PASS phase6-smoke case A2"

    # A3: future schema 99 never produces .bad
    Start-Case 'A3' '{"schemaVersion":99,"confirmQuit":false}' | Out-Null
    $sp = Join-Path $script:dataDir 'settings.json'
    Start-Sleep -Seconds 6
    if ($script:pet.HasExited) { Fail "A3: process died" }
    if (Test-Path ($sp + '.bad')) { Fail "A3: settings.json.bad exists" }
    $bak = $sp + '.v99.bak'
    $keptInPlace = $false
    $s = Read-Settings $sp
    if ($null -ne $s -and $s.schemaVersion -eq 99) { $keptInPlace = $true }
    $backedUp = (Test-Path $bak) -and ((Get-Content -Raw -Path $bak) -match '99')
    if (-not ($keptInPlace -or $backedUp)) { Fail "A3: schema 99 file neither kept nor backed up as .v99.bak" }
    Stop-Case
    Write-Output "PASS phase6-smoke case A3"

    # A4: malformed file moved to .bad, app starts
    Start-Case 'A4' '{not json' | Out-Null
    $sp = Join-Path $script:dataDir 'settings.json'
    $deadline = (Get-Date).AddSeconds(10)
    while (-not (Test-Path ($sp + '.bad')) -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 300 }
    if (-not (Test-Path ($sp + '.bad'))) { Fail "A4: settings.json.bad not created" }
    if ($script:pet.HasExited) { Fail "A4: process died" }
    Stop-Case
    Write-Output "PASS phase6-smoke case A4"

    # B: panic hotkey hides everything, idempotent
    Start-Case 'B' '{"schemaVersion":2,"firstRunDone":true}' | Out-Null
    $appPid = [uint32]$script:pet.Id
    $props = @()
    $deadline = (Get-Date).AddSeconds(15)
    while ((Get-Date) -lt $deadline) {
        $props = @([P6Native]::FindByClass('DesktopPet.PropWindow', $appPid))
        if ($props.Count -eq 2 -and [P6Native]::IsWindowVisible($props[0]) -and [P6Native]::IsWindowVisible($props[1])) { break }
        Start-Sleep -Milliseconds 200
    }
    if ($props.Count -ne 2) { Fail ("B: expected 2 prop windows, found {0}" -f $props.Count) }
    foreach ($p in $props) { if (-not [P6Native]::IsWindowVisible($p)) { Fail "B: a prop window is not visible before panic" } }
    Start-Sleep -Seconds 1

    function Test-AllHidden {
        $all = @()
        $all += [P6Native]::FindByClass('DesktopPet.PetWindow', $appPid)
        $all += [P6Native]::FindByClass('DesktopPet.PropWindow', $appPid)
        $all += [P6Native]::FindByClass('DesktopPet.BubbleWindow', $appPid)
        foreach ($h in $all) { if ([P6Native]::IsWindowVisible($h)) { return $false } }
        return $true
    }

    foreach ($press in 1, 2) {
        try { [System.Windows.Forms.SendKeys]::SendWait('^%+p') } catch { Fail "B: SendKeys failed ($($_.Exception.Message))" }
        $hidden = $false
        $deadline = (Get-Date).AddSeconds(2)
        while ((Get-Date) -lt $deadline) {
            if (Test-AllHidden) { $hidden = $true; break }
            Start-Sleep -Milliseconds 100
        }
        if (-not $hidden) { Fail "B: windows still visible within 2 s after panic press $press" }
        if ($script:pet.HasExited) { Fail "B: process exited after panic press $press" }
        Start-Sleep -Milliseconds 700
        if (-not (Test-AllHidden)) { Fail "B: windows reappeared after panic press $press" }
    }
    Stop-Case
    Write-Output "PASS phase6-smoke case B"

    if (Get-Process -Name DesktopPet -ErrorAction SilentlyContinue) { Fail "a DesktopPet process remains at the end" }
    Write-Output "PASS phase6-smoke"
    $code = 0
}
catch {
    Write-Output "FAIL phase6-smoke ($($_.Exception.Message))"
    $code = 1
}
finally {
    Stop-Case
}
exit $code
