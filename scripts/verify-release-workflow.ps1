[CmdletBinding()]
param(
    [string]$CiPath = '.github/workflows/ci.yml',
    [string]$ReleasePath = '.github/workflows/release.yml',
    [string]$SpikePath = '.planning/phases/08-distribution-release-hardening/08-SIGN-SPIKE.md'
)

# Phase 8 (D-25): static lint of the two workflow files. Plain text and regex only; nothing is run or contacted.
# Exit 1 only on FAIL lines. Known WARN: third-party actions not yet pinned to a full commit SHA.
$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
Set-Location $repoRoot

$script:fails = 0
function Pass([string]$m) { Write-Host ('PASS {0}' -f $m) }
function Fail([string]$m) { Write-Host ('FAIL {0}' -f $m); $script:fails++ }
function Check([bool]$ok, [string]$m) { if ($ok) { Pass $m } else { Fail $m } }

foreach ($p in $CiPath, $ReleasePath) {
    if (-not (Test-Path -LiteralPath $p)) { Fail ('missing file {0}' -f $p) }
}
if ($script:fails -gt 0) { exit 1 }

$ciRaw = Get-Content -LiteralPath $CiPath -Raw
$relRaw = Get-Content -LiteralPath $ReleasePath -Raw
$ciLines = @(Get-Content -LiteralPath $CiPath)
$relLines = @(Get-Content -LiteralPath $ReleasePath)

# Lines without full-line comments (comments may mention words that must not appear in commands).
function Get-CodeLines([string[]]$lines) {
    $out = New-Object System.Collections.Generic.List[object]
    for ($i = 0; $i -lt $lines.Count; $i++) {
        if ($lines[$i] -notmatch '^\s*#') { $out.Add([pscustomobject]@{ N = $i; Text = $lines[$i] }) }
    }
    return ,$out
}
$relCode = Get-CodeLines $relLines
$ciCode = Get-CodeLines $ciLines

function First-Index($code, [string]$pattern) {
    foreach ($l in $code) { if ($l.Text -match $pattern) { return $l.N } }
    return -1
}

# 1. No publish flag anywhere (raw text, including comments).
Check (($relRaw -notmatch '--publish') -and ($ciRaw -notmatch '--publish')) 'no publish flag in either workflow (draft only)'

# 2. Top-level permissions, least privilege.
Check ($relRaw -match '(?m)^permissions:\s*\r?\n\s+contents:\s*read\b') 'release.yml top-level permissions contents: read'
Check ($ciRaw -match '(?m)^permissions:\s*\r?\n\s+contents:\s*read\b') 'ci.yml top-level permissions contents: read'

# 3. contents: write only inside the sign-pack-draft job.
$job = ''
$inJobs = $false
$writeJobs = New-Object System.Collections.Generic.List[string]
foreach ($l in $relCode) {
    if ($l.Text -match '^jobs:\s*$') { $inJobs = $true; continue }
    if (-not $inJobs) {
        if ($l.Text -match '^\s*contents:\s*write') { $writeJobs.Add('(top level)') }
        continue
    }
    if ($l.Text -match '^  ([A-Za-z0-9_-]+):\s*$') { $job = $Matches[1]; continue }
    if ($l.Text -match '^\s*contents:\s*write') { $writeJobs.Add($job) }
}
$badWrite = @($writeJobs | Where-Object { $_ -ne 'sign-pack-draft' })
Check (($writeJobs.Count -ge 1) -and ($badWrite.Count -eq 0)) 'contents: write appears only in the sign-pack-draft job'
Check ($ciRaw -notmatch 'contents:\s*write') 'ci.yml never asks for contents: write'

# 4. Environment, tag trigger, version flags.
Check ($relRaw -match '(?m)^\s+environment:\s*\S+') 'release.yml uses a GitHub Environment (environment:)'
Check ($relRaw -match "(?s)on:\s*\r?\n\s+push:\s*\r?\n\s+tags:\s*\r?\n\s+-\s*'v\*\.\*\.\*'") 'release.yml trigger is push of tags v*.*.* only'
Check ($relRaw -match '-p:Version') 'release.yml passes -p:Version to publish'
Check ($relRaw -match '-RequireTimestamp') 'release.yml gates on verify-signatures -RequireTimestamp'
Check ($relRaw -match '--shortcuts StartMenuRoot') 'release.yml packs with --shortcuts StartMenuRoot'
Check ($relRaw -match 'SemVer') 'release.yml validates the tag as SemVer before use'

