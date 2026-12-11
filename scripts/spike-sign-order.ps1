[CmdletBinding()]
param(
    [string]$ReleasesDir,
    [string]$InstallLog,
    [string]$RecordPath
)

# Phase 8 spike (D-16, assumption A5): does post-pack Authenticode signing of the Velopack Setup file keep the
# embedded bundle byte-identical? STATIC analysis only. The installer is never executed, with or without arguments.
# Local and offline: throwaway certificate in CurrentUser\My only (never Root or TrustedPublisher), no network,
# no PFX file, scratch copy only, everything removed in finally.
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
if (-not $ReleasesDir) { $ReleasesDir = Join-Path $repo 'artifacts\releases' }
if (-not $InstallLog) { $InstallLog = Join-Path $repo 'artifacts\logs\install.log' }
if (-not $RecordPath) { $RecordPath = Join-Path $repo '.planning\phases\08-distribution-release-hardening\08-SIGN-SPIKE.md' }

Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
public static class SignSpikeCmp {
    // Returns offsets (up to cap) where a and b differ within [0, len).
    public static List<long> Diffs(byte[] a, byte[] b, long len, int cap) {
        var list = new List<long>();
        for (long i = 0; i < len; i++) {
            if (a[i] != b[i]) { list.Add(i); if (list.Count >= cap) break; }
        }
        return list;
    }
}
'@

function Write-Record([string]$Status, [string]$Order, [string[]]$Evidence) {
    $lines = New-Object System.Collections.Generic.List[string]
    $lines.Add('A5_STATUS: ' + $Status)
    $lines.Add('SIGNING_ORDER: ' + $Order)
    $lines.Add('RUNTIME_PROOF: NOT RUN (Setup.exe was not executed)')
    $lines.Add('')
    $lines.Add('# Phase 8 signing-order spike (D-16, A5)')
    $lines.Add('')
    $lines.Add('## Evidence')
    $lines.Add('')
    foreach ($e in $Evidence) { $lines.Add('- ' + $e) }
    $lines.Add('')
    $lines.Add('## Decision')
    $lines.Add('')
    if ($Order -eq 'two-stage') {
        $lines.Add('Two-stage signing: vpk pack unsigned, sign the program files and Setup.exe afterwards, verify with scripts/verify-signatures.ps1.')
        $lines.Add('')
        $lines.Add('Owner condition (MC-119): before publishing the first signed draft, install the signed Setup.exe once on a machine the owner chooses, because bundle readability at runtime is unproven (static check only).')
    }
    else {
        $lines.Add('Use vpk --signTemplate (or --signParams) so signing happens during pack. Reason: those hooks run during pack, so pack blocks on SignPath approval; accepted as part of the pack job.')
    }
    $lines.Add('')
    $lines.Add('Fallback reason: vpk --signTemplate / --signParams run during pack and so block on SignPath approval.')
    if (Test-Path -LiteralPath (Split-Path -Parent $RecordPath)) {
        Set-Content -LiteralPath $RecordPath -Value $lines -Encoding UTF8
        Write-Host ('SPIKE: record written to ' + $RecordPath)
    } else {
        Write-Host ('SPIKE: record folder not present (maintainer-only), record not written: ' + $RecordPath)
    }
}

function Read-U16($b, [int]$o) { return [int]([BitConverter]::ToUInt16($b, $o)) }
function Read-U32($b, [int]$o) { return [long]([BitConverter]::ToUInt32($b, $o)) }

