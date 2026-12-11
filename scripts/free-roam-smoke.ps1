param(
    [string]$ExePath = "src/DesktopPet.App/bin/Debug/net10.0-windows10.0.17763.0/DesktopPet.exe",
    [ValidateSet("desktop", "taskbar")]
    [string]$Movement = "desktop",
    [int]$RunSeconds = 150,
    [int]$SampleMs = 250,
    [double]$MinVisibleFraction = 0.6,
    [switch]$KeepLogs,
    [switch]$RealShell,
    [switch]$SelfCheck
)

# Whole-desktop movement smoke ("Where your pet walks"). Automated only, no manual step.
# Launches the app once with a fresh temp DESKTOPPET_DATA_DIR, a seeded settings.json (movement desktop or taskbar,
# activity chaotic so the pet moves soon, cursor chase off so the cursor does not steer it, first run done) and a seeded
# state.json (pet in the middle of the primary work area, needs at 60 so it is not sent into its house). It then samples
# the pet window (class DesktopPet.PetWindow, owned by the started PID) every SampleMs for RunSeconds with GetWindowRect and
# the work area of the monitor the window is on (MonitorFromWindow + GetMonitorInfo, per-monitor DPI aware).
#
# -Movement desktop asserts:
#   1. no visible sample overlaps the taskbar: the window rect stays inside its monitor's work area (2 px tolerance);
#   2. different Y positions: the window bottom spreads at least max(100 px, 1.5 sprite heights), at least 3 distinct
#      half-sprite bands are visited, and at least 20% of the visible samples are clearly above the floor line
#      (bottom more than max(20 px, half a sprite) above the work-area bottom), so it is not stuck on the taskbar;
#   3. different X positions: the window left spreads at least max(100 px, 1.5 sprite widths);
#   4. no jitter: never more than 6 consecutive moves that reverse direction by at most 6 px each;
#   5. not stuck in a corner: fewer than 90% of the visible samples touch two work-area edges at once.
# -Movement taskbar (the platformer default, unchanged) asserts that no sample reaches past a taskbar edge (an edge where
#   the work area is inset from the monitor; 2 px tolerance), plus at least 50% of the visible samples stand on the floor
#   line (bottom within 3 px of the work-area bottom); fewer is INCONCLUSIVE (it may be on window tops). The platformer's
#   known overhang at a plain screen edge (the sprite is wider than the body that climbs the edge) is only reported.
# Both: the log has the expected "movement <mode>" line (desktop only; taskbar is the default and is not logged) and no
# ERROR or FATAL line, the app stays alive. Fewer than MinVisibleFraction visible samples, or a pet that barely moved,
# is INCONCLUSIVE (exit 3), never PASS. Exit codes: 0 PASS, 1 FAIL, 3 INCONCLUSIVE.
# Informational: the number of "icon rest" log lines (whole desktop: the pet rested on a desktop icon). They need the real,
# read-only icon reader: pass -RealShell (otherwise DESKTOPPET_SHELL=none and the count is 0). -KeepLogs keeps the temp data
# dir (logs) and prints its path; the first overlapping samples are listed by sample time and px past each edge.
# A DesktopPet process that this script did not start (for example the owner's own copy) holds the single-instance
# mutex, so a second copy would exit at once: the script then reports INCONCLUSIVE and touches nothing.
# Never touches the real %APPDATA%\DesktopPet, kills only the PID it started, reads no window titles and prints no
# absolute coordinates (only spreads, counts and fractions).
$ErrorActionPreference = 'Stop'

if ($SelfCheck) {
    $errors = $null
    $tokens = $null
    [void][System.Management.Automation.Language.Parser]::ParseFile($PSCommandPath, [ref]$tokens, [ref]$errors)
    if ($errors -and $errors.Count -gt 0) { Write-Output "FAIL free-roam-smoke selfcheck ($($errors[0].Message))"; exit 1 }
    Write-Output "OK free-roam-smoke selfcheck"
    exit 0
}