# 5. Step order: publish < pack < verify-signatures < vpk upload.
$iPublish = First-Index $relCode 'dotnet\s+publish'
$iPack = First-Index $relCode 'vpk\s+pack'
$iVerify = First-Index $relCode 'verify-signatures\.ps1.*-RequireTimestamp'
$iUpload = First-Index $relCode 'vpk\s+upload\s+github'
Check (($iPublish -ge 0) -and ($iPack -gt $iPublish) -and ($iVerify -gt $iPack) -and ($iUpload -gt $iVerify)) 'step order publish < pack < verify-signatures < vpk upload'

# 6. vpk pin (W-7).
$pinText = 'dotnet tool install --global vpk --version 1.2.161'
Check ($relRaw.Contains($pinText)) 'release.yml installs vpk with the exact pin'
$iInstall = First-Index $relCode ([regex]::Escape($pinText))
$iFirstUse = First-Index $relCode '(pack\.ps1|\bvpk\s+(pack|upload))'
Check (($iInstall -ge 0) -and ($iFirstUse -gt $iInstall)) 'vpk install step comes before the first pack.ps1 or vpk use'
$unpinned = @($relCode | Where-Object { ($_.Text -match 'dotnet\s+tool\s+install') -and ($_.Text -match '\bvpk\b') -and ($_.Text -notmatch '--version\s+\S+') })
Check ($unpinned.Count -eq 0) 'no vpk install line lacks --version'

# 7. ci.yml: no secrets, no upload.
Check ($ciRaw -notmatch 'secrets\.') 'ci.yml has no secrets reference'
Check ($ciRaw -notmatch 'vpk\s+upload') 'ci.yml does not upload'

# 8. D-09: workflows work without the private files.
Check (($relRaw -notmatch '\.planning') -and ($ciRaw -notmatch '\.planning') -and ($relRaw -notmatch 'manual-check') -and ($ciRaw -notmatch 'manual-check')) 'workflows never reference .planning or manual-check.md'

# 9. Third-party actions must be pinned to full commit SHAs (D-25, pinned 2026-12-08).
$count = 0
foreach ($code in @($relCode, $ciCode)) {
    foreach ($l in $code) {
        if ($l.Text -match '^\s*-?\s*uses:\s*(\S+)') {
            $ref = $Matches[1]
            if ($ref -notmatch '@[0-9a-f]{40}$') { $count++ }
        }
    }
}
Check ($count -eq 0) 'every third-party action is pinned to a full commit SHA'

# 10. Signing order matches the spike (W15).
if (-not (Test-Path -LiteralPath $SpikePath)) {
    Write-Host ('SKIP signing-order check: spike record not present (maintainer-only file): {0}' -f $SpikePath)
} else {
    $order = ''
    foreach ($s in (Get-Content -LiteralPath $SpikePath)) {
        if ($s -match '^SIGNING_ORDER:\s*(\S+)') { $order = $Matches[1]; break }
    }
    if ($order -eq '') {
        Fail 'SIGNING_ORDER line missing in the spike file'
    } else {
        $signLines = @($relCode | Where-Object { $_.Text -match 'signpath/github-action-submit-signing-request' })
        $afterPack = @($signLines | Where-Object { $_.N -gt $iPack })
        $hasTemplate = ($relCode | Where-Object { $_.Text -match '--signTemplate' } | Measure-Object).Count -gt 0
        if ($order -eq 'two-stage') {
            Check (($afterPack.Count -ge 1) -and (-not $hasTemplate)) 'signing order matches spike (two-stage: second SignPath submission after pack, no --signTemplate)'
        } elseif ($order -eq 'signTemplate') {
            $packLine = if ($iPack -ge 0) { $relLines[$iPack] } else { '' }
            Check (($packLine -match '--signTemplate') -and ($afterPack.Count -eq 0)) 'signing order matches spike (signTemplate on pack, no post-pack SignPath submission)'
        } else {
            Fail ('unknown SIGNING_ORDER value: {0}' -f $order)
        }
    }
}

if ($script:fails -gt 0) { Write-Host ('{0} FAIL' -f $script:fails); exit 1 }
Write-Host 'OK: workflow lint passed'
exit 0
