param(
    [string]$ExePath = "src/DesktopPet.App/bin/Debug/net10.0-windows10.0.17763.0/DesktopPet.exe",
    [int]$Seconds = 60,
    [switch]$RestOnly,
    [switch]$Expressive,
    [switch]$ExpressiveOff,
    [switch]$Playful,
    [switch]$PlayfulOff,
    [int]$Pets = 1,
    [ValidateSet("", "taskbar", "desktop")]
    [string]$Movement = "",
    [switch]$Sound,
    [switch]$SoundOff
)

# OVL-05 / Phase 9 gate: idle CPU of the running pet, as a percentage of total machine CPU.
# Uses Process.TotalProcessorTime (Get-Counter names are localized).
# D-22: -Expressive / -ExpressiveOff pre-seed settings.json in the temp DESKTOPPET_DATA_DIR before the process starts.
#       The gate command is `-RestOnly -Expressive` with the 0.5 percent threshold. The roaming mode (no -RestOnly)
#       stays informational and has no gate.
# D-26: -Playful / -PlayfulOff pre-seed playfulDodge, reactTimeOfDay, reactBattery and reactWindows (all true / all
#       false) in the same merged settings.json; combinable with the Expressive switches.
#       The gate command is `-RestOnly -Playful` with the 0.5 percent threshold.
# D-30: the result is only PASS/FAIL when the pet window (class DesktopPet.PetWindow, owned by the started PID) was
#       visible at the start and at the end of the measurement. A hidden pet (for example a fullscreen or maximized
#       window in front) gives INCONCLUSIVE (exit 3): a gate that cannot show the pet cannot pass.
# Phase 11 (11-13): -Pets N (default 1) pre-seeds a valid pets.json with N-1 extra pets of default names in the temp data dir
#       before the process starts and requires exactly N visible DesktopPet.PetWindow windows owned by the started PID
#       at the start and at the end (otherwise INCONCLUSIVE, exit 3). With -Pets 1 nothing is written and the output is unchanged.
#       The gate command for Success Criterion 4 is `-RestOnly -Pets <PetLimits.MaxPets>`.
# Whole-desktop mode: -Movement taskbar|desktop pre-seeds "movement" in the same merged settings.json (where the pet walks).
#       Without -Movement nothing is added and the output is unchanged.
# Sounds (0.2.0): -Sound / -SoundOff pre-seed "sound" { enabled = true / false, volume = 50 } in the same merged
#       settings.json, so the gate can be run with sounds on and off. Without either nothing is added.
# Never touches the real %APPDATA%\DesktopPet (temp data dir), refuses to run when a DesktopPet process already
# exists, kills only the PID it started, prints no coordinates and no window titles.
$ErrorActionPreference = 'Stop'

