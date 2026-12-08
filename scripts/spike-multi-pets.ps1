param(
    [int[]]$Counts = @(1, 2, 3, 4, 5),
    [int]$Seconds = 60,
    [int]$Repeats = 3,
    [switch]$CheckOnly
)

# Phase 11 D-27 throwaway multi-pet measurement spike launcher (Windows PowerShell 5.1, ASCII only).
# Builds tools/MultiPetSpike (N PetWindow instances on ONE LoopHost) into a temp --artifacts-path with the
# SPIKE_MULTIPET symbol APPENDED to the project's existing constants, runs each N Repeats times and reports
# the median CPU as a percentage of total machine CPU against 0.4 percent (0.5 budget with a 20 percent margin).
# Exit codes: 0 PASS, 1 FAIL, 2 refused (nothing started), 3 INCONCLUSIVE.
# Safety: refuses on a locked or non-interactive session, fullscreen or presentation state, or a running DesktopPet;
# never reads or writes the real data folder; kills only the PID it started; prints counts and numbers only.
# PASS or FAIL is trusted only when ALL N windows of class DesktopPet.PetWindow, owned by the spike PID, were
# visible at the start and at the end of a run. Anything else is INCONCLUSIVE and never reported as PASS.
$ErrorActionPreference = 'Stop'

Add-Type -TypeDefinition @"
using System;
using System.Text;
using System.Runtime.InteropServices;
public static class SpikeNative {
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
    // Counts every top-level window of the class owned by the pid; visible = how many of them are visible.
    public static void Count(string cls, uint ownerPid, out int total, out int visible) {
        int t = 0, v = 0;
        EnumWindows((h, l) => {
            var sb = new StringBuilder(256);
            GetClassName(h, sb, 256);
            if (sb.ToString() == cls) {
                uint pid; GetWindowThreadProcessId(h, out pid);
                if (pid == ownerPid) { t++; if (IsWindowVisible(h)) v++; }
            }
            return true;
        }, IntPtr.Zero);
        total = t; visible = v;
    }
    // 5 = QUNS_ACCEPTS_NOTIFICATIONS; -1 when the call fails.
    public static int NotificationState() {
        int s;
        return SHQueryUserNotificationState(out s) == 0 ? s : -1;
    }
}
"@

function Get-RefusalReason {
    if (-not [Environment]::UserInteractive) { return "session is not interactive" }
    if (Get-Process -Name LogonUI -ErrorAction SilentlyContinue) { return "session is locked (LogonUI is running)" }
    $state = [SpikeNative]::NotificationState()
    if ($state -ne 5) { return ("fullscreen or presentation state (notification state " + $state + ", expected 5)") }
    if (Get-Process -Name DesktopPet -ErrorAction SilentlyContinue) { return "a DesktopPet process is running (close it first)" }
    return $null
}

function Get-Median([double[]]$values) {
    $s = @($values | Sort-Object)
    $mid = [int][Math]::Floor($s.Count / 2)
    if ($s.Count % 2 -eq 1) { return $s[$mid] }
    return ($s[$mid - 1] + $s[$mid]) / 2
}

$logical = [Environment]::ProcessorCount
Write-Output ("LogicalProcessors=" + $logical)
$reason = Get-RefusalReason
if ($CheckOnly) {
    Write-Output ("Interactive=" + [Environment]::UserInteractive)
    Write-Output ("LogonUIRunning=" + [bool](Get-Process -Name LogonUI -ErrorAction SilentlyContinue))
    Write-Output ("NotificationState=" + [SpikeNative]::NotificationState() + " (5 = accepts notifications)")
    Write-Output ("DesktopPetRunning=" + [bool](Get-Process -Name DesktopPet -ErrorAction SilentlyContinue))
    if ($reason) { Write-Output ("CHECK refused: " + $reason) } else { Write-Output "CHECK ok: a real run would start" }
    exit 0
}
if ($reason) {
    Write-Output ("REFUSED spike-multi-pets (" + $reason + "); nothing was started")
    exit 2
}

