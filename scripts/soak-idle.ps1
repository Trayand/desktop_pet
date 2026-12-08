param(
    [string]$ExePath = "src/DesktopPet.App/bin/Release/net10.0-windows10.0.17763.0/DesktopPet.exe",
    [double]$Hours = 24,
    [double]$Minutes = 0,
    [int]$SampleSeconds = 60,
    [string]$OutCsv = "",
    [switch]$RestOnly
)

# D-24 soak runner. Owner runs the 24 h version later (MC-130): powershell -File scripts/soak-idle.ps1 -Hours 24
# A short dry run (-Minutes 5 -SampleSeconds 10) checks the script, the CSV shape and the cleanup.
# CPU definition is identical to measure-idle-cpu.ps1: TotalProcessorTime delta over the interval divided by logical cores.
# Real shell, pranks off (defaults). Temp data dir; stops only the PID it started; removes the temp dir in finally.
$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
Set-Location $repoRoot

if (-not (Test-Path -LiteralPath $ExePath)) { Write-Output "FAIL soak (exe not found: '$ExePath'; build Release first)"; exit 1 }
$ExePath = (Resolve-Path -LiteralPath $ExePath).Path
if (Get-Process -Name DesktopPet -ErrorAction SilentlyContinue) {
    Write-Output 'FAIL soak (a DesktopPet process is already running; close it first)'
    exit 2
}
if ($SampleSeconds -lt 1) { Write-Output 'FAIL soak (SampleSeconds must be >= 1)'; exit 1 }

if (-not ('SoakNative' -as [type])) {
    Add-Type -Namespace '' -Name 'SoakNative' -MemberDefinition @'
[System.Runtime.InteropServices.DllImport("user32.dll")]
public static extern uint GetGuiResources(System.IntPtr hProcess, uint uiFlags);
'@
}