Add-Type -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class FrNative {
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] public struct MONITORINFO { public int cbSize; public RECT rcMonitor; public RECT rcWork; public uint dwFlags; }
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
    [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO mi);
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr ctx);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    public static void DpiAware() {
        // Per-monitor v2 like the app, so rects and work areas are physical pixels on every monitor.
        try { if (SetProcessDpiAwarenessContext(new IntPtr(-4))) return; } catch { }
        SetProcessDPIAware();
    }
    public static IntPtr FindPet(string cls, uint ownerPid) {
        IntPtr found = IntPtr.Zero;
        EnumWindows((h, l) => {
            var sb = new StringBuilder(256);
            GetClassName(h, sb, 256);
            if (sb.ToString() == cls) {
                uint pid; GetWindowThreadProcessId(h, out pid);
                if (pid == ownerPid) { found = h; return false; }
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }
    // Window rect, its monitor's work area and monitor rect: l t r b wl wt wr wb ml mt mr mb. Null when the window is gone.
    public static int[] Sample(IntPtr h) {
        RECT r;
        if (!IsWindow(h) || !GetWindowRect(h, out r)) return null;
        var mi = new MONITORINFO(); mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
        var m = MonitorFromWindow(h, 2); // MONITOR_DEFAULTTONEAREST
        if (m == IntPtr.Zero || !GetMonitorInfo(m, ref mi)) return null;
        return new[] { r.Left, r.Top, r.Right, r.Bottom, mi.rcWork.Left, mi.rcWork.Top, mi.rcWork.Right, mi.rcWork.Bottom,
            mi.rcMonitor.Left, mi.rcMonitor.Top, mi.rcMonitor.Right, mi.rcMonitor.Bottom };
    }
}
"@
[FrNative]::DpiAware()
Add-Type -AssemblyName System.Windows.Forms

$name = "free-roam-smoke ($Movement)"
if (-not (Test-Path $ExePath)) { Write-Output "FAIL $name (exe not found: $ExePath)"; exit 1 }
if (Get-Process -Name DesktopPet -ErrorAction SilentlyContinue) {
    Write-Output "INCONCLUSIVE $name (a DesktopPet process this script did not start is running and holds the single-instance mutex; close it first, this script does not kill foreign instances)"
    exit 3
}

$dataDir = Join-Path ([IO.Path]::GetTempPath()) ("dpet-free-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $dataDir | Out-Null
$env:DESKTOPPET_DATA_DIR = $dataDir
# Null desktop shell by default: the app never reads the real desktop icons. -RealShell lets it read icon positions (read-only;
# writes stay behind the prank gates, which are off in the seeded settings) so a whole-desktop pet can rest on icons.
if (-not $RealShell) { $env:DESKTOPPET_SHELL = "none" }
$pet = $null
$code = 1
try {
    $wa = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
    $tlx = [int]($wa.X + $wa.Width / 2 - 32)
    $tly = [int]($wa.Y + $wa.Height / 2 - 32)
    $nowUtc = (Get-Date).ToUniversalTime().ToString('o')
    $state = '{"schemaVersion":2,"petX":' + $tlx + ',"petY":' + $tly + ',"hunger":60.0,"energy":60.0,"happiness":60.0,"needsSavedUtc":"' + $nowUtc + '"}'
    Set-Content -Path (Join-Path $dataDir 'state.json') -Value $state -Encoding UTF8
    $settings = '{"schemaVersion":2,"firstRunDone":true,"activity":"chaotic","chase":false,"movement":"' + $Movement + '"}'
    Set-Content -Path (Join-Path $dataDir 'settings.json') -Value $settings -Encoding UTF8

    $pet = Start-Process -FilePath $ExePath -PassThru
    $appPid = [uint32]$pet.Id
    $h = [IntPtr]::Zero
    for ($i = 0; $i -lt 40 -and $h -eq [IntPtr]::Zero; $i++) {
        Start-Sleep -Milliseconds 250
        if ($pet.HasExited) { break }
        $h = [FrNative]::FindPet('DesktopPet.PetWindow', $appPid)
    }
    if ($pet.HasExited) { throw "app exited during startup" }
    if ($h -eq [IntPtr]::Zero) { throw "no DesktopPet.PetWindow owned by the started PID" }
    Start-Sleep -Seconds 3 # settle: first frames, settings applied

    $samples = New-Object System.Collections.Generic.List[object]
    $total = [int][math]::Floor($RunSeconds * 1000 / $SampleMs)
    $alive = $true
    for ($i = 0; $i -lt $total; $i++) {
        if ($pet.HasExited) { $alive = $false; break }
        if ([FrNative]::IsWindowVisible($h)) {
            $s = [FrNative]::Sample($h)
            if ($s) { $samples.Add($s) }
        }
        Start-Sleep -Milliseconds $SampleMs
    }
    if (-not $alive -or $pet.HasExited) { throw ("app exited during the run (exit code " + $pet.ExitCode + ")") }

    # Analysis (relative numbers only).
    $tol = 2
    $n = $samples.Count
    $overlaps = 0; $maxOver = 0; $edgeOver = 0; $maxEdgeOver = 0; $overNotes = @(); $idx = 0
    $minL = [int]::MaxValue; $maxL = [int]::MinValue; $minB = [int]::MaxValue; $maxB = [int]::MinValue
    $offFloor = 0; $onFloor = 0; $cornered = 0; $moves = 0
    $bands = @{}
    $revRun = 0; $maxRevRun = 0
    $prev = $null; $lastMove = $null
    $petH = 0; $petW = 0
    foreach ($s in $samples) {
        $l = $s[0]; $t = $s[1]; $r = $s[2]; $b = $s[3]; $wl = $s[4]; $wt = $s[5]; $wr = $s[6]; $wb = $s[7]
        $petW = $r - $l; $petH = $b - $t
        $ml = $s[8]; $mt = $s[9]; $mr = $s[10]; $mb = $s[11]
        # Overhang past each work-area edge, and past the taskbar edges only (where the work area is inset from the monitor).
        $oL = $wl - $l; $oR = $r - $wr; $oT = $wt - $t; $oB = $b - $wb
        $over = [math]::Max([math]::Max($oL, $oR), [math]::Max($oT, $oB))
        $overBar = 0
        if ($wl -gt $ml) { $overBar = [math]::Max($overBar, $oL) }
        if ($wr -lt $mr) { $overBar = [math]::Max($overBar, $oR) }
        if ($wt -gt $mt) { $overBar = [math]::Max($overBar, $oT) }
        if ($wb -lt $mb) { $overBar = [math]::Max($overBar, $oB) }
        if ($over -gt $tol) { $edgeOver++; if ($over -gt $maxEdgeOver) { $maxEdgeOver = $over } }
        $counted = if ($Movement -eq 'desktop') { $over } else { $overBar }
        if ($counted -gt $tol) {
            $overlaps++; if ($counted -gt $maxOver) { $maxOver = $counted }
            if ($overNotes.Count -lt 8) { $overNotes += ("t={0:N1}s L{1} R{2} T{3} B{4}" -f ($idx * $SampleMs / 1000.0), $oL, $oR, $oT, $oB) }
        }
        $idx++
        if ($l -lt $minL) { $minL = $l }; if ($l -gt $maxL) { $maxL = $l }
        if ($b -lt $minB) { $minB = $b }; if ($b -gt $maxB) { $maxB = $b }
        if ([math]::Abs($wb - $b) -le 3) { $onFloor++ }
        if ($wb - $b -gt [math]::Max(20, $petH / 2)) { $offFloor++ }
        $bands[[int][math]::Floor(($wb - $b) / [math]::Max(1, $petH / 2))] = $true
        $nearX = ([math]::Abs($l - $wl) -le $tol) -or ([math]::Abs($wr - $r) -le $tol)
        $nearY = ([math]::Abs($t - $wt) -le $tol) -or ([math]::Abs($wb - $b) -le $tol)
        if ($nearX -and $nearY) { $cornered++ }
        if ($prev) {
            $dx = $l - $prev[0]; $dy = $b - $prev[3]
            if ($dx -ne 0 -or $dy -ne 0) {
                $moves++
                $small = ([math]::Abs($dx) -le 6) -and ([math]::Abs($dy) -le 6)
                if ($lastMove -and $small -and $lastMove.Small -and (($dx * $lastMove.Dx + $dy * $lastMove.Dy) -lt 0)) {
                    $revRun++; if ($revRun -gt $maxRevRun) { $maxRevRun = $revRun }
                } else { $revRun = 0 }
                $lastMove = @{ Dx = $dx; Dy = $dy; Small = $small }
            }
        }
        $prev = $s
    }
    $minVisible = [int][math]::Ceiling($total * $MinVisibleFraction)
    $xSpread = if ($n -gt 0) { $maxL - $minL } else { 0 }
    $ySpread = if ($n -gt 0) { $maxB - $minB } else { 0 }
    $needX = [math]::Max(100, 1.5 * $petW)
    $needY = [math]::Max(100, 1.5 * $petH)
    $pct = { param($k) if ($n -gt 0) { [math]::Round(100.0 * $k / $n, 1) } else { 0 } }

    # Log checks (counts only).
    $lines = @()
    $logDir = Join-Path $dataDir 'logs'
    if (Test-Path $logDir) {
        $lines = @(Get-ChildItem -Path $logDir -File -Recurse -ErrorAction SilentlyContinue | ForEach-Object {
            Get-Content -Path $_.FullName -ErrorAction SilentlyContinue })
    }
    $errLines = @($lines | Where-Object { $_ -match '^\S+\s+(ERROR|FATAL)\b' }).Count
    $moveLine = @($lines | Where-Object { $_ -match 'movement desktop' }).Count
    $iconRests = @($lines | Where-Object { $_ -match "INFO\s+icon rest\s*$" }).Count

    Write-Output ("  samples visible {0} of {1} (need >= {2}); pet {3}x{4} px; moves {5}" -f $n, $total, $minVisible, $petW, $petH, $moves)
    Write-Output ("  X spread {0} px (need >= {1}); Y spread {2} px (need >= {3}); Y bands {4}" -f $xSpread, $needX, $ySpread, $needY, $bands.Count)
    Write-Output ("  off the floor line {0}% ; on the floor line {1}% ; cornered {2}% ; taskbar-side overlaps {3} (max {4} px) ; any work-area edge overhang {5} (max {6} px)" -f (& $pct $offFloor), (& $pct $onFloor), (& $pct $cornered), $overlaps, $maxOver, $edgeOver, $maxEdgeOver)
    if ($overNotes.Count -gt 0) { Write-Output ("  first overlaps (sample time, px past left/right/top/bottom): " + ($overNotes -join "; ")) }
    Write-Output ("  longest small back-and-forth run {0} moves (limit 6); log ERROR/FATAL lines {1}; 'movement desktop' lines {2}; 'icon rest' lines {3} (informational{4})" -f $maxRevRun, $errLines, $moveLine, $iconRests, $(if ($RealShell) { '' } else { '; 0 expected without -RealShell' }))

    $fail = $null; $inconclusive = $null
    if ($errLines -gt 0) { $fail = "log has $errLines ERROR/FATAL line(s)" }
    elseif ($overlaps -gt 0) { $fail = $(if ($Movement -eq 'desktop') { "pet window left the work area" } else { "pet window reached over the taskbar" }) + " in $overlaps sample(s), max $maxOver px" }
    elseif ($Movement -eq 'desktop' -and $moveLine -lt 1) { $fail = "no 'movement desktop' log line: the seeded setting did not take effect" }
    elseif ($maxRevRun -gt 6) { $fail = "jitter: $maxRevRun consecutive small back-and-forth moves" }
    elseif ($n -lt $minVisible) { $inconclusive = "pet visible in only $n of $total samples (need >= $minVisible)" }
    elseif ($moves -lt 10) { $inconclusive = "pet barely moved ($moves moves in $n samples)" }
    elseif ($Movement -eq 'desktop') {
        if ($ySpread -lt $needY -or $bands.Count -lt 3) { $fail = "Y spread $ySpread px over $($bands.Count) band(s): not walking up and down" }
        elseif ($offFloor -lt 0.2 * $n) { $fail = "only $(& $pct $offFloor)% of samples above the floor line: stuck on the taskbar" }
        elseif ($xSpread -lt $needX) { $fail = "X spread $xSpread px: not walking sideways" }
        elseif ($cornered -ge 0.9 * $n) { $fail = "cornered in $(& $pct $cornered)% of samples" }
    }
    else {
        if ($onFloor -lt 0.5 * $n) { $inconclusive = "only $(& $pct $onFloor)% of samples on the floor line (it may be on window tops)" }
    }

    if ($fail) { Write-Output "FAIL $name ($fail)"; $code = 1 }
    elseif ($inconclusive) { Write-Output "INCONCLUSIVE $name ($inconclusive)"; $code = 3 }
    else {
        Write-Output ("PASS {0} ({1} visible samples, X spread {2} px, Y spread {3} px, no overlap, no jitter)" -f $name, $n, $xSpread, $ySpread)
        $code = 0
    }
}
catch { Write-Output "FAIL $name ($($_.Exception.Message))"; $code = 1 }
finally {
    if ($pet -and -not $pet.HasExited) { Stop-Process -Id $pet.Id -Force -ErrorAction SilentlyContinue }
    Start-Sleep -Milliseconds 300
    Remove-Item Env:DESKTOPPET_DATA_DIR -ErrorAction SilentlyContinue
    Remove-Item Env:DESKTOPPET_SHELL -ErrorAction SilentlyContinue
    if ($KeepLogs) { Write-Output "  data dir kept: $dataDir" } else { Remove-Item -Recurse -Force $dataDir -ErrorAction SilentlyContinue }
}
exit $code
