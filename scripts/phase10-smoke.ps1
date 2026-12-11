param(
    [string]$ExePath = "src/DesktopPet.App/bin/Debug/net10.0-windows10.0.17763.0/DesktopPet.exe",
    [int]$RunSeconds = 25,
    [double]$MinVisibleFraction = 0.6
)

# Phase 10 smoke (REACT-01, REACT-02, D-26, D-30). Automated only, no manual step. Launches the app at most twice,
# each with a fresh temp DESKTOPPET_DATA_DIR, a seeded state.json and a seeded settings.json:
#   1. playful ON  (playfulDodge, reactTimeOfDay, reactBattery, reactWindows all true)
#   2. playful OFF (all four false)
# For RunSeconds it samples every second that the process is alive and the pet window (class DesktopPet.PetWindow,
# owned by the started PID) is visible. Afterwards: no ERROR/FATAL log line, settings.json parses with schemaVersion 2
# and the four values unchanged, state.json parses and no property name matches dodge, react, battery, notif, title or
# process, no .bad file, every log line containing 'React:' matches the allowlist ('React: dodge', 'React: time morning',
# 'React: time night', 'React: battery low', 'React: windows burst', 'React: window closed', nothing after them), the
# OFF run has zero React: lines. Fewer than 60% visible samples = INCONCLUSIVE (exit 3), never PASS (D-30). Prints
# hide-reason counts only.
# Both runs seed activity "calm": HouseNapPolicy never starts a spontaneous house nap on Calm, and a 30-90 s nap inside
# the house used to hide the pet for most of the 25 s run (INCONCLUSIVE). Calm does not gate the time-of-day, battery or
# window reactions; it does turn off the playful dodge, which this smoke cannot trigger anyway (it never moves the mouse).
# Never touches the real %APPDATA%\DesktopPet, refuses to run when DesktopPet is already running, kills only the PID
# it started, creates no registry key, prints no coordinates and no window titles.
$ErrorActionPreference = 'Stop'