Add-Type -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class CpuNative {
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    public static int CountVisible(string cls, uint ownerPid) {
        int n = 0;
        EnumWindows((h, l) => {
            var sb = new StringBuilder(256);
            GetClassName(h, sb, 256);
            if (sb.ToString() == cls) {
                uint pid; GetWindowThreadProcessId(h, out pid);
                if (pid == ownerPid && IsWindowVisible(h)) { n++; }
            }
            return true;
        }, IntPtr.Zero);
        return n;
    }
    public static bool AnyVisible(string cls, uint ownerPid) {
        bool found = false;
        EnumWindows((h, l) => {
            var sb = new StringBuilder(256);
            GetClassName(h, sb, 256);
            if (sb.ToString() == cls) {
                uint pid; GetWindowThreadProcessId(h, out pid);
                if (pid == ownerPid && IsWindowVisible(h)) { found = true; return false; }
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }
}
"@

if ($Expressive -and $ExpressiveOff) { Write-Output "FAIL idle-cpu (-Expressive and -ExpressiveOff are mutually exclusive)"; exit 1 }
if ($Playful -and $PlayfulOff) { Write-Output "FAIL idle-cpu (-Playful and -PlayfulOff are mutually exclusive)"; exit 1 }
if ($Sound -and $SoundOff) { Write-Output "FAIL idle-cpu (-Sound and -SoundOff are mutually exclusive)"; exit 1 }
if ($Pets -lt 1 -or $Pets -gt 5) { Write-Output "FAIL idle-cpu (-Pets must be 1 to 5)"; exit 1 }
if (-not (Test-Path $ExePath)) { Write-Output "FAIL idle-cpu (exe not found: $ExePath)"; exit 1 }
if (Get-Process -Name DesktopPet -ErrorAction SilentlyContinue) {
    Write-Output "FAIL idle-cpu (a DesktopPet process is already running; close it first, this script does not kill foreign instances)"
    exit 1
}

# Never touch the owner's real %APPDATA%\DesktopPet: use a fresh temp data dir.
$dataDir = Join-Path ([IO.Path]::GetTempPath()) ("dpet-cpu-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $dataDir | Out-Null
$env:DESKTOPPET_DATA_DIR = $dataDir
# Gate invocation is with -RestOnly: a roaming pet legitimately exceeds the budget while moving.
if ($RestOnly) { $env:DESKTOPPET_REST_ONLY = "1" }

$exprMode = "default"
$playMode = "playful default"
$moveMode = ""
if ($Expressive -or $ExpressiveOff -or $Playful -or $PlayfulOff -or $Movement -or $Sound -or $SoundOff) {
    $settings = [ordered]@{ schemaVersion = 2; firstRunDone = $true }
    if ($Expressive -or $ExpressiveOff) {
        $exprOn = [bool]$Expressive
        $exprMode = if ($exprOn) { "expressive ON" } else { "expressive OFF" }
        $settings['expressiveAnimations'] = $exprOn
    }
    if ($Playful -or $PlayfulOff) {
        $playOn = [bool]$Playful
        $playMode = if ($playOn) { "playful ON" } else { "playful OFF" }
        $settings['playfulDodge'] = $playOn
        $settings['reactTimeOfDay'] = $playOn
        $settings['reactBattery'] = $playOn
        $settings['reactWindows'] = $playOn
    }
    if ($Movement) {
        $settings['movement'] = $Movement
        $moveMode = "; movement " + $Movement
    }
    if ($Sound -or $SoundOff) {
        $settings['sound'] = [ordered]@{ enabled = [bool]$Sound; volume = 50 }
        $moveMode += $(if ($Sound) { "; sound ON" } else { "; sound OFF" })
    }
    ($settings | ConvertTo-Json -Compress) | Set-Content -Path (Join-Path $dataDir 'settings.json') -Encoding UTF8
}
if ($Pets -gt 1) {
    # Valid pets.json (schema 1) with N-1 extras of default names; written only into the temp data dir.
    $extras = @()
    foreach ($i in 1..($Pets - 1)) { $extras += [ordered]@{ id = $i; name = ("Pet " + ($i + 1)) } }
    ([ordered]@{ schemaVersion = 1; pets = $extras } | ConvertTo-Json -Compress -Depth 4) |
        Set-Content -Path (Join-Path $dataDir 'pets.json') -Encoding UTF8
}
Write-Output ("Mode: " + $(if ($RestOnly) { "RestOnly (DESKTOPPET_REST_ONLY=1)" } else { "Roaming (informational, no gate)" }) + "; " + $exprMode + "; " + $playMode + $moveMode)

$p = $null
$code = 1
try {
    $p = Start-Process -FilePath $ExePath -PassThru
    Start-Sleep -Seconds 10   # settle: JIT, tray icon, first frames
    $p.Refresh()
    $appPid = [uint32]$p.Id
    $visStart = [CpuNative]::AnyVisible('DesktopPet.PetWindow', $appPid)
    if ($Pets -gt 1) { $countStart = [CpuNative]::CountVisible('DesktopPet.PetWindow', $appPid) }
    $cpu0 = $p.TotalProcessorTime
    Start-Sleep -Seconds $Seconds
    $p.Refresh()
    $cpu1 = $p.TotalProcessorTime
    $visEnd = [CpuNative]::AnyVisible('DesktopPet.PetWindow', $appPid)
    $delta = ($cpu1 - $cpu0).TotalSeconds
    $pct = $delta / ($Seconds * [Environment]::ProcessorCount) * 100
    $visible = ($visStart -and $visEnd)
    $petsNote = ""
    if ($Pets -gt 1) {
        $countEnd = [CpuNative]::CountVisible('DesktopPet.PetWindow', $appPid)
        $visible = ($visible -and $countStart -eq $Pets -and $countEnd -eq $Pets)
        $petsNote = ("  pets={0}" -f $Pets)
    }
    Write-Output (("IdleCPU={0:N3}%  (cpu seconds {1:N3} over {2} s, {3} logical cores)" -f $pct, $delta, $Seconds, [Environment]::ProcessorCount) + $petsNote)
    Write-Output ("PetVisible=" + $visible)
    if ($Pets -gt 1) { Write-Output ("VisiblePetWindows start={0} end={1} expected={2}" -f $countStart, $countEnd, $Pets) }
    if (-not $visible) {
        Write-Output "INCONCLUSIVE idle-cpu (pet hidden; the number is informational)"
        $code = 3
    }
    elseif (-not $RestOnly) {
        Write-Output "INFO idle-cpu roaming (informational, no gate)"
        $code = 0
    }
    elseif ($pct -le 0.5) { Write-Output "PASS idle-cpu"; $code = 0 }
    else { Write-Output "FAIL idle-cpu"; $code = 1 }
}
finally {
    if ($p -and -not $p.HasExited) { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue }
    Start-Sleep -Milliseconds 300
    Remove-Item -Recurse -Force $dataDir -ErrorAction SilentlyContinue
    Remove-Item Env:DESKTOPPET_DATA_DIR -ErrorAction SilentlyContinue
    Remove-Item Env:DESKTOPPET_REST_ONLY -ErrorAction SilentlyContinue
}
exit $code
