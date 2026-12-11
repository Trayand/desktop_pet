param(
    [string]$ExePath = "src/DesktopPet.App/bin/Debug/net10.0-windows10.0.17763.0/DesktopPet.exe",
    [int]$CpuSeconds = 20,
    [switch]$RestOnly
)

# OVL-04 (pet part) fullscreen smoke: opens a borderless monitor-sized TopMost window on the monitor that contains the
# pet's centre, asserts the pet window hides, measures pet CPU while hidden (<= 0.5%), closes the helper and asserts the
# pet window is visible again. Uses a temp DESKTOPPET_DATA_DIR (never the real %APPDATA%\DesktopPet), refuses to run if
# DesktopPet is already running, and kills only the PIDs it started. Reads no window titles.
# Timing: the 5 s hide budget starts when the helper window is actually on screen (the helper writes a marker file from
# its Shown event), not when its PowerShell process is launched: a cold or busy PowerShell start can take several
# seconds and used to eat the whole budget. The pet window is looked up by the started PID only.
$ErrorActionPreference = 'Stop'

Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class FsNative {
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string title);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    // The pet window owned by the given PID only (never a pet window of another DesktopPet process).
    public static IntPtr FindForPid(string cls, uint ownerPid) {
        IntPtr h = IntPtr.Zero;
        while ((h = FindWindowEx(IntPtr.Zero, h, cls, null)) != IntPtr.Zero) {
            uint pid; GetWindowThreadProcessId(h, out pid);
            if (pid == ownerPid) return h;
        }
        return IntPtr.Zero;
    }
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
}
"@
[void][FsNative]::SetProcessDPIAware()
Add-Type -AssemblyName System.Windows.Forms

function Fail([string]$why) { throw $why }

if (-not (Test-Path $ExePath)) { Write-Output "FAIL fullscreen-smoke (exe not found: $ExePath)"; exit 1 }
if (Get-Process -Name DesktopPet -ErrorAction SilentlyContinue) {
    Write-Output "FAIL fullscreen-smoke (a DesktopPet process is already running; close it first, this script does not kill foreign instances)"
    exit 1
}

