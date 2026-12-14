# Runs the offline test suite. -UpdateSnapshots rewrites the trade request snapshots (review the diff after).
param([switch]$UpdateSnapshots)
$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot

if ($UpdateSnapshots) { $env:SIDEKICK_UPDATE_SNAPSHOTS = '1' }
try {
    dotnet test (Join-Path $repoRoot 'Sidekick.slnx')
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    if ($UpdateSnapshots) { git -C $repoRoot status --short -- tests/Sidekick.Game.Parser.Tests/Trade/Fixtures }
}
finally {
    Remove-Item Env:SIDEKICK_UPDATE_SNAPSHOTS -ErrorAction SilentlyContinue
}