Add-Type -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class P10Native {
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
[void][P10Native]::SetProcessDPIAware()
Add-Type -AssemblyName System.Windows.Forms

$privacyPattern = 'dodge|react|battery|notif|title|process'
$reactAllow = 'React: (dodge|time morning|time night|battery low|windows burst|window closed)\s*$'

function Test-HasPrivateProperty($node) {
    if ($null -eq $node) { return $false }
    if ($node -is [System.Management.Automation.PSCustomObject]) {
        foreach ($pr in $node.PSObject.Properties) {
            # LastNotifiedVersion is the Phase 8 update-notice version string (PetStateFile), not reaction data.
            if ($pr.Name -ne 'LastNotifiedVersion' -and $pr.Name -match $privacyPattern) { return $true }
            if (Test-HasPrivateProperty $pr.Value) { return $true }
        }
    }
    return $false
}

# Runs one launch. Returns @{ Result = PASS|FAIL|INCONCLUSIVE; Reason; Visible; Samples; ReactCount }
function Invoke-Launch([string]$label, [bool]$playfulOn) {
    $dataDir = Join-Path $env:TEMP ('dp-p10-' + [guid]::NewGuid())
    New-Item -ItemType Directory -Path $dataDir | Out-Null
    $env:DESKTOPPET_DATA_DIR = $dataDir
    $pet = $null
    $res = @{ Result = 'FAIL'; Reason = ''; Visible = $false; Samples = 0; ReactCount = 0 }
    try {
        $wa = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
        $cx = [int]($wa.X + $wa.Width / 2)
        $cy = [int]($wa.Y + $wa.Height / 2)
        $nowUtc = (Get-Date).ToUniversalTime().ToString('o')
        # Hunger 60 and energy 60 stay well above the go-home thresholds so the pet is not sent into its house
        # (EnterSleep hides the window); happiness 60 is comfortable.
        $state = '{"schemaVersion":2,"petX":' + $cx + ',"petY":' + $cy + ',"hunger":60.0,"energy":60.0,"happiness":60.0,"needsSavedUtc":"' + $nowUtc + '"}'
        $statePath = Join-Path $dataDir 'state.json'
        $settingsPath = Join-Path $dataDir 'settings.json'
        Set-Content -Path $statePath -Value $state -Encoding UTF8
        $flag = $(if ($playfulOn) { 'true' } else { 'false' })
        $sv = '{"schemaVersion":2,"firstRunDone":true,"activity":"calm","playfulDodge":' + $flag + ',"reactTimeOfDay":' + $flag + ',"reactBattery":' + $flag + ',"reactWindows":' + $flag + '}'
        Set-Content -Path $settingsPath -Value $sv -Encoding UTF8

        $pet = Start-Process -FilePath $ExePath -PassThru
        Start-Sleep -Seconds 2
        if ($pet.HasExited) { $res.Reason = "app exited during startup"; return $res }
        $appPid = [uint32]$pet.Id
        $alive = $true
        for ($i = 0; $i -lt $RunSeconds; $i++) {
            if ($pet.HasExited) { $alive = $false; break }
            if ([P10Native]::AnyVisible('DesktopPet.PetWindow', $appPid)) { $res.Samples++ }
            Start-Sleep -Seconds 1
        }
        $minVisible = [int][math]::Ceiling($RunSeconds * $MinVisibleFraction)
        $res.Visible = ($res.Samples -ge $minVisible)
        if (-not $alive -or $pet.HasExited) { $res.Reason = "app exited during the run"; return $res }

        # Log summary (counts only: no titles, no content) printed before the data dir is cleaned up.
        $logDir = Join-Path $dataDir 'logs'
        $lines = @()
        if (Test-Path $logDir) {
            $lines = @(Get-ChildItem -Path $logDir -File -Recurse -ErrorAction SilentlyContinue | ForEach-Object {
                Get-Content -Path $_.FullName -ErrorAction SilentlyContinue })
        }
        $fs = @($lines | Where-Object { $_ -match 'Fullscreen hide' }).Count
        $ph = @($lines | Where-Object { $_ -match 'Prop hide' }).Count
        $ss = @($lines | Where-Object { $_ -match 'sleep start' }).Count
        $se = @($lines | Where-Object { $_ -match 'sleep end' }).Count
        $reactLines = @($lines | Where-Object { $_ -match 'React:' })
        $res.ReactCount = $reactLines.Count
        $hideSummary = "hide log lines: Fullscreen hide=$fs, Prop hide=$ph, sleep start=$ss, sleep end=$se; React lines=$($reactLines.Count)"
        Write-Host ("  [{0}] visible samples {1} of {2} (need >= {3}); {4}" -f $label, $res.Samples, $RunSeconds, $minVisible, $hideSummary)

        $fail = $null
        if (@($lines | Where-Object { $_ -match '^\S+\s+(ERROR|FATAL)\b' }).Count -gt 0) { $fail = "log contains an ERROR or FATAL line" }
        if (-not $fail) {
            $badReact = @($reactLines | Where-Object { $_ -notmatch $reactAllow }).Count
            if ($badReact -gt 0) { $fail = "$badReact React: log line(s) outside the allowlist" }
            elseif (-not $playfulOn -and $reactLines.Count -gt 0) { $fail = "playful OFF run produced React: log lines" }
        }
        if (-not $fail) {
            try {
                $s = Get-Content -Raw -Path $settingsPath | ConvertFrom-Json
                if ($s.schemaVersion -ne 2) { $fail = "settings.json schemaVersion is not 2" }
                elseif ($s.activity -ne 'calm') { $fail = "settings.json activity is not the seeded calm (house naps could have run)" }
                elseif (([bool]$s.playfulDodge -ne $playfulOn) -or ([bool]$s.reactTimeOfDay -ne $playfulOn) -or
                        ([bool]$s.reactBattery -ne $playfulOn) -or ([bool]$s.reactWindows -ne $playfulOn)) { $fail = "settings.json playful values changed" }
            } catch { $fail = "settings.json does not parse" }
        }
        if (-not $fail) {
            try {
                $st = Get-Content -Raw -Path $statePath | ConvertFrom-Json
                if (Test-HasPrivateProperty $st) { $fail = "state.json has a property that matches the privacy pattern" }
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
        Remove-Item -Recurse -Force $dataDir -ErrorAction SilentlyContinue
    }
}

if (-not (Test-Path $ExePath)) { Write-Output "FAIL phase10-smoke (exe not found: $ExePath)"; exit 1 }
if (Get-Process -Name DesktopPet -ErrorAction SilentlyContinue) {
    Write-Output "FAIL phase10-smoke (a DesktopPet process is already running; close it first, this script does not kill foreign instances)"
    exit 1
}

$on = Invoke-Launch 'on' $true
Write-Output ("playful ON : {0} ({1})  PetVisible={2}" -f $on.Result, $on.Reason, $on.Visible)
$off = $null
if (-not (Get-Process -Name DesktopPet -ErrorAction SilentlyContinue)) {
    $off = Invoke-Launch 'off' $false
    Write-Output ("playful OFF: {0} ({1})  PetVisible={2}" -f $off.Result, $off.Reason, $off.Visible)
}

$results = @($on); if ($off) { $results += $off }
$code = 0
if ($results.Count -lt 2) { Write-Output "FAIL phase10-smoke (a DesktopPet process appeared during the run)"; $code = 1 }
elseif ($results | Where-Object { $_.Result -eq 'FAIL' }) {
    $first = ($results | Where-Object { $_.Result -eq 'FAIL' } | Select-Object -First 1).Reason
    Write-Output "FAIL phase10-smoke ($first)"; $code = 1
}
elseif ($results | Where-Object { $_.Result -eq 'INCONCLUSIVE' }) {
    Write-Output "INCONCLUSIVE phase10-smoke (pet hidden)"; $code = 3
}
else { Write-Output "PASS phase10-smoke (playful ON and OFF, PetVisible=True)"; $code = 0 }
exit $code
