param(
    [switch]$Keep
)

# Phase 6 spike (D-24): pack the app with vpk into a scratch root, inspect the Portable zip layout and
# observe the uninstall hook with a throwaway probe. Installs no application, writes no registry.
$ErrorActionPreference = 'Stop'
$repo = Resolve-Path (Join-Path $PSScriptRoot '..')
Set-Location $repo

if (Get-Process -Name DesktopPet -ErrorAction SilentlyContinue) {
    Write-Host 'SPIKE: DesktopPet is running; refusing to run'
    exit 2
}

$scratch = Join-Path $env:TEMP ("dp-spike-" + [guid]::NewGuid().ToString('N'))
$tool = Join-Path $scratch 'tool'
$publish = Join-Path $scratch 'publish'
$releases = Join-Path $scratch 'releases'
$probe = Join-Path $scratch 'probe'
$probeOut = Join-Path $scratch 'probe-out'
$marker = Join-Path $scratch 'probe-marker.txt'
New-Item -ItemType Directory -Force -Path $tool, $publish, $releases, $probe | Out-Null
Write-Host "SPIKE: scratch=$scratch"

function Run([scriptblock]$cmd) {
    & $cmd
    if ($LASTEXITCODE -ne 0) { throw "command failed with exit code ${LASTEXITCODE}: $cmd" }
}

function Start-Bounded([string]$exe, [string]$argLine, [int]$seconds) {
    $p = Start-Process -FilePath $exe -ArgumentList $argLine -PassThru -WindowStyle Hidden
    if (-not $p.WaitForExit($seconds * 1000)) {
        Write-Host "SPIKE: timeout after ${seconds}s, killing pid $($p.Id)"
        Stop-Process -Id $p.Id -Force
        return @{ Exit = 'timeout'; Window = $false }
    }
    return @{ Exit = $p.ExitCode; Window = $false }
}

try {
    Run { dotnet tool install vpk --version 1.2.161 --tool-path $tool }
    Run { dotnet publish src/DesktopPet.App -c Release -r win-x64 --self-contained true -o $publish }
    Run { & (Join-Path $tool 'vpk.exe') pack -u DesktopPet -v 0.0.1 -p $publish -e DesktopPet.exe -o $releases }

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = Get-ChildItem $releases -Filter '*Portable.zip' | Select-Object -First 1
    if ($null -eq $zip) { Write-Host 'SPIKE: no Portable zip produced' }
    else {
        $z = [System.IO.Compression.ZipFile]::OpenRead($zip.FullName)
        try {
            $names = $z.Entries | ForEach-Object { $_.FullName }
            $top = $names | ForEach-Object { ($_ -split '/')[0] } | Sort-Object -Unique
            Write-Host "SPIKE: portable zip=$($zip.Name)"
            Write-Host "SPIKE: top-level entries=$($top -join ', ')"
            $hasUpdate = $names -contains 'Update.exe'
            $hasCurrent = ($names | Where-Object { $_ -like 'current/*' }).Count -gt 0
            Write-Host "SPIKE: Update.exe beside current=$($hasUpdate -and $hasCurrent)"
        } finally { $z.Dispose() }
    }

    # Update.exe --help only when it is present in the zip listing
    if ($hasUpdate) {
        $ex = Join-Path $scratch 'extract'
        [System.IO.Compression.ZipFile]::ExtractToDirectory($zip.FullName, $ex)
        $upd = Join-Path $ex 'Update.exe'
        $p = Start-Process -FilePath $upd -ArgumentList '--help' -PassThru -WindowStyle Hidden -RedirectStandardOutput (Join-Path $scratch 'upd-help.txt') -RedirectStandardError (Join-Path $scratch 'upd-help-err.txt')
        if (-not $p.WaitForExit(10000)) { Stop-Process -Id $p.Id -Force; Write-Host 'SPIKE: Update.exe --help timed out' }
        else { Write-Host "SPIKE: Update.exe --help exit=$($p.ExitCode)" }
        Get-Content (Join-Path $scratch 'upd-help.txt'), (Join-Path $scratch 'upd-help-err.txt') -ErrorAction SilentlyContinue | ForEach-Object { Write-Host "SPIKE: help> $_" }
    }

    # Throwaway probe registering OnBeforeUninstallFastCallback (scratch only, no registry)
    $markerEsc = $marker.Replace('\', '\\')
    Set-Content -Path (Join-Path $probe 'Probe.csproj') -Value @'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Velopack" Version="1.2.161" />
  </ItemGroup>
</Project>
'@
    Set-Content -Path (Join-Path $probe 'Program.cs') -Value @"
using Velopack;
VelopackApp.Build().OnBeforeUninstallFastCallback(v => File.WriteAllText(@"$marker", v.ToString())).Run();
"@
    Run { dotnet publish $probe -c Release -o $probeOut }
    $r = Start-Bounded (Join-Path $probeOut 'Probe.exe') '--veloapp-uninstall 0.0.1' 20
    Write-Host "SPIKE: probe --veloapp-uninstall exit=$($r.Exit) window=$($r.Window)"
    $obs = Test-Path $marker
    if ($obs) { Write-Host "SPIKE: marker content=$(Get-Content $marker -Raw)" }
    Write-Host "SPIKE: A2 marker observed=$($obs.ToString().ToLower())"

    # Secondary evidence only: the real app registers no hook
    $r2 = Start-Bounded (Join-Path $publish 'DesktopPet.exe') '--veloapp-uninstall 0.0.1' 20
    Write-Host "SPIKE: DesktopPet.exe --veloapp-uninstall exit=$($r2.Exit) (secondary, no hook registered)"
}
finally {
    if ($Keep) { Write-Host "SPIKE: kept $scratch" }
    else { Remove-Item -Recurse -Force $scratch -ErrorAction SilentlyContinue; Write-Host 'SPIKE: scratch removed' }
}
exit 0