function Get-PeLayout([byte[]]$b) {
    $pe = [int](Read-U32 $b 0x3C)
    if ((Read-U32 $b $pe) -ne 0x00004550) { throw 'not a PE file' }
    $coff = $pe + 4
    $nsec = Read-U16 $b ($coff + 2)
    $optSize = Read-U16 $b ($coff + 16)
    $opt = $coff + 20
    $magic = Read-U16 $b $opt
    $ddStart = if ($magic -eq 0x20B) { $opt + 112 } else { $opt + 96 }
    $secTable = $opt + $optSize
    $endOfSections = 0L
    for ($i = 0; $i -lt $nsec; $i++) {
        $s = $secTable + 40 * $i
        $end = (Read-U32 $b ($s + 20)) + (Read-U32 $b ($s + 16))
        if ($end -gt $endOfSections) { $endOfSections = $end }
    }
    return [pscustomobject]@{
        ChecksumOffset = $opt + 64
        SecurityDirOffset = $ddStart + 4 * 8
        EndOfSections = $endOfSections
        SecurityVa = Read-U32 $b ($ddStart + 32)
        SecuritySize = Read-U32 $b ($ddStart + 36)
    }
}

$setup = $null
if (Test-Path -LiteralPath $ReleasesDir) {
    $setup = Get-ChildItem -LiteralPath $ReleasesDir -Filter '*Setup.exe' -File | Select-Object -First 1
}
if (-not $setup) {
    Write-Host 'SPIKE: BLOCKED, no *Setup.exe under the releases folder'
    Write-Record 'BLOCKED' 'signTemplate' @(
        "No *Setup.exe found in $ReleasesDir; the spike needs the Phase 1 pack output.",
        'Per the decision rule, BLOCKED selects signTemplate.')
    exit 0
}

# Bundle offset and length from the Phase 1 install log ("Bundle offset = N, length = M").
$bundleOffset = 0L; $bundleLength = 0L
if (Test-Path -LiteralPath $InstallLog) {
    $m = Select-String -LiteralPath $InstallLog -Pattern 'Bundle offset = (\d+), length = (\d+)' | Select-Object -First 1
    if ($m) { $bundleOffset = [long]$m.Matches[0].Groups[1].Value; $bundleLength = [long]$m.Matches[0].Groups[2].Value }
}

$rootBefore = @(Get-ChildItem -Path 'Cert:\CurrentUser\Root').Count
$tpBefore = @(Get-ChildItem -Path 'Cert:\CurrentUser\TrustedPublisher').Count
Write-Host ("SPIKE: Root count before=$rootBefore, TrustedPublisher count before=$tpBefore")