$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$proj = Join-Path $root "tools/MultiPetSpike/MultiPetSpike.csproj"
$tmp = Join-Path ([IO.Path]::GetTempPath()) ("dpet-spike-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $tmp | Out-Null
$overall = 0
$maxPets = 0
$maxStillContiguous = $true
$anyInconclusive = $false
$rows = @()
$p = $null
try {
    # APPEND: global MSBuild properties are not expanded, so the literal text "$(DefineConstants);SPIKE_MULTIPET"
    # would REPLACE the constants. Read the project's real constants first and append the symbol to them.
    $existing = (& dotnet msbuild $proj "-p:Configuration=Release" "-getProperty:DefineConstants" | Out-String).Trim()
    if ($LASTEXITCODE -ne 0 -or -not $existing) { throw "could not read DefineConstants" }
    $define = ($existing -replace ";", "%3B") + "%3BSPIKE_MULTIPET"
    & dotnet build $proj -c Release --artifacts-path $tmp ("-p:DefineConstants=" + $define) | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "spike build failed" }
    $exe = Get-ChildItem -Path $tmp -Recurse -Filter MultiPetSpike.exe | Select-Object -First 1
    if (-not $exe) { throw "MultiPetSpike.exe not found in the temp artifacts path" }

    foreach ($n in $Counts) {
        $cpus = @()
        $conclusive = 0
        $perPetMb = @()
        for ($r = 1; $r -le $Repeats; $r++) {
            $reason = Get-RefusalReason
            if ($reason) {
                $rows += ("{0} | {1} | n/a | n/a | n/a | n/a | INCONCLUSIVE ({2})" -f $n, $r, $reason)
                $anyInconclusive = $true
                continue
            }
            $out = Join-Path $tmp ("out-" + $n + "-" + $r + ".txt")
            $p = Start-Process -FilePath $exe.FullName -ArgumentList @($n, ($Seconds + 25)) -PassThru -RedirectStandardOutput $out -WindowStyle Hidden
            Start-Sleep -Seconds 10   # settle
            $p.Refresh()
            $spikePid = [uint32]$p.Id
            $t0 = 0; $v0 = 0
            [SpikeNative]::Count('DesktopPet.PetWindow', $spikePid, [ref]$t0, [ref]$v0)
            $cpuStart = $p.TotalProcessorTime
            Start-Sleep -Seconds $Seconds
            $p.Refresh()
            $cpuEnd = $p.TotalProcessorTime
            $t1 = 0; $v1 = 0
            [SpikeNative]::Count('DesktopPet.PetWindow', $spikePid, [ref]$t1, [ref]$v1)
            $pct = ($cpuEnd - $cpuStart).TotalSeconds / ($Seconds * $logical) * 100
            $allVisible = ($t0 -eq $n -and $v0 -eq $n -and $t1 -eq $n -and $v1 -eq $n)
            # Let the spike finish by itself so it prints its private memory line; then force-stop only our PID.
            if (-not $p.WaitForExit(40000)) { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue }
            $lines = @(Get-Content -Path $out -ErrorAction SilentlyContinue)
            $fires = @($lines | Where-Object { $_ -match 'TimerFires/s=(\d+)' } | ForEach-Object { [double]$Matches[1] })
            $pres = @($lines | Where-Object { $_ -match 'presents/s=(\d+)' } | ForEach-Object { [double]$Matches[1] })
            $wakes = if ($fires.Count -gt 0 -and $fires[0] -ge 0) { ($fires | Measure-Object -Average).Average } else { -1 }
            $presAvg = if ($pres.Count -gt 0) { ($pres | Measure-Object -Average).Average } else { -1 }
            $mb = -1
            foreach ($l in $lines) { if ($l -match 'PrivateBytesPerPet=(\d+)') { $mb = [double]$Matches[1] / 1MB } }
            if ($allVisible) {
                $conclusive++
                $cpus += $pct
                if ($mb -ge 0) { $perPetMb += $mb }
                $verdict = "measured"
            } else {
                $verdict = ("INCONCLUSIVE (windows total/visible start {0}/{1} end {2}/{3}, expected {4})" -f $t0, $v0, $t1, $v1, $n)
                $anyInconclusive = $true
            }
            $rows += ("{0} | {1} | {2:N3}% | {3:N2} | {4:N2} | {5:N1} | {6}" -f $n, $r, $pct, $wakes, $presAvg, $mb, $verdict)
            Remove-Item -Path $out -Force -ErrorAction SilentlyContinue
            $p = $null
        }
        if ($conclusive -lt $Repeats) {
            $rows += ("{0} | median | n/a | n/a | n/a | n/a | INCONCLUSIVE ({1} of {2} repeats conclusive)" -f $n, $conclusive, $Repeats)
            $maxStillContiguous = $false
            continue
        }
        $med = Get-Median $cpus
        $mem = if ($perPetMb.Count -gt 0) { Get-Median $perPetMb } else { -1 }
        $ok = ($med -le 0.4)
        $rows += ("{0} | median | {1:N3}% | n/a | n/a | {2:N1} | {3}" -f $n, $med, $mem, $(if ($ok) { "PASS" } else { "FAIL" }))
        if ($ok -and $maxStillContiguous) { $maxPets = $n } else { $maxStillContiguous = $false; if (-not $ok) { $overall = 1 } }
    }
}
finally {
    if ($p -and -not $p.HasExited) { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue }
    Start-Sleep -Milliseconds 300
    Remove-Item -Recurse -Force $tmp -ErrorAction SilentlyContinue
}

Write-Output "N | repeat | CPU of machine | wakes/s | presents/s | private MB per pet | verdict"
$rows | ForEach-Object { Write-Output $_ }
if ($anyInconclusive) {
    Write-Output "Status: deferred"
    Write-Output "MaxPets: 3"
    Write-Output "SC4: UNMET"
    Write-Output "INCONCLUSIVE spike-multi-pets"
    exit 3
}
Write-Output "Status: measured"
Write-Output ("MaxPets: " + $maxPets)
Write-Output "SC4: MODELED (real app not measured)"
if ($overall -eq 1) { Write-Output "FAIL spike-multi-pets (at least one N is over 0.4 percent)"; exit 1 }
Write-Output "PASS spike-multi-pets"
exit 0
