param(
    [string]$Path = '.planning/phases/08-distribution-release-hardening/08-VELOPACK-API.md'
)

# Verifies the resolved-API notes (D-17): the apply call is FOUND, nothing is NOT FOUND,
# and A3/A6/A9 each carry a recorded local status.
$ErrorActionPreference = 'Stop'

if (-not (Test-Path -LiteralPath $Path)) {
    Write-Output ('SKIP: API notes file is not present (maintainer-only file): {0}' -f $Path)
    exit 0
}

$text = Get-Content -LiteralPath $Path -Raw
$failed = $false

if ($text -notmatch '(?m)^\s*(-\s*)?WaitExitThenApplyUpdates: FOUND\s*$') {
    Write-Error 'Missing the line: WaitExitThenApplyUpdates: FOUND'
    $failed = $true
}

if ($text -match 'NOT FOUND') {
    Write-Error 'A name is marked NOT FOUND; resolve it or ask the owner.'
    $failed = $true
}

foreach ($id in 'A3', 'A6', 'A9') {
    $pattern = '(?m)^.*\b{0}\b.*(CONFIRMED-LOCAL|CONTRADICTED-LOCAL|UNVERIFIED-NEEDS-NETWORK-OR-INSTALL).*$' -f $id
    if ($text -notmatch $pattern) {
        Write-Error ('Assumption {0} has no status line.' -f $id)
        $failed = $true
    }
}

if ($failed) { exit 1 }
Write-Output 'OK'
exit 0
