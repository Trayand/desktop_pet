<#
Creates throwaway test packs for the pack manual checks (MC-32, MC-33, MC-34, MC-36) under
%TEMP%\desktoppet-test-packs and prints the exact commands to run. Safe to re-run: it rebuilds the folders.
Run from the desktop_pet folder:  powershell -ExecutionPolicy Bypass -File scripts\make-test-packs.ps1
#>
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$repo = Split-Path -Parent $PSScriptRoot
$builtin = Join-Path $repo 'assets\builtin-pack'
$example = Join-Path $repo 'examples\example-pack'
$exe = Join-Path $repo 'src\DesktopPet.App\bin\Debug\net10.0-windows10.0.17763.0\DesktopPet.exe'
$root = Join-Path $env:TEMP 'desktoppet-test-packs'
$log = Join-Path $env:APPDATA 'DesktopPet\logs\desktoppet.log'

if (Test-Path -LiteralPath $root) { Remove-Item -LiteralPath $root -Recurse -Force }
New-Item -ItemType Directory -Path $root | Out-Null

# MC-32: manifest whose file escapes the pack folder. No image is needed.
$evil = Join-Path $root 'evil-traversal'
New-Item -ItemType Directory -Path $evil | Out-Null
$json = '{"schemaVersion":1,"name":"Evil","frameWidth":64,"frameHeight":64,"facesLeft":false,"animations":{"idle":{"file":"../evil.png","fps":4,"loop":true},"walk":{"file":"walk.png","fps":8,"loop":true},"held":{"file":"held.png","fps":1,"loop":true}}}'
Set-Content -LiteralPath (Join-Path $evil 'pack.json') -Value $json -Encoding UTF8

# MC-33: copy of the built-in pack with idle.png redrawn in different colours (same size, same frame count).
$swap = Join-Path $root 'swapped art'
Copy-Item -LiteralPath $builtin -Destination $swap -Recurse
$srcPath = Join-Path $builtin 'idle.png'
$src = [System.Drawing.Bitmap]::FromFile($srcPath)
try {
    $bmp = New-Object System.Drawing.Bitmap($src.Width, $src.Height)
    for ($x = 0; $x -lt $src.Width; $x++) {
        for ($y = 0; $y -lt $src.Height; $y++) {
            $c = $src.GetPixel($x, $y)
            $bmp.SetPixel($x, $y, [System.Drawing.Color]::FromArgb($c.A, $c.B, $c.R, $c.G))
        }
    }
    $bmp.Save((Join-Path $swap 'idle.png'), [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
} finally { $src.Dispose() }

# MC-36: copy of the built-in pack with idle.png cut to its first 200 bytes (valid PNG header, broken data).
$cut = Join-Path $root 'truncated art'
Copy-Item -LiteralPath $builtin -Destination $cut -Recurse
$idle = Join-Path $cut 'idle.png'
$bytes = [System.IO.File]::ReadAllBytes($idle)
$short = New-Object byte[] 200
[Array]::Copy($bytes, $short, 200)
[System.IO.File]::WriteAllBytes($idle, $short)

function Show-Case($title, $folder) {
    Write-Host ''
    Write-Host "=== $title ===" -ForegroundColor Cyan
    Write-Host "`$env:DESKTOPPET_PACK_DIR = '$folder'"
    Write-Host "Start-Process -FilePath '$exe'"
}

Write-Host "Test packs created in: $root"
Show-Case 'MC-32 traversal pack (expect: built-in pet, ONE balloon, no dialog)' $evil
Show-Case 'MC-33 swapped art (expect: recoloured pet, no balloon, no dialog)' $swap
Show-Case 'MC-34 example pack (expect: different pet, 4-frame walk, no balloon)' $example
Show-Case 'MC-36 truncated art (expect: built-in pet, ONE balloon, no dialog)' $cut
Write-Host ''
Write-Host '=== After EACH case ===' -ForegroundColor Cyan
Write-Host 'Quit the pet from its tray menu (or: Stop-Process -Name DesktopPet -Force), then run:'
Write-Host 'Remove-Item Env:DESKTOPPET_PACK_DIR'
Write-Host 'Read the end of the log with:'
Write-Host "Get-Content -LiteralPath '$log' -Tail 15"
Write-Host '(If that says the file does not exist, nothing was logged, which is the expected result for MC-33 and MC-34.)'