$scratch = Join-Path ([System.IO.Path]::GetTempPath()) ('dp-signspike-' + [guid]::NewGuid().ToString('N'))
$thumb = $null
$evidence = New-Object System.Collections.Generic.List[string]
$status = 'STATIC-FAIL'
try {
    New-Item -ItemType Directory -Force -Path $scratch | Out-Null
    $copy = Join-Path $scratch 'Setup-copy.exe'
    Copy-Item -LiteralPath $setup.FullName -Destination $copy
    $orig = [System.IO.File]::ReadAllBytes($copy)
    $origLen = [long]$orig.Length
    $origHash = (Get-FileHash -LiteralPath $copy -Algorithm SHA256).Hash
    Write-Host ("SPIKE: original length=$origLen sha256=$origHash")
    $evidence.Add("Original ($($setup.Name)): length $origLen, SHA-256 $origHash; bundle offset $bundleOffset, length $bundleLength (from install log).")

    $layout = Get-PeLayout $orig
    $overlay = $origLen - $layout.EndOfSections
    $evidence.Add("Original PE: end of last section $($layout.EndOfSections), overlay $overlay bytes, security directory VA $($layout.SecurityVa) size $($layout.SecuritySize).")

    $cert = New-SelfSignedCertificate -Type CodeSigningCert -Subject ('CN=DesktopPetTest-' + [guid]::NewGuid().ToString('N')) -CertStoreLocation 'Cert:\CurrentUser\My'
    $thumb = $cert.Thumbprint
    $null = Set-AuthenticodeSignature -FilePath $copy -Certificate $cert

    $signed = [System.IO.File]::ReadAllBytes($copy)
    $signedLen = [long]$signed.Length
    $slayout = Get-PeLayout $signed
    $evidence.Add("Signed copy: length $signedLen (+$($signedLen - $origLen) bytes); security directory VA $($slayout.SecurityVa) size $($slayout.SecuritySize).")

    $diffs = [SignSpikeCmp]::Diffs($orig, $signed, $origLen, 5000)
    $allowed = New-Object System.Collections.Generic.List[long]
    $unexpected = 0
    foreach ($d in $diffs) {
        $inChecksum = ($d -ge $layout.ChecksumOffset -and $d -lt $layout.ChecksumOffset + 4)
        $inSecDir = ($d -ge $layout.SecurityDirOffset -and $d -lt $layout.SecurityDirOffset + 8)
        if (-not ($inChecksum -or $inSecDir)) { $unexpected++ }
    }
    $identical = ($unexpected -eq 0 -and $diffs.Count -lt 5000)
    $evidence.Add("(a) Original length $origLen. (b) Bytes 0..$origLen identical except PE checksum field and security directory entry: $identical ($($diffs.Count) differing byte(s), $unexpected outside those fields).")

    $sigAppended = ($slayout.SecurityVa -ge $origLen -and $signedLen -gt $origLen)
    $evidence.Add("(c) Signature location: file offset $($slayout.SecurityVa), appended after the original overlay: $sigAppended.")

    $bundleOk = $false
    if ($bundleLength -gt 0 -and ($bundleOffset + $bundleLength) -le $origLen) {
        $bd = [SignSpikeCmp]::Diffs($orig, $signed, $bundleOffset + $bundleLength, 5000) | Where-Object { $_ -ge $bundleOffset }
        $bundleOk = (@($bd).Count -eq 0)
        $evidence.Add("(d) Bundle region [$bundleOffset, $($bundleOffset + $bundleLength)) byte-identical: $bundleOk. Bundle ends exactly at original EOF: $(($bundleOffset + $bundleLength) -eq $origLen) (if true, any end-of-file-relative lookup would shift by the appended signature; unproven without running it).")
    }
    else {
        $evidence.Add('(d) Bundle region could not be checked (no usable bundle offset/length from the install log).')
    }

    if ($identical -and $sigAppended -and $bundleOk) { $status = 'STATIC-PASS' }
    $evidence.Add('Runtime proof not obtained: the installer was never executed.')
}
finally {
    if ($thumb) {
        $p = 'Cert:\CurrentUser\My\' + $thumb
        if (Test-Path -Path $p) { Remove-Item -Path $p -DeleteKey -Force -ErrorAction SilentlyContinue }
    }
    if (Test-Path -LiteralPath $scratch) { Remove-Item -LiteralPath $scratch -Recurse -Force -ErrorAction SilentlyContinue }
}

$rootAfter = @(Get-ChildItem -Path 'Cert:\CurrentUser\Root').Count
$tpAfter = @(Get-ChildItem -Path 'Cert:\CurrentUser\TrustedPublisher').Count
Write-Host ("SPIKE: Root count after=$rootAfter, TrustedPublisher count after=$tpAfter")
$left = @(Get-ChildItem -Path 'Cert:\CurrentUser\My' | Where-Object { $_.Subject -like '*DesktopPetTest*' }).Count
Write-Host ("SPIKE: leftover throwaway certificates in My=$left")
$evidence.Add("Cert store counts: Root $rootBefore -> $rootAfter, TrustedPublisher $tpBefore -> $tpAfter, leftover test certificates in My: $left.")
if ($rootAfter -ne $rootBefore -or $tpAfter -ne $tpBefore -or $left -ne 0) {
    Write-Host 'SPIKE: cert store assertion FAILED'
    exit 1
}

$order = if ($status -eq 'STATIC-PASS') { 'two-stage' } else { 'signTemplate' }
Write-Host ("SPIKE: A5_STATUS=$status SIGNING_ORDER=$order")
Write-Record $status $order $evidence.ToArray()
exit 0