$totalSeconds = if ($Minutes -gt 0) { $Minutes * 60 } else { $Hours * 3600 }
if (-not $OutCsv) {
    $dir = Join-Path $repoRoot 'artifacts/soak'
    New-Item -ItemType Directory -Path $dir -Force | Out-Null
    $OutCsv = Join-Path $dir ("soak-" + (Get-Date).ToString('yyyyMMdd-HHmmss') + ".csv")
}
$cores = [Environment]::ProcessorCount
$dataDir = Join-Path $env:TEMP ('desktoppet-soak-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $dataDir | Out-Null
$logPath = Join-Path $dataDir 'logs\desktoppet.log'

function Read-LogText {
    if (-not (Test-Path -LiteralPath $logPath)) { return '' }
    try {
        $fs = [System.IO.File]::Open($logPath, 'Open', 'Read', 'ReadWrite')
        try { return (New-Object System.IO.StreamReader($fs, [System.Text.Encoding]::UTF8)).ReadToEnd() } finally { $fs.Dispose() }
    } catch { return '' }
}

# Least-squares slope of y over x (x in hours).
function Get-Slope($xs, $ys) {
    $n = $xs.Count
    if ($n -lt 2) { return 0.0 }
    $mx = ($xs | Measure-Object -Average).Average
    $my = ($ys | Measure-Object -Average).Average
    $num = 0.0; $den = 0.0
    for ($i = 0; $i -lt $n; $i++) { $num += ($xs[$i] - $mx) * ($ys[$i] - $my); $den += [math]::Pow($xs[$i] - $mx, 2) }
    if ($den -eq 0) { return 0.0 }
    return $num / $den
}

$origDataDir = [Environment]::GetEnvironmentVariable('DESKTOPPET_DATA_DIR')
$origRest = [Environment]::GetEnvironmentVariable('DESKTOPPET_REST_ONLY')
$p = $null
$rows = New-Object System.Collections.Generic.List[object]
$code = 1
try {
    [Environment]::SetEnvironmentVariable('DESKTOPPET_DATA_DIR', $dataDir)
    [Environment]::SetEnvironmentVariable('DESKTOPPET_REST_ONLY', $(if ($RestOnly) { '1' } else { $null }))
    Write-Output ("Soak: {0:N1} min total, sample every {1} s, mode {2}, csv {3}" -f ($totalSeconds / 60), $SampleSeconds, $(if ($RestOnly) { 'RestOnly' } else { 'Roaming' }), $OutCsv)
    $p = Start-Process -FilePath $ExePath -PassThru
    Start-Sleep -Seconds 10   # settle: JIT, tray icon, first frames
    $p.Refresh()
    $prevCpu = $p.TotalProcessorTime
    $prevT = Get-Date
    $start = $prevT
    $header = 'UtcTime,ElapsedSec,CpuPct,WorkingSet,PrivateBytes,Handles,Threads,Gdi,User,Alive,NewErrors,NewFatals,FaultInjection'
    Set-Content -LiteralPath $OutCsv -Value $header
    $nextTick = $start
    while (((Get-Date) - $start).TotalSeconds -lt $totalSeconds) {
        $nextTick = $nextTick.AddSeconds($SampleSeconds)
        $sleep = ($nextTick - (Get-Date)).TotalMilliseconds
        if ($sleep -gt 0) { Start-Sleep -Milliseconds ([int]$sleep) }
        $now = Get-Date
        $alive = -not $p.HasExited
        $cpuPct = 0.0; $ws = 0; $priv = 0; $handles = 0; $threads = 0; $gdi = 0; $usr = 0
        if ($alive) {
            $p.Refresh()
            $cpu = $p.TotalProcessorTime
            $dt = ($now - $prevT).TotalSeconds
            if ($dt -gt 0) { $cpuPct = ($cpu - $prevCpu).TotalSeconds / ($dt * $cores) * 100 }
            $prevCpu = $cpu; $prevT = $now
            $ws = $p.WorkingSet64; $priv = $p.PrivateMemorySize64; $handles = $p.HandleCount; $threads = $p.Threads.Count
            $gdi = [SoakNative]::GetGuiResources($p.Handle, 0)
            $usr = [SoakNative]::GetGuiResources($p.Handle, 1)
        }
        $log = Read-LogText
        $errs = ([regex]::Matches($log, '(?m)\bERROR\b')).Count
        $fatals = ([regex]::Matches($log, '(?m)\bFATAL\b')).Count
        $fault = ([regex]::Matches($log, 'Fault injection')).Count
        $row = [pscustomobject]@{
            UtcTime = $now.ToUniversalTime().ToString('o'); ElapsedSec = [math]::Round(($now - $start).TotalSeconds, 1)
            CpuPct = [math]::Round($cpuPct, 4); WorkingSet = $ws; PrivateBytes = $priv; Handles = $handles; Threads = $threads
            Gdi = $gdi; User = $usr; Alive = [int]$alive; NewErrors = $errs; NewFatals = $fatals; FaultInjection = $fault
        }
        $rows.Add($row)
        Add-Content -LiteralPath $OutCsv -Value (($row.PSObject.Properties | ForEach-Object { $_.Value }) -join ',')
        if (-not $alive) { Write-Output 'Process exited early; stopping the soak.'; break }
    }

    # ---- criteria ----
    $res = [ordered]@{}
    $n = $rows.Count
    $meanCpu = if ($n -gt 0) { ($rows | Measure-Object CpuPct -Average).Average } else { 999 }
    $res['1 mean CPU <= 0.5% (mean={0:N3}%)' -f $meanCpu] = $(if ($meanCpu -le 0.5) { 'PASS' } else { 'FAIL' })

    $winN = [int][math]::Ceiling(3600 / $SampleSeconds)
    if ($n -ge $winN) {
        $bad = $false
        for ($i = 0; $i -le $n - $winN; $i++) {
            $avg = ($rows[$i..($i + $winN - 1)] | Measure-Object CpuPct -Average).Average
            if ($avg -gt 0.5) { $bad = $true; break }
        }
        $res['2 no rolling 60 min window > 0.5% CPU'] = $(if ($bad) { 'FAIL' } else { 'PASS' })
    } else { $res['2 no rolling 60 min window > 0.5% CPU'] = 'N/A-TOO-SHORT' }

    $post = @($rows | Where-Object { $_.ElapsedSec -ge 3600 })
    if ($post.Count -ge 10 -and ($post[-1].ElapsedSec - $post[0].ElapsedSec) -ge 1800) {
        $xs = @($post | ForEach-Object { $_.ElapsedSec / 3600.0 })
        $okAll = $true; $detail = @()
        foreach ($m in 'Handles', 'Threads', 'Gdi', 'User') {
            $s = Get-Slope $xs @($post | ForEach-Object { [double]$_.$m })
            $detail += ('{0}={1:N2}/h' -f $m, $s)
            if ($s -gt 1) { $okAll = $false }
            if ($post[-1].$m -gt $post[0].$m * 1.05 + 1e-9) { $okAll = $false }
        }
        $res['3 post-warm-up slopes Handles/Threads/GDI/USER <= 1/h (' + ($detail -join ' ') + ')'] = $(if ($okAll) { 'PASS' } else { 'FAIL' })
        $sp = (Get-Slope $xs @($post | ForEach-Object { [double]$_.PrivateBytes })) / 1MB
        $res['4 private bytes slope <= 1 MB/h ({0:N2} MB/h)' -f $sp] = $(if ($sp -le 1) { 'PASS' } else { 'FAIL' })
    } else {
        $res['3 post-warm-up slopes Handles/Threads/GDI/USER <= 1/h'] = 'N/A-TOO-SHORT'
        $res['4 private bytes slope <= 1 MB/h'] = 'N/A-TOO-SHORT'
    }

    $lastAlive = if ($n -gt 0) { $rows[-1].Alive -eq 1 } else { $false }
    $anyDead = @($rows | Where-Object { $_.Alive -eq 0 }).Count -gt 0
    $fatalCount = if ($n -gt 0) { $rows[-1].NewFatals } else { 0 }
    $faultCount = if ($n -gt 0) { $rows[-1].FaultInjection } else { 0 }
    $ok5 = $lastAlive -and -not $anyDead -and $fatalCount -eq 0 -and $faultCount -eq 0
    $res['5 alive for full duration, 0 FATAL, 0 fault-injection (rows={0}, fatal={1})' -f $n, $fatalCount] = $(if ($ok5) { 'PASS' } else { 'FAIL' })

    $anyFail = $false
    foreach ($k in $res.Keys) { Write-Output ("{0}: {1}" -f $res[$k], $k); if ($res[$k] -eq 'FAIL') { $anyFail = $true } }
    if ($n -gt 0) {
        $f = $rows[0]; $l = $rows[-1]
        Write-Output ("first sample: handles={0} threads={1} gdi={2} user={3} private={4:N1} MB" -f $f.Handles, $f.Threads, $f.Gdi, $f.User, ($f.PrivateBytes / 1MB))
        Write-Output ("last sample:  handles={0} threads={1} gdi={2} user={3} private={4:N1} MB" -f $l.Handles, $l.Threads, $l.Gdi, $l.User, ($l.PrivateBytes / 1MB))
    }
    Write-Output ("CSV: {0} ({1} rows)" -f $OutCsv, $n)
    $code = if ($anyFail) { 1 } else { 0 }
}
finally {
    if ($p -and -not $p.HasExited) { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue }
    if ($p) { $null = $p.WaitForExit(10000) }
    [Environment]::SetEnvironmentVariable('DESKTOPPET_DATA_DIR', $origDataDir)
    [Environment]::SetEnvironmentVariable('DESKTOPPET_REST_ONLY', $origRest)
    if ($dataDir -like (Join-Path $env:TEMP 'desktoppet-soak-*')) { Remove-Item -LiteralPath $dataDir -Recurse -Force -ErrorAction SilentlyContinue }
}
exit $code
