# One playtest_log.json or one exported JSON snapshot per device. Never combine duplicate snapshots.
param([Parameter(Mandatory)][string[]]$Path)
$ErrorActionPreference = 'Stop'
$seen = @{}
$runs = foreach ($item in $Path) {
    $file = (Resolve-Path -LiteralPath $item).Path
    $hash = (Get-FileHash -LiteralPath $file).Hash
    if ($seen.ContainsKey($hash)) { throw 'Duplicate playtest snapshot' }
    $seen[$hash] = $true
    $snapshot = Get-Content -Raw -Encoding UTF8 -LiteralPath $file | ConvertFrom-Json
    if ($null -eq $snapshot.runs) { throw 'Expected playtest_log.json with runs' }
    foreach ($run in $snapshot.runs) {
        if ($run.villageId -notmatch '^V[0-9]+$') { throw 'Invalid village ID' }
        $run
    }
}
$runs | Group-Object villageId | Sort-Object Name | ForEach-Object {
    $group = $_.Group
    $finished = @($group | Where-Object { $_.completed })
    $minutes = @($finished | ForEach-Object { ($_.completedGameSec - $_.startGameSec) / 60 })
    [pscustomobject]@{
        Village = $_.Name
        Started = $group.Count
        Completed = $finished.Count
        Open = $group.Count - $finished.Count
        MeanCompletedGameMinutes = if ($minutes.Count) { [math]::Round(($minutes | Measure-Object -Average).Average,2) } else { $null }
        Productions = [long](($group | ForEach-Object { $_.productions } | Measure-Object count -Sum).Sum)
        NoEnergyTaps = [long](($group | Measure-Object noEnergyTaps -Sum).Sum)
        ClosedEnergyWaitSeconds = [math]::Round(($group | Measure-Object energyZeroSec -Sum).Sum,1)
        CooldownAdSkips = [long](($group | ForEach-Object { $_.cooldowns } | Measure-Object adSkipCount -Sum).Sum)
    }
}

