param(
    [string]$ExePath = "src/DesktopPet.App/bin/Debug/net10.0-windows10.0.17763.0/DesktopPet.exe",
    [int]$RunSeconds = 25,
    [string]$CandidatePackDir = "",
    [double]$MinVisibleFraction = 0.6
)

# Phase 9 smoke (LIFE-01..05, D-13, D-22, D-30, D-33). Launches the app three times at most, each with a fresh temp
# DESKTOPPET_DATA_DIR, a seeded sad and tired state.json and a seeded settings.json:
#   1. expressive ON  (shipped pack)
#   2. expressive OFF (shipped pack)
#   3. expressive ON  against the CANDIDATE pack (assets/builtin-pack-v2 or -CandidatePackDir), copied into a temp
#      folder and passed through DESKTOPPET_PACK_DIR for that child process only. NOT RUN when no candidate exists.
# For RunSeconds it samples every second that the process is alive and the pet window (class DesktopPet.PetWindow,
# owned by the started PID) is visible. Afterwards: no ERROR/FATAL log line, settings.json parses with schemaVersion 2
# and the written expressiveAnimations value, state.json parses and has no property containing 'emotion' (D-13), no
# .bad files. Fewer than 60% visible samples = INCONCLUSIVE (exit 3), never PASS (D-30); hide-reason log counts are printed. The candidate result is its own line and never
# changes the shipped-pack verdict. Never touches the real %APPDATA%\DesktopPet, refuses to run when DesktopPet is
# already running, kills only the PID it started, prints no coordinates and no window titles.
$ErrorActionPreference = 'Stop'

