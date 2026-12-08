param(
    [string]$ExePath = "src/DesktopPet.App/bin/Debug/net10.0-windows10.0.17763.0/DesktopPet.exe",
    [int]$SaveWaitSeconds = 90
)

# Phase 5 smoke (OVL-04 props, HOME-01/D-11, D-19/HOME-05): starts the app with a temp DESKTOPPET_DATA_DIR and a v1
# state.json, asserts the house and bowl windows (class DesktopPet.PropWindow, owned by the started PID) are visible,
# hide under a monitor-sized TopMost window and return after it closes, then waits for the throttled needs save and
# asserts state.json is schemaVersion 2 with prop coordinates and no state.json.bad. Never touches the real
# %APPDATA%\DesktopPet, refuses to run if DesktopPet is already running, kills only the PID it started, reads no
# window titles and prints no coordinates.
$ErrorActionPreference = 'Stop'

Add-Type -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class P5Native {
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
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
[void][P5Native]::SetProcessDPIAware()
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

function Fail([string]$why) { throw $why }

if (-not (Test-Path $ExePath)) { Write-Output "FAIL phase5-smoke (exe not found: $ExePath)"; exit 1 }
if (Get-Process -Name DesktopPet -ErrorAction SilentlyContinue) {
    Write-Output "FAIL phase5-smoke (a DesktopPet process is already running; close it first, this script does not kill foreign instances)"
    exit 1
}

$dataDir = Join-Path $env:TEMP ('dp-p5-' + [guid]::NewGuid())
New-Item -ItemType Directory -Path $dataDir | Out-Null
$env:DESKTOPPET_DATA_DIR = $dataDir
$pet = $null
$helper = $null
$code = 1
try {
    $wa = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
    $cx = [int]($wa.X + $wa.Width / 2)
    $cy = [int]($wa.Y + $wa.Height / 2)
    $statePath = Join-Path $dataDir 'state.json'
    $v1 = '{"schemaVersion":1,"petX":' + $cx + ',"petY":' + $cy + '}'
    Set-Content -Path $statePath -Value $v1 -Encoding UTF8

    $pet = Start-Process -FilePath $ExePath -PassThru
    Start-Sleep -Seconds 2
    if ($pet.HasExited) { Fail "app exited during startup" }
    $appPid = [uint32]$pet.Id

    # Props present and visible (HOME-01, D-11)
    $props = @()
    for ($i = 0; $i -lt 50; $i++) {
        $props = @([P5Native]::FindByClass('DesktopPet.PropWindow', $appPid))
        if ($props.Count -eq 2) { break }
        Start-Sleep -Milliseconds 200
    }
    if ($props.Count -ne 2) { Fail ("expected 2 prop windows, found {0}" -f $props.Count) }
    $deadline = (Get-Date).AddSeconds(5)
    while ((Get-Date) -lt $deadline) {
        if ([P5Native]::IsWindowVisible($props[0]) -and [P5Native]::IsWindowVisible($props[1])) { break }
        Start-Sleep -Milliseconds 200
    }
    foreach ($p in $props) { if (-not [P5Native]::IsWindowVisible($p)) { Fail "a prop window is not visible on first run" } }

    # Monitor containing the first prop
    $r = New-Object P5Native+RECT
    if (-not [P5Native]::GetWindowRect($props[0], [ref]$r)) { Fail "prop rect unavailable" }
    $centre = New-Object System.Drawing.Point ([int](($r.Left + $r.Right) / 2)), ([int](($r.Top + $r.Bottom) / 2))
    $mon = $null
    foreach ($s in [System.Windows.Forms.Screen]::AllScreens) { if ($s.Bounds.Contains($centre)) { $mon = $s.Bounds } }
    if ($null -eq $mon) { Fail "prop centre not on any monitor" }

    $helperScript = Join-Path $dataDir 'helper.ps1'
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
`$f.Show()
`$f.Activate()
[System.Windows.Forms.Application]::Run(`$f)
"@ | Set-Content -Path $helperScript -Encoding UTF8
    $helper = Start-Process -FilePath powershell -ArgumentList @('-NoProfile', '-STA', '-ExecutionPolicy', 'Bypass', '-File', $helperScript) -PassThru -WindowStyle Hidden

    $hidden = $false
    $deadline = (Get-Date).AddSeconds(6)
    while ((Get-Date) -lt $deadline) {
        Start-Sleep -Milliseconds 200
        $props = @([P5Native]::FindByClass('DesktopPet.PropWindow', $appPid))
        if ($props.Count -eq 2 -and -not [P5Native]::IsWindowVisible($props[0]) -and -not [P5Native]::IsWindowVisible($props[1])) { $hidden = $true; break }
    }
    if (-not $hidden) { Fail "prop windows did not hide under the monitor-sized window" }

    if ($helper -and -not $helper.HasExited) { Stop-Process -Id $helper.Id -Force -ErrorAction SilentlyContinue }
    $shown = $false
    $deadline = (Get-Date).AddSeconds(6)
    while ((Get-Date) -lt $deadline) {
        Start-Sleep -Milliseconds 200
        $props = @([P5Native]::FindByClass('DesktopPet.PropWindow', $appPid))
        if ($props.Count -eq 2 -and [P5Native]::IsWindowVisible($props[0]) -and [P5Native]::IsWindowVisible($props[1])) { $shown = $true; break }
    }
    if (-not $shown) { Fail "prop windows did not return after the fullscreen window closed" }

    # Throttled needs save upgrades v1 to v2 (D-19, HOME-05)
    $state = $null
    $deadline = (Get-Date).AddSeconds($SaveWaitSeconds)
    while ((Get-Date) -lt $deadline) {
        if ($pet.HasExited) { Fail "app exited while waiting for the needs save" }
        try {
            $state = Get-Content -Raw -Path $statePath | ConvertFrom-Json
            if ($state.schemaVersion -eq 2) { break }
        } catch { }
        $state = $null
        Start-Sleep -Seconds 2
    }
    if ($null -eq $state -or $state.schemaVersion -ne 2) { Fail "state.json did not reach schemaVersion 2 within $SaveWaitSeconds s" }
    if ($null -eq $state.petX) { Fail "state.json lost petX" }
    if ($null -eq $state.houseX -or $null -eq $state.bowlX) { Fail "state.json has no prop coordinates" }
    if (Test-Path ($statePath + '.bad')) { Fail "state.json.bad exists" }

    Write-Output "PASS phase5-smoke (2 props visible, hid and returned, v1 state upgraded to v2 with props, no .bad)"
    $code = 0
}
catch {
    Write-Output "FAIL phase5-smoke ($($_.Exception.Message))"
    $code = 1
}
finally {
    if ($helper -and -not $helper.HasExited) { Stop-Process -Id $helper.Id -Force -ErrorAction SilentlyContinue }
    if ($pet -and -not $pet.HasExited) { Stop-Process -Id $pet.Id -Force -ErrorAction SilentlyContinue }
    Start-Sleep -Milliseconds 300
    Remove-Item Env:DESKTOPPET_DATA_DIR -ErrorAction SilentlyContinue
    Remove-Item -Recurse -Force $dataDir -ErrorAction SilentlyContinue
}
exit $code
