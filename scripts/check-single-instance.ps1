param(
    [string]$ExePath = "src/DesktopPet.App/bin/Debug/net10.0-windows10.0.17763.0/DesktopPet.exe"
)

# End-to-end skeleton smoke test: single instance + pet window class + extended styles.
$ErrorActionPreference = 'Stop'

function Cleanup {
    Get-Process -Name DesktopPet -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    if ($script:dataDir) {
        Start-Sleep -Milliseconds 300
        Remove-Item -Recurse -Force $script:dataDir -ErrorAction SilentlyContinue
    }
    Remove-Item Env:DESKTOPPET_DATA_DIR -ErrorAction SilentlyContinue
}

function Fail([string]$reason) {
    Write-Output "FAIL $reason"
    Cleanup
    exit 1
}

if (-not (Test-Path $ExePath)) { Fail "exe not found: $ExePath" }

Get-Process -Name DesktopPet -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 500

Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class PetWin32 {
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr FindWindow(string cls, string title);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    public static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);
}
"@

# Never touch the owner's real %APPDATA%\DesktopPet: use a fresh temp data dir.
$dataDir = Join-Path ([IO.Path]::GetTempPath()) ("dpet-check-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $dataDir | Out-Null
$env:DESKTOPPET_DATA_DIR = $dataDir

$p1 = Start-Process -FilePath $ExePath -PassThru
Start-Sleep -Seconds 3
$p2 = Start-Process -FilePath $ExePath -PassThru
Start-Sleep -Seconds 3

$count = @(Get-Process -Name DesktopPet -ErrorAction SilentlyContinue).Count
if ($count -ne 1) { Fail "expected exactly 1 DesktopPet process, found $count" }

$hwnd = [PetWin32]::FindWindow("DesktopPet.PetWindow", $null)
if ($hwnd -eq [IntPtr]::Zero) { Fail "no top-level window of class DesktopPet.PetWindow" }

$ex = [int64][PetWin32]::GetWindowLongPtr($hwnd, -20)
$required = @{ WS_EX_LAYERED = 0x80000; WS_EX_TOPMOST = 0x8; WS_EX_TOOLWINDOW = 0x80; WS_EX_NOACTIVATE = 0x8000000 }
foreach ($k in $required.Keys) {
    if (($ex -band $required[$k]) -eq 0) { Fail "pet window missing $k (ex style 0x$($ex.ToString('X')))" }
}

Get-Process -Name DesktopPet -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Write-Output "PASS single-instance"

# SHELL-05: data files live in %APPDATA%\DesktopPet and carry schemaVersion 1.
foreach ($name in @("settings.json", "state.json")) {
    $path = Join-Path $dataDir $name
    if (-not (Test-Path $path)) { Fail "missing $path" }
    if ((Get-Content -Raw $path) -notmatch '"schemaVersion":\s*1') { Fail "$path lacks schemaVersion 1" }
}
Write-Output "PASS appdata-files"
Cleanup
exit 0
