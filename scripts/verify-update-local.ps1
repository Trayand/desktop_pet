param(
    [switch]$CorruptPackage,
    [string]$ResultsFile = ""
)

# D-22 spike: builds a two-version (0.1.0 -> 0.1.1) local Velopack feed in a scratch folder, fully offline, and checks its
# shape (releases.win.json, full packages, delta package). It never runs Setup.exe, Update.exe or the app against the feed,
# installs nothing, and never calls vpk upload/download or any network. The apply step is TECH-blocked: UpdateManager needs
# an installed app; orchestration is covered by the fake IUpdateSource tests (UpdateCoordinatorTests).
# -CorruptPackage: copies the feed, flips one byte in the 0.1.1 full package copy, and asserts the SHA256 no longer matches
# the one listed in releases.win.json (pure file check).
$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
Set-Location $repoRoot
if (-not $ResultsFile) { $ResultsFile = Join-Path $repoRoot '.planning/phases/08-distribution-release-hardening/08-PROBE-RESULTS.md' }

$tools = Join-Path $env:USERPROFILE '.dotnet\tools'
if (($env:PATH -split ';') -notcontains $tools) { $env:PATH = "$env:PATH;$tools" }

$scratch = Join-Path $env:TEMP ('dp-updfeed-' + [guid]::NewGuid().ToString('N'))
$publish = Join-Path $scratch 'publish'
$feed = Join-Path $scratch 'feed'
$failures = New-Object System.Collections.Generic.List[string]
function Check([bool]$cond, [string]$what) {
    if ($cond) { Write-Output "  ok: $what" } else { Write-Output "  FAIL: $what"; $script:failures.Add($what) }
}

try {
    New-Item -ItemType Directory -Path $publish, $feed | Out-Null
    Write-Output 'Publishing once (self-contained win-x64) into scratch...'
    & dotnet publish src/DesktopPet.App -c Release -r win-x64 --self-contained true -o $publish --nologo -v q | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed' }

    foreach ($v in '0.1.0', '0.1.1') {
        Write-Output "vpk pack $v (offline)..."
        & vpk pack -u DesktopPet -v $v -p $publish -e DesktopPet.exe -o $feed --icon assets/placeholder/app.ico --shortcuts StartMenuRoot --packTitle 'Desktop Pet' --packAuthors 'Desktop Pet contributors' | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "vpk pack $v failed" }
    }

    $releasesJson = Join-Path $feed 'releases.win.json'
    Check (Test-Path -LiteralPath $releasesJson) 'releases.win.json exists'
    $json = $null
    if (Test-Path -LiteralPath $releasesJson) { $json = Get-Content -LiteralPath $releasesJson -Raw | ConvertFrom-Json }
    $assets = @()
    if ($json) { $assets = @($json.Assets) }
    foreach ($v in '0.1.0', '0.1.1') {
        Check (@($assets | Where-Object { $_.Version -eq $v -and $_.Type -eq 'Full' }).Count -eq 1) "releases.win.json lists Full $v"
        Check (Test-Path (Join-Path $feed "DesktopPet-$v-full.nupkg")) "full nupkg $v exists"
    }
    Check (@($assets | Where-Object { $_.Version -eq '0.1.1' -and $_.Type -eq 'Delta' }).Count -eq 1) 'releases.win.json lists Delta 0.1.1'
    Check (Test-Path (Join-Path $feed 'DesktopPet-0.1.1-delta.nupkg')) 'delta nupkg 0.1.1 exists'

    if ($CorruptPackage) {
        Write-Output 'Corrupt-package check (copy only)...'
        $copy = Join-Path $scratch 'feed-corrupt'
        Copy-Item -LiteralPath $feed -Destination $copy -Recurse
        $pkg = Join-Path $copy 'DesktopPet-0.1.1-full.nupkg'
        $bytes = [System.IO.File]::ReadAllBytes($pkg)
        $bytes[[int]($bytes.Length / 2)] = $bytes[[int]($bytes.Length / 2)] -bxor 0xFF
        [System.IO.File]::WriteAllBytes($pkg, $bytes)
        $listed = ($assets | Where-Object { $_.Version -eq '0.1.1' -and $_.Type -eq 'Full' }).SHA256
        $actual = (Get-FileHash -Algorithm SHA256 -LiteralPath $pkg).Hash
        $orig = (Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $feed 'DesktopPet-0.1.1-full.nupkg')).Hash
        Check ($orig -ieq $listed) 'untouched 0.1.1 full package hash matches releases.win.json'
        Check ($actual -ine $listed) 'corrupted copy hash no longer matches releases.win.json'
    }
}
catch {
    Write-Output "FAIL: script error: $($_.Exception.Message)"
    $failures.Add("script error: $($_.Exception.Message)")
}
finally {
    if ($scratch -like (Join-Path $env:TEMP 'dp-updfeed-*')) { Remove-Item -LiteralPath $scratch -Recurse -Force -ErrorAction SilentlyContinue }
}

$verdict = if ($failures.Count -eq 0) { 'FEED-PASS' } else { 'FEED-FAIL' }
$apply = 'APPLY_STEP: TECH-BLOCKED (UpdateManager needs an installed app; nothing is installed; orchestration covered by UpdateCoordinatorTests with a fake IUpdateSource)'
Write-Output "UPDATE_LOCAL: $verdict"
Write-Output $apply

$section = @("## Update feed check (verify-update-local.ps1)", '', "UPDATE_LOCAL: $verdict", $apply, '')
foreach ($f in $failures) { $section += "- FAILED: $f" }
$text = ($section -join "`r`n")
if (-not (Test-Path -LiteralPath (Split-Path -Parent $ResultsFile))) {
    Write-Host ('SKIP record: results folder not present (maintainer-only): {0}' -f $ResultsFile)
} elseif (Test-Path -LiteralPath $ResultsFile) {
    $existing = Get-Content -LiteralPath $ResultsFile -Raw
    $idx = $existing.IndexOf('## Update feed check')
    if ($idx -ge 0) { $existing = $existing.Substring(0, $idx) }
    if (-not $existing.EndsWith("`n")) { $existing += "`r`n" }
    Set-Content -LiteralPath $ResultsFile -Value ($existing + $text + "`r`n") -NoNewline
} else {
    Set-Content -LiteralPath $ResultsFile -Value ($text + "`r`n") -NoNewline
}
if ($verdict -eq 'FEED-FAIL') { exit 1 }
exit 0