$dataDir = Join-Path $env:TEMP ('dp-fs-' + [guid]::NewGuid())
New-Item -ItemType Directory -Path $dataDir | Out-Null
$env:DESKTOPPET_DATA_DIR = $dataDir
if ($RestOnly) { $env:DESKTOPPET_REST_ONLY = '1' }
$pet = $null
$helper = $null
$code = 1
try {
    $pet = Start-Process -FilePath $ExePath -PassThru
    Start-Sleep -Seconds 3
    if ($pet.HasExited) { Fail "pet exited during startup" }

    $hwnd = [FsNative]::FindForPid("DesktopPet.PetWindow", [uint32]$pet.Id)
    if ($hwnd -eq [IntPtr]::Zero) { Fail "pet window not found" }
    if (-not [FsNative]::IsWindowVisible($hwnd)) { Fail "pet window not visible before the fullscreen window" }

    $r = New-Object FsNative+RECT
    if (-not [FsNative]::GetWindowRect($hwnd, [ref]$r)) { Write-Output "FAIL fullscreen-smoke (pet centre not on any monitor)"; exit 1 }
    $centre = New-Object System.Drawing.Point ([int](($r.Left + $r.Right) / 2)), ([int](($r.Top + $r.Bottom) / 2))
    $mon = $null
    foreach ($s in [System.Windows.Forms.Screen]::AllScreens) { if ($s.Bounds.Contains($centre)) { $mon = $s.Bounds } }
    if ($null -eq $mon) { Write-Output "FAIL fullscreen-smoke (pet centre not on any monitor)"; exit 1 }

    $helperScript = Join-Path $dataDir 'helper.ps1'
    $shownMarker = Join-Path $dataDir 'helper-shown.txt'
    @"
Add-Type -TypeDefinition 'using System.Runtime.InteropServices; public static class H { [DllImport("user32.dll")] public static extern bool SetProcessDPIAware(); }'
[void][H]::SetProcessDPIAware()
Add-Type -AssemblyName System.Windows.Forms
`$f = New-Object System.Windows.Forms.Form
`$f.FormBorderStyle = 'None'
`$f.StartPosition = 'Manual'
`$f.TopMost = `$true
`$f.ShowInTaskbar = `$false
`$f.Bounds = New-Object System.Drawing.Rectangle $($mon.X), $($mon.Y), $($mon.Width), $($mon.Height)
`$f.Add_Shown({ Set-Content -Path '$shownMarker' -Value 'shown' })
`$f.Show()
`$f.Activate()
[System.Windows.Forms.Application]::Run(`$f)
"@ | Set-Content -Path $helperScript -Encoding UTF8
    $helper = Start-Process -FilePath powershell -ArgumentList @('-NoProfile', '-STA', '-ExecutionPolicy', 'Bypass', '-File', $helperScript) -PassThru -WindowStyle Hidden

    # Wait (up to 60 s) for the helper window to be shown before starting the hide budget.
    $launch = [Diagnostics.Stopwatch]::StartNew()
    while (-not (Test-Path $shownMarker)) {
        if ($helper.HasExited) { Fail "fullscreen helper exited before its window was shown" }
        if ($launch.Elapsed.TotalSeconds -gt 60) { Fail "fullscreen helper window was not shown within 60 s" }
        Start-Sleep -Milliseconds 50
    }
    $helperStartMs = $launch.ElapsedMilliseconds

    # Same budget as before (25 x 200 ms = 5 s), now measured from the moment the window is on screen.
    $hidden = $false
    $shownAt = [Diagnostics.Stopwatch]::StartNew()
    for ($i = 0; $i -lt 25; $i++) {
        Start-Sleep -Milliseconds 200
        if (-not [FsNative]::IsWindowVisible($hwnd)) { $hidden = $true; break }
    }
    if (-not $hidden) { Fail "pet window did not hide under the monitor-sized window (helper start $helperStartMs ms, waited $($shownAt.ElapsedMilliseconds) ms after it was shown)" }
    $hideMs = $shownAt.ElapsedMilliseconds

    $pet.Refresh()
    $cpu0 = $pet.TotalProcessorTime
    Start-Sleep -Seconds $CpuSeconds
    $pet.Refresh()
    $cpu1 = $pet.TotalProcessorTime
    if ($pet.HasExited) { Fail "pet exited while hidden" }
    $pct = ($cpu1 - $cpu0).TotalSeconds / ($CpuSeconds * [Environment]::ProcessorCount) * 100
    if ($pct -gt 0.5) { Fail ("hidden CPU {0:N3}% exceeds 0.5%" -f $pct) }

    if ($helper -and -not $helper.HasExited) { Stop-Process -Id $helper.Id -Force -ErrorAction SilentlyContinue }
    $shown = $false
    for ($i = 0; $i -lt 25; $i++) {
        Start-Sleep -Milliseconds 200
        if ([FsNative]::IsWindowVisible($hwnd)) { $shown = $true; break }
    }
    if (-not $shown) { Fail "pet window did not return after the fullscreen window closed" }

    Start-Sleep -Milliseconds 500
    $log = Join-Path $dataDir 'logs/desktoppet.log'
    if (-not (Test-Path $log)) { Fail "no log written at $log" }
    $lines = Get-Content -Path $log
    $bad = $lines | Where-Object { $_ -match ' ERROR ' } | Select-Object -First 1
    if ($bad) { Fail "log contains an error: $bad" }
    if (-not ($lines | Where-Object { $_ -match 'Fullscreen hide' })) { Fail "no 'Fullscreen hide' log line" }
    if (-not ($lines | Where-Object { $_ -match 'Fullscreen show' })) { Fail "no 'Fullscreen show' log line" }

    Write-Output ("PASS fullscreen-smoke (hid and returned; helper start {2} ms, hid within {3} ms; hidden CPU {0:N3}% over {1} s)" -f $pct, $CpuSeconds, $helperStartMs, $hideMs)
    $code = 0
}
catch {
    Write-Output "FAIL fullscreen-smoke ($($_.Exception.Message))"
    $code = 1
}
finally {
    if ($helper -and -not $helper.HasExited) { Stop-Process -Id $helper.Id -Force -ErrorAction SilentlyContinue }
    if ($pet -and -not $pet.HasExited) { Stop-Process -Id $pet.Id -Force -ErrorAction SilentlyContinue }
    Start-Sleep -Milliseconds 300
    Remove-Item Env:DESKTOPPET_DATA_DIR -ErrorAction SilentlyContinue
    Remove-Item Env:DESKTOPPET_REST_ONLY -ErrorAction SilentlyContinue
    Remove-Item -Recurse -Force $dataDir -ErrorAction SilentlyContinue
}
exit $code
