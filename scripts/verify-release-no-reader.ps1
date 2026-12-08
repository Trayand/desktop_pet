param(
    [string]$Dll = ""
)

# D-22 / T-08-55: the Release App assembly must contain no DESKTOPPET_UPDATE_SOURCE reader (that override is #if DEBUG only).
# Scans the DLL bytes for the UTF-8 and the UTF-16LE encodings of the variable name. Reads only; runs nothing.
$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
if ($Dll -eq "") {
    $found = Get-ChildItem -Path (Join-Path $repoRoot 'src/DesktopPet.App/bin/Release') -Filter 'DesktopPet.dll' -Recurse -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $found) { Write-Host 'FAIL: Release DesktopPet.dll not found; build with -c Release first'; exit 1 }
    $Dll = $found.FullName
}
if (-not (Test-Path -LiteralPath $Dll -PathType Leaf)) { Write-Host 'FAIL: DLL not found'; exit 1 }

function Find-Bytes([byte[]]$hay, [byte[]]$needle) {
    $limit = $hay.Length - $needle.Length
    for ($i = 0; $i -le $limit; $i++) {
        if ($hay[$i] -ne $needle[0]) { continue }
        $j = 1
        while ($j -lt $needle.Length -and $hay[$i + $j] -eq $needle[$j]) { $j++ }
        if ($j -eq $needle.Length) { return $i }
    }
    return -1
}

$bytes = [System.IO.File]::ReadAllBytes($Dll)
$name = 'DESKTOPPET_UPDATE_SOURCE'
$utf8 = [System.Text.Encoding]::UTF8.GetBytes($name)
$utf16 = [System.Text.Encoding]::Unicode.GetBytes($name)
$hit8 = Find-Bytes $bytes $utf8
$hit16 = Find-Bytes $bytes $utf16
if ($hit8 -ge 0 -or $hit16 -ge 0) {
    Write-Host ('FAIL: {0} found in {1} (utf8 offset {2}, utf16 offset {3})' -f $name, $Dll, $hit8, $hit16)
    exit 1
}
Write-Host 'OK no reader in Release'
Write-Host ('Scanned {0} ({1} bytes)' -f $Dll, $bytes.Length)
exit 0