Add-Type -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class P9Native {
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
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
[void][P9Native]::SetProcessDPIAware()
Add-Type -AssemblyName System.Windows.Forms

function Test-HasEmotionProperty($node) {
    if ($null -eq $node) { return $false }
    if ($node -is [System.Management.Automation.PSCustomObject]) {
        foreach ($pr in $node.PSObject.Properties) {
            if ($pr.Name -match 'emotion') { return $true }
            if (Test-HasEmotionProperty $pr.Value) { return $true }
        }
    }
    return $false
}

# Runs one launch. Returns @{ Result = PASS|FAIL|INCONCLUSIVE; Reason; Visible; Samples }
function Invoke-Launch([string]$label, [bool]$expressive, [string]$packDir) {
    $dataDir = Join-Path $env:TEMP ('dp-p9-' + [guid]::NewGuid())
    New-Item -ItemType Directory -Path $dataDir | Out-Null
    $env:DESKTOPPET_DATA_DIR = $dataDir
    if ($packDir) { $env:DESKTOPPET_PACK_DIR = $packDir }
    $pet = $null
    $res = @{ Result = 'FAIL'; Reason = ''; Visible = $false; Samples = 0 }
    try {
        $wa = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
        $cx = [int]($wa.X + $wa.Width / 2)
        $cy = [int]($wa.Y + $wa.Height / 2)
        $nowUtc = (Get-Date).ToUniversalTime().ToString('o')
        # Hunger 100 = full. Energy stays well above the go-home threshold (25) so the pet is not sent into its house
        # (EnterSleep hides the window); happiness stays low (sad) to keep the expressive path exercised.
        $state = '{"schemaVersion":2,"petX":' + $cx + ',"petY":' + $cy + ',"hunger":60.0,"energy":60.0,"happiness":15.0,"needsSavedUtc":"' + $nowUtc + '"}'
        $statePath = Join-Path $dataDir 'state.json'
        $settingsPath = Join-Path $dataDir 'settings.json'
        Set-Content -Path $statePath -Value $state -Encoding UTF8
        $sv = '{"schemaVersion":2,"firstRunDone":true,"expressiveAnimations":' + $(if ($expressive) { 'true' } else { 'false' }) + '}'
        Set-Content -Path $settingsPath -Value $sv -Encoding UTF8

        $pet = Start-Process -FilePath $ExePath -PassThru
        Start-Sleep -Seconds 2
        if ($pet.HasExited) { $res.Reason = "app exited during startup"; return $res }
        $appPid = [uint32]$pet.Id
        $alive = $true
        for ($i = 0; $i -lt $RunSeconds; $i++) {
            if ($pet.HasExited) { $alive = $false; break }
            if ([P9Native]::AnyVisible('DesktopPet.PetWindow', $appPid)) { $res.Samples++ }
            Start-Sleep -Seconds 1
        }
        $minVisible = [int][math]::Ceiling($RunSeconds * $MinVisibleFraction)
        $res.Visible = ($res.Samples -ge $minVisible)
        if (-not $alive -or $pet.HasExited) { $res.Reason = "app exited during the run"; return $res }

        # Hide-reason summary (counts only: no titles, no content) printed before the data dir is cleaned up.
        $hideSummary = 'no hide/sleep log lines'
        $logDir0 = Join-Path $dataDir 'logs'
        if (Test-Path $logDir0) {
            $lines = @(Get-ChildItem -Path $logDir0 -File -Recurse -ErrorAction SilentlyContinue | ForEach-Object {
                Get-Content -Path $_.FullName -ErrorAction SilentlyContinue })
            $fs = @($lines | Where-Object { $_ -match 'Fullscreen hide' }).Count
            $ph = @($lines | Where-Object { $_ -match 'Prop hide' }).Count
            $ss = @($lines | Where-Object { $_ -match 'sleep start' }).Count
            $se = @($lines | Where-Object { $_ -match 'sleep end' }).Count
            $hideSummary = "hide log lines: Fullscreen hide=$fs, Prop hide=$ph, sleep start=$ss, sleep end=$se"
        }
        Write-Output ("  [{0}] visible samples {1} of {2} (need >= {3}); {4}" -f $label, $res.Samples, $RunSeconds, $minVisible, $hideSummary)

        $fail = $null
        $logDir = Join-Path $dataDir 'logs'
        if (Test-Path $logDir) {
            $bad = Get-ChildItem -Path $logDir -File -Recurse -ErrorAction SilentlyContinue | ForEach-Object {
                Select-String -Path $_.FullName -Pattern '^\S+\s+(ERROR|FATAL)\b' -ErrorAction SilentlyContinue
            } | Select-Object -First 1
            if ($bad) { $fail = "log contains an ERROR or FATAL line" }
        }
        if (-not $fail) {
            try {
                $s = Get-Content -Raw -Path $settingsPath | ConvertFrom-Json
                if ($s.schemaVersion -ne 2) { $fail = "settings.json schemaVersion is not 2" }
                elseif ([bool]$s.expressiveAnimations -ne $expressive) { $fail = "settings.json expressiveAnimations changed" }
            } catch { $fail = "settings.json does not parse" }
        }
        if (-not $fail) {
            try {
                $st = Get-Content -Raw -Path $statePath | ConvertFrom-Json
                if (Test-HasEmotionProperty $st) { $fail = "state.json has an 'emotion' property (D-13)" }
            } catch { $fail = "state.json does not parse" }
        }
        if (-not $fail -and ((Test-Path ($statePath + '.bad')) -or (Test-Path ($settingsPath + '.bad')))) { $fail = "a .bad file exists" }

        if ($fail) { $res.Result = 'FAIL'; $res.Reason = $fail }
        elseif (-not $res.Visible) { $res.Result = 'INCONCLUSIVE'; $res.Reason = "pet visible in only $($res.Samples) of $RunSeconds samples (need >= $minVisible, D-30)" }
        else { $res.Result = 'PASS'; $res.Reason = "alive, visible in $($res.Samples) of $RunSeconds samples, logs clean, settings and state valid" }
        return $res
    }
    catch { $res.Result = 'FAIL'; $res.Reason = $_.Exception.Message; return $res }
    finally {
        if ($pet -and -not $pet.HasExited) { Stop-Process -Id $pet.Id -Force -ErrorAction SilentlyContinue }
        Start-Sleep -Milliseconds 300
        Remove-Item Env:DESKTOPPET_DATA_DIR -ErrorAction SilentlyContinue
        Remove-Item Env:DESKTOPPET_PACK_DIR -ErrorAction SilentlyContinue
        Remove-Item -Recurse -Force $dataDir -ErrorAction SilentlyContinue
    }
}

if (-not (Test-Path $ExePath)) { Write-Output "FAIL phase9-smoke (exe not found: $ExePath)"; exit 1 }
if (Get-Process -Name DesktopPet -ErrorAction SilentlyContinue) {
    Write-Output "FAIL phase9-smoke (a DesktopPet process is already running; close it first, this script does not kill foreign instances)"
    exit 1
}

$on = Invoke-Launch 'on' $true ''
Write-Output ("expressive ON : {0} ({1})  PetVisible={2}" -f $on.Result, $on.Reason, $on.Visible)
$off = $null
if (-not (Get-Process -Name DesktopPet -ErrorAction SilentlyContinue)) {
    $off = Invoke-Launch 'off' $false ''
    Write-Output ("expressive OFF: {0} ({1})  PetVisible={2}" -f $off.Result, $off.Reason, $off.Visible)
}

# Candidate pack (D-33): third launch, script-only env var for the child process.
$cand = $CandidatePackDir
if (-not $cand) {
    $repoCand = Join-Path (Split-Path -Parent $PSScriptRoot) 'assets/builtin-pack-v2'
    if (Test-Path $repoCand) { $cand = $repoCand }
}
$candRes = $null
if ($cand -and (Test-Path $cand)) {
    $tmpPack = Join-Path $env:TEMP ('dp-p9-pack-' + [guid]::NewGuid())
    New-Item -ItemType Directory -Path $tmpPack | Out-Null
    try {
        Copy-Item -Path (Join-Path $cand '*') -Destination $tmpPack -Recurse -Force
        $candRes = Invoke-Launch 'candidate' $true $tmpPack
    }
    finally { Remove-Item -Recurse -Force $tmpPack -ErrorAction SilentlyContinue }
    Write-Output ("phase9-smoke candidate: {0} ({1})  PetVisible={2}" -f $candRes.Result, $candRes.Reason, $candRes.Visible)
}
else { Write-Output "phase9-smoke candidate: NOT RUN (no candidate pack folder found)" }

# Shipped-pack verdict (candidate never changes it)
$results = @($on); if ($off) { $results += $off }
$code = 0
if ($results.Count -lt 2) { Write-Output "FAIL phase9-smoke (a DesktopPet process appeared during the run)"; $code = 1 }
elseif ($results | Where-Object { $_.Result -eq 'FAIL' }) {
    $first = ($results | Where-Object { $_.Result -eq 'FAIL' } | Select-Object -First 1).Reason
    Write-Output "FAIL phase9-smoke ($first)"; $code = 1
}
elseif ($results | Where-Object { $_.Result -eq 'INCONCLUSIVE' }) {
    Write-Output "INCONCLUSIVE phase9-smoke (pet hidden)"; $code = 3
}
else { Write-Output "PASS phase9-smoke (expressive ON and OFF, PetVisible=True)"; $code = 0 }
exit $code
