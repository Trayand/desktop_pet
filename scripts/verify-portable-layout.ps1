param(
    [string]$Zip = ""
)

# Lists the Portable zip (no extraction, no execution) and checks the DIST-01 layout.
$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
if ($Zip -eq "") {
    $Zip = (Get-ChildItem (Join-Path $repoRoot 'artifacts/releases') -Filter '*-Portable.zip' -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1 -ExpandProperty FullName)
} else {
    $Zip = (Get-ChildItem -Path $Zip -ErrorAction Stop | Sort-Object LastWriteTime -Descending | Select-Object -First 1 -ExpandProperty FullName)
}
if (-not $Zip) { Write-Host "FAIL: no Portable zip found"; exit 1 }
Write-Host "Zip: $Zip"

Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [System.IO.Compression.ZipFile]::OpenRead($Zip)
try { $names = @($archive.Entries | ForEach-Object { $_.FullName.Replace('\', '/') }) }
finally { $archive.Dispose() }

$fail = 0
# vpk 1.2.161 names the root stub after --packTitle ("Desktop Pet.exe"); older packs without a title used "DesktopPet.exe".
foreach ($want in 'Update.exe', '.portable', 'current/DesktopPet.exe') {
    if ($names -contains $want) { Write-Host "PASS: $want present" }
    else { Write-Host "FAIL: $want missing"; $fail++ }
}
$stub = @($names | Where-Object { $_ -ceq 'Desktop Pet.exe' -or $_ -ceq 'DesktopPet.exe' })
if ($stub.Count -ge 1) { Write-Host ('PASS: root stub present ({0})' -f ($stub -join ', ')) }
else { Write-Host 'FAIL: root stub (Desktop Pet.exe or DesktopPet.exe) missing'; $fail++ }
if ($fail -gt 0) { exit 1 }
exit 0
