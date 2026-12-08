param(
    [string]$ExePath = "src/DesktopPet.App/bin/Debug/net10.0-windows10.0.17763.0/DesktopPet.exe"
)

# OVL-06 message-level resilience smoke: sends the OS event messages the pet window listens for
# (display change, DPI change, work-area change, TaskbarCreated, session lock/unlock, suspend/resume)
# and asserts the pet survives, logs no errors and ends on a valid surface.
# It never touches the machine's real power, session or display state, and uses a temp data dir
# (never the real %APPDATA%\DesktopPet).
$ErrorActionPreference = 'Stop'

Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class Ovl06Native {
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string title);
    [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern uint RegisterWindowMessage(string s);
}
"@

if (-not (Test-Path $ExePath)) { Write-Output "FAIL ovl06 (exe not found: $ExePath)"; exit 1 }

if (Get-Process -Name DesktopPet -ErrorAction SilentlyContinue) {
    Write-Output "FAIL ovl06 (a DesktopPet process is already running; close it first, this script does not kill foreign instances)"
    exit 1
}

$dataDir = Join-Path $env:TEMP ('dp-ovl06-' + [guid]::NewGuid())
New-Item -ItemType Directory -Path $dataDir | Out-Null
$env:DESKTOPPET_DATA_DIR = $dataDir
$env:DESKTOPPET_PROBE = '1'
$p = $null
$code = 1
try {
    $p = Start-Process -FilePath $ExePath -PassThru
    Start-Sleep -Seconds 3
    if ($p.HasExited) { throw "pet exited during startup" }

    $hwnd = [Ovl06Native]::FindWindow("DesktopPet.PetWindow", $null)
    if ($hwnd -eq [IntPtr]::Zero) { throw "pet window not found" }

    $taskbarCreated = [Ovl06Native]::RegisterWindowMessage("TaskbarCreated")
    $messages = @(
        @{ Name = 'WM_DISPLAYCHANGE';        Msg = 0x007E; W = 0;    },
        @{ Name = 'WM_DPICHANGED';           Msg = 0x02E0; W = 0;    },
        @{ Name = 'WM_SETTINGCHANGE(47)';    Msg = 0x001A; W = 47;   },
        @{ Name = 'TaskbarCreated';          Msg = $taskbarCreated; W = 0 },
        @{ Name = 'WTS_SESSION_LOCK';        Msg = 0x02B1; W = 7;    },
        @{ Name = 'WTS_SESSION_UNLOCK';      Msg = 0x02B1; W = 8;    },
        @{ Name = 'WM_POWERBROADCAST(SUSPEND)'; Msg = 0x0218; W = 4; },
        @{ Name = 'WM_POWERBROADCAST(RESUME)';  Msg = 0x0218; W = 0x12 }
    )
    foreach ($m in $messages) {
        [void][Ovl06Native]::SendMessage($hwnd, [uint32]$m.Msg, [IntPtr]$m.W, [IntPtr]::Zero)
        Start-Sleep -Milliseconds 400
        $p.Refresh()
        if ($p.HasExited) { throw "pet exited after $($m.Name)" }
    }

    Start-Sleep -Milliseconds 2500   # second Revalidate pass (2000 ms)
    $p.Refresh()
    if ($p.HasExited) { throw "pet exited before the second revalidate pass" }

    $log = Join-Path $dataDir 'logs/desktoppet.log'
    if (-not (Test-Path $log)) { throw "no log written at $log (probe/revalidate did not run)" }
    $lines = Get-Content -Path $log
    $bad = $lines | Where-Object { $_ -match ' ERROR ' } | Select-Object -First 1
    if ($bad) { throw "log contains an error: $bad" }

    $probe = $lines | Where-Object { $_ -match 'PROBE pet cx=.* coversBody=' } | Select-Object -Last 1
    if (-not $probe) { throw "no 'PROBE pet' line: Revalidate never logged a position" }
    if ($probe -notmatch 'coversBody=True') { throw "pet not on a valid surface: $probe" }

    Write-Output "PASS ovl06 ($($probe.Trim()))"
    $code = 0
}
catch {
    Write-Output "FAIL ovl06 ($($_.Exception.Message))"
    $code = 1
}
finally {
    if ($p -and -not $p.HasExited) { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue }
    Start-Sleep -Milliseconds 300
    Remove-Item Env:DESKTOPPET_DATA_DIR -ErrorAction SilentlyContinue
    Remove-Item Env:DESKTOPPET_PROBE -ErrorAction SilentlyContinue
    Remove-Item -Recurse -Force $dataDir -ErrorAction SilentlyContinue
}
exit $code
