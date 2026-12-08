param(
    [string]$Version = "0.1.0",
    [string]$PublishDir = "artifacts/publish",
    [string]$OutDir = "artifacts/releases",
    [string]$ReleaseNotes = "",
    [switch]$CheckFlagsOnly,
    [switch]$SelfTestVersionCheck
)

# Local, offline pack: publishes a self-contained win-x64 build and packs an UNSIGNED local Velopack installer.
# Signing and releasing happen only in the CI workflow (08-05, 08-08). This script contacts no network.
# vpk is assumed to be installed already as a global dotnet tool (CI pin: 1.2.161); this script never installs it.
$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
Set-Location $repoRoot

# Make sure the dotnet global tools folder is on PATH for this session.
$tools = Join-Path $env:USERPROFILE '.dotnet\tools'
if (($env:PATH -split ';') -notcontains $tools) { $env:PATH = "$env:PATH;$tools" }

function Run([scriptblock]$cmd) {
    & $cmd
    if ($LASTEXITCODE -ne 0) { Write-Error "command failed with exit code ${LASTEXITCODE}: $cmd"; exit 1 }
}

# Exact equality of the version text before the first '+' (not 'starts with').
function Test-ProductVersionMatches([string]$ProductVersion, [string]$Version) {
    if ([string]::IsNullOrEmpty($ProductVersion)) { return $false }
    $plus = $ProductVersion.IndexOf('+')
    if ($plus -ge 0) { $core = $ProductVersion.Substring(0, $plus) } else { $core = $ProductVersion }
    return ($core -ceq $Version)
}

if ($SelfTestVersionCheck) {
    $facts = @(
        @('0.1.0', '0.1.0', $true),
        @('0.1.0+abc123', '0.1.0', $true),
        @('0.1.01', '0.1.0', $false),
        @('0.1.0-beta+abc123', '0.1.0', $false),
        @('0.1.0.1', '0.1.0', $false),
        @('0.1.1', '0.1.0', $false)
    )
    $bad = 0
    foreach ($f in $facts) {
        $got = Test-ProductVersionMatches $f[0] $f[1]
        if ($got -ne $f[2]) { Write-Host ("FAIL: ('{0}','{1}') expected {2} got {3}" -f $f[0], $f[1], $f[2], $got); $bad++ }
        else { Write-Host ("PASS: ('{0}','{1}') = {2}" -f $f[0], $f[1], $got) }
    }
    if ($bad -gt 0) { exit 1 }
    exit 0
}

$vpkLine = (& dotnet tool list -g 2>$null | Where-Object { $_ -match '^\s*vpk\s' } | Select-Object -First 1)
$vpkVersion = if ($vpkLine) { ($vpkLine -split '\s+')[1] } else { 'not installed (global dotnet tool)' }
if ($CheckFlagsOnly) {
    $help = (& vpk pack --help 2>&1 | Out-String)
    $missing = @()
    foreach ($flag in '--shortcuts', '--packTitle', '--packAuthors', '--releaseNotes', '--channel', '--icon', '--packId', '--packVersion', '--packDir', '--mainExe', '--outputDir') {
        if ($help -notmatch [regex]::Escape($flag)) { $missing += $flag }
    }
    if ($help -notmatch 'StartMenuRoot') { $missing += 'StartMenuRoot (shortcut location value)' }
    if ($missing.Count -gt 0) { Write-Host "MISSING vpk pack flags: $($missing -join ', ')"; exit 1 }
    Write-Host "All intended vpk pack flags present."
    exit 0
}

if ($Version -notmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$') { Write-Error "Version '$Version' is not SemVer (e.g. 0.1.0)"; exit 1 }
if ($ReleaseNotes -ne '' -and -not (Test-Path -LiteralPath $ReleaseNotes -PathType Leaf)) { Write-Error "ReleaseNotes file not found: $ReleaseNotes"; exit 1 }
if ($vpkVersion -notmatch '1\.2\.161') { Write-Host "WARN: vpk version is '$vpkVersion', expected 1.2.161 (CI pin)." }

function Resolve-Safe([string]$p, [string]$name) {
    if ([string]::IsNullOrWhiteSpace($p)) { Write-Error "$name is empty"; exit 1 }
    $full = [System.IO.Path]::GetFullPath((Join-Path (Get-Location).Path $p))
    $trim = $full.TrimEnd('\')
    if ($trim -ieq $repoRoot.TrimEnd('\')) { Write-Error "$name must not be the repo root"; exit 1 }
    if ($trim.Length -le 3) { Write-Error "$name must not be a drive root"; exit 1 }
    return $full
}
$publishFull = Resolve-Safe $PublishDir 'PublishDir'
$outFull = Resolve-Safe $OutDir 'OutDir'

Write-Host "UNSIGNED local pack, version $Version (not a release build)"
Remove-Item -Recurse -Force $publishFull -ErrorAction SilentlyContinue

Run { dotnet publish src/DesktopPet.App -c Release -r win-x64 --self-contained true "-p:Version=$Version" -o $publishFull }

$exe = Join-Path $publishFull 'DesktopPet.exe'
$productVersion = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($exe).ProductVersion
if (-not (Test-ProductVersionMatches $productVersion $Version)) {
    Write-Error "ProductVersion '$productVersion' of published DesktopPet.exe does not equal '$Version'"
    exit 1
}
Write-Host "ProductVersion check OK: $productVersion"

$packArgs = @(
    'pack', '-u', 'DesktopPet', '-v', $Version, '-p', $publishFull, '-e', 'DesktopPet.exe', '-o', $outFull,
    '--icon', 'assets/placeholder/app.ico',
    '--shortcuts', 'StartMenuRoot',
    '--packTitle', 'Desktop Pet',
    '--packAuthors', 'Desktop Pet contributors'
)
if ($ReleaseNotes -ne '') { $packArgs += @('--releaseNotes', (Resolve-Path -LiteralPath $ReleaseNotes).Path) }
Run { vpk @packArgs }

Get-ChildItem $outFull
exit 0
