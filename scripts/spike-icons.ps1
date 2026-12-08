param(
    [string]$Step = "S0",
    [switch]$CheckOnly
)

# D-16 launcher for the Windows 11 icon/cursor/window spike (tools/IconSpike).
# The build pipeline never runs this. A human runs it later, writes only in a throwaway account whose name ends in _petspike.
# Write steps (W*, C*, T*) are refused here unless the account name and consent variable are right; the C# guard
# (SpikeWriteGuard) is the real authority and checks again, plus an item-count limit.
# -CheckOnly prints what would be refused for this account and exits 0 BEFORE any dotnet call.
$ErrorActionPreference = 'Stop'

$consentSentence = 'I-UNDERSTAND-THIS-MOVES-ICONS'
$user = $env:USERNAME
$userOk = $user -and $user.ToLowerInvariant().EndsWith('_petspike')
$consentOk = $env:DESKTOPPET_SPIKE_CONSENT -ceq $consentSentence
$writeSteps = @('W1', 'W2', 'W4', 'W5', 'C1', 'C2', 'T10')

if ($CheckOnly) {
    Write-Output "Account name ends in _petspike: $userOk"
    Write-Output "DESKTOPPET_SPIKE_CONSENT set to the consent sentence: $consentOk"
    foreach ($s in @('S0', 'S1', 'S2', 'S3', 'S4', 'NOTES')) { Write-Output "$s : would run (read-only)" }
    foreach ($s in $writeSteps) {
        if ($userOk -and $consentOk) { Write-Output "$s : would pass this script's check (the tool checks again, including item count)" }
        else { Write-Output "$s : would be REFUSED for this account" }
    }
    Write-Output 'CHECK-ONLY: no step executed'
    exit 0
}

if (Get-Process -Name DesktopPet -ErrorAction SilentlyContinue) {
    Write-Output 'FAIL spike-icons (a DesktopPet process is running; close it first)'
    exit 1
}

$stepName = $Step.ToUpperInvariant()
if ($stepName -match '^[WCT]') {
    if (-not $userOk) {
        Write-Output "REFUSED: step $stepName writes to the desktop, cursor or windows. It only runs in an account whose name ends in _petspike. Nothing was changed."
        exit 2
    }
    if (-not $consentOk) {
        Write-Output "REFUSED: step $stepName needs the environment variable DESKTOPPET_SPIKE_CONSENT set to the consent sentence in docs/ICON-SPIKE.md. Nothing was changed."
        exit 2
    }
}

dotnet run --project tools/IconSpike -c Release -- --step $stepName
exit $LASTEXITCODE
