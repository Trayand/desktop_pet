[CmdletBinding()]
param(
    [string]$Root,
    [switch]$RequireTimestamp,
    [switch]$IncludeZips,
    [switch]$SelfTest
)

# Phase 8 (DIST-02, D-16): release signature gate. Fails closed.
#   Normal mode: every *.exe and *.dll under -Root must be Authenticode Status Valid.
#   -RequireTimestamp: additionally every signature must carry a timestamp certificate.
#   -IncludeZips: PE files inside *.zip under -Root are extracted to a temp folder and checked too.
#   Exit 1 on any FAIL, or when zero PE files were found. Exit 0 only when all files PASS.
#   -SelfTest: proves the gate bites using a throwaway certificate (CurrentUser\My only, offline, removed in finally).
$ErrorActionPreference = 'Stop'

function Get-SignatureClass($sig) {
    switch ([string]$sig.Status) {
        'Valid'        { return 'Valid' }
        'NotSigned'    { return 'Unsigned' }
        'HashMismatch' { return 'Tampered' }
        default {
            if ($null -ne $sig.SignerCertificate) { return 'SignedUntrusted' }
            return 'Invalid'
        }
    }
}

function Get-PeEntries([string]$Path, [bool]$Zips, [System.Collections.Generic.List[string]]$TempDirs) {
    $entries = New-Object System.Collections.Generic.List[object]
    $all = @(Get-ChildItem -LiteralPath $Path -Recurse -File -Force)
    foreach ($f in $all) {
        if ($f.Extension -in '.exe', '.dll') {
            $entries.Add([pscustomobject]@{ Display = $f.FullName; Actual = $f.FullName })
        }
        elseif ($Zips -and $f.Extension -eq '.zip') {
            $tmp = Join-Path ([System.IO.Path]::GetTempPath()) ('dp-verifysig-' + [guid]::NewGuid().ToString('N'))
            $TempDirs.Add($tmp)
            New-Item -ItemType Directory -Force -Path $tmp | Out-Null
            Expand-Archive -LiteralPath $f.FullName -DestinationPath $tmp -Force
            foreach ($inner in @(Get-ChildItem -LiteralPath $tmp -Recurse -File -Force)) {
                if ($inner.Extension -in '.exe', '.dll') {
                    $rel = $inner.FullName.Substring($tmp.Length).TrimStart('\')
                    $entries.Add([pscustomobject]@{ Display = ($f.FullName + '!' + $rel); Actual = $inner.FullName })
                }
            }
        }
    }
    return $entries
}

function Test-SignatureTree([string]$Path, [bool]$NeedTimestamp, [bool]$Zips) {
    $tempDirs = New-Object System.Collections.Generic.List[string]
    $results = New-Object System.Collections.Generic.List[object]
    try {
        $entries = Get-PeEntries -Path $Path -Zips $Zips -TempDirs $tempDirs
        foreach ($e in $entries) {
            $sig = Get-AuthenticodeSignature -LiteralPath $e.Actual
            $class = Get-SignatureClass $sig
            $pass = ($class -eq 'Valid')
            $reason = $class
            if ($pass -and $NeedTimestamp -and $null -eq $sig.TimeStamperCertificate) {
                $pass = $false
                $reason = 'Valid but no timestamp certificate'
            }
            if ($pass) { Write-Host ("PASS  " + $e.Display) }
            else { Write-Host ("FAIL  " + $e.Display + "  [" + $reason + "]") }
            $results.Add([pscustomobject]@{ Path = $e.Display; Class = $class; Pass = $pass; Reason = $reason })
        }
    }
    finally {
        foreach ($d in $tempDirs) {
            if (Test-Path -LiteralPath $d) { Remove-Item -LiteralPath $d -Recurse -Force -ErrorAction SilentlyContinue }
        }
    }
    $failCount = @($results | Where-Object { -not $_.Pass }).Count
    $total = $results.Count
    if ($total -eq 0) { Write-Host 'FAIL  no PE files (exe, dll) found; refusing to pass an empty release' }
    Write-Host ("SUMMARY: total=$total pass=" + ($total - $failCount) + " fail=$failCount")
    $code = 0
    if ($total -eq 0 -or $failCount -gt 0) { $code = 1 }
    return [pscustomobject]@{ Results = $results; Total = $total; Failures = $failCount; ExitCode = $code }
}

function Get-StoreCount([string]$Store) {
    return @(Get-ChildItem -Path $Store).Count
}

function Invoke-SelfTest {
    $script:selfFailures = New-Object System.Collections.Generic.List[string]
    function Assert-That([bool]$Condition, [string]$Message) {
        if ($Condition) { Write-Host ("  ok: " + $Message) }
        else { Write-Host ("  NOT OK: " + $Message); $script:selfFailures.Add($Message) }
    }

    $scratch = Join-Path ([System.IO.Path]::GetTempPath()) ('dp-selftest-' + [guid]::NewGuid().ToString('N'))
    $thumb = $null
    $rootBefore = Get-StoreCount 'Cert:\CurrentUser\Root'
    $tpBefore = Get-StoreCount 'Cert:\CurrentUser\TrustedPublisher'
    Write-Host ("SELFTEST: Root count before=$rootBefore, TrustedPublisher count before=$tpBefore")
    try {
        $dirUnsigned = Join-Path $scratch 'unsigned'
        $dirSigned = Join-Path $scratch 'signed'
        $dirEmpty = Join-Path $scratch 'empty'
        New-Item -ItemType Directory -Force -Path $dirUnsigned, $dirSigned, $dirEmpty | Out-Null

        # Harmless unsigned PE: a tiny class library compiled on the fly (copying powershell.exe would copy a valid
        # Microsoft signature). Library is the only -OutputType both Windows PowerShell 5.1 and PowerShell 7 accept
        # (7 rejects ConsoleApplication/WindowsApplication); the gate treats .dll and .exe the same.
        $exe = Join-Path $scratch 'harmless.dll'
        Add-Type -TypeDefinition 'public static class HarmlessProbe { public static int Run() { return 0; } }' -OutputAssembly $exe -OutputType Library
        Copy-Item -LiteralPath $exe -Destination (Join-Path $dirUnsigned 'harmless.dll')
        $signedExe = Join-Path $dirSigned 'harmless-signed.dll'
        Copy-Item -LiteralPath $exe -Destination $signedExe

        $cert = New-SelfSignedCertificate -Type CodeSigningCert -Subject ('CN=DesktopPetTest-' + [guid]::NewGuid().ToString('N')) -CertStoreLocation 'Cert:\CurrentUser\My'
        $thumb = $cert.Thumbprint
        Write-Host ("SELFTEST: throwaway certificate " + $cert.Subject + " in CurrentUser\My")
        $null = Set-AuthenticodeSignature -FilePath $signedExe -Certificate $cert

        Write-Host 'SELFTEST: unsigned file'
        $r1 = Test-SignatureTree -Path $dirUnsigned -NeedTimestamp $false -Zips $false
        Assert-That ($r1.ExitCode -eq 1) 'unsigned file makes the gate fail'
        Assert-That ($r1.Results[0].Class -eq 'Unsigned') 'unsigned file is classified Unsigned'

        Write-Host 'SELFTEST: self-signed, untimestamped file'
        $r2 = Test-SignatureTree -Path $dirSigned -NeedTimestamp $false -Zips $false
        Assert-That ($r2.ExitCode -eq 1) 'self-signed file fails the normal Valid check (untrusted root)'
        Assert-That ($r2.Results[0].Class -eq 'SignedUntrusted') 'self-signed file is classified SignedUntrusted'

        Write-Host 'SELFTEST: self-signed with -RequireTimestamp'
        $r3 = Test-SignatureTree -Path $dirSigned -NeedTimestamp $true -Zips $false
        Assert-That ($r3.ExitCode -eq 1) '-RequireTimestamp fails the self-signed file'

        Write-Host 'SELFTEST: empty folder'
        $r4 = Test-SignatureTree -Path $dirEmpty -NeedTimestamp $false -Zips $false
        Assert-That ($r4.ExitCode -eq 1) 'zero PE files fails closed'

        # The script as a whole must exit 1 (child process, so the real exit code is observed).
        # The same PowerShell edition that runs this self-test: pwsh.exe under 7 (CI uses shell: pwsh), powershell.exe
        # under 5.1. The child must also print its SUMMARY line, so a child that failed to launch cannot pass as "exit 1".
        $psName = 'powershell.exe'
        if ($PSVersionTable.PSEdition -eq 'Core') { $psName = 'pwsh.exe' }
        $psExe = Join-Path $PSHOME $psName
        Assert-That (Test-Path -LiteralPath $psExe) ('child PowerShell found: ' + $psName)
        $out1 = (& $psExe -NoProfile -ExecutionPolicy Bypass -File $PSCommandPath -Root $dirUnsigned) | Out-String
        Assert-That (($LASTEXITCODE -eq 1) -and ($out1 -match 'SUMMARY:')) 'script exits 1 on the unsigned folder'
        $out2 = (& $psExe -NoProfile -ExecutionPolicy Bypass -File $PSCommandPath -Root $dirSigned -RequireTimestamp) | Out-String
        Assert-That (($LASTEXITCODE -eq 1) -and ($out2 -match 'SUMMARY:')) 'script exits 1 on the self-signed folder with -RequireTimestamp'
    }
    catch {
        Write-Host ("SELFTEST: exception: " + $_.Exception.Message)
        $script:selfFailures.Add('exception: ' + $_.Exception.Message)
    }
    finally {
        if ($thumb) {
            $p = 'Cert:\CurrentUser\My\' + $thumb
            if (Test-Path -Path $p) { Remove-Item -Path $p -DeleteKey -Force -ErrorAction SilentlyContinue }
        }
        if (Test-Path -LiteralPath $scratch) { Remove-Item -LiteralPath $scratch -Recurse -Force -ErrorAction SilentlyContinue }
    }

    $rootAfter = Get-StoreCount 'Cert:\CurrentUser\Root'
    $tpAfter = Get-StoreCount 'Cert:\CurrentUser\TrustedPublisher'
    Write-Host ("SELFTEST: Root count after=$rootAfter, TrustedPublisher count after=$tpAfter")
    Assert-That ($rootAfter -eq $rootBefore) 'Root store count unchanged'
    Assert-That ($tpAfter -eq $tpBefore) 'TrustedPublisher store count unchanged'
    $left = @(Get-ChildItem -Path 'Cert:\CurrentUser\My' | Where-Object { $_.Subject -like '*DesktopPetTest*' })
    Assert-That ($left.Count -eq 0) 'throwaway certificate removed from CurrentUser\My'
    Assert-That (-not (Test-Path -LiteralPath $scratch)) 'scratch folder removed'

    if ($script:selfFailures.Count -eq 0) { Write-Host 'SELFTEST PASS'; exit 0 }
    Write-Host ('SELFTEST FAIL (' + $script:selfFailures.Count + ' assertion(s))')
    exit 1
}

if ($SelfTest) { Invoke-SelfTest }

if (-not $Root) { Write-Host 'FAIL  -Root is required'; exit 1 }
if (-not (Test-Path -LiteralPath $Root)) { Write-Host ('FAIL  Root does not exist: ' + $Root); exit 1 }
$res = Test-SignatureTree -Path (Resolve-Path -LiteralPath $Root).Path -NeedTimestamp ([bool]$RequireTimestamp) -Zips ([bool]$IncludeZips)
exit $res.ExitCode
