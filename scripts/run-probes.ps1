# Runs the live probes against the PoE2 trade API and poe2db.tw. They take a few minutes because they stay under the
# trade site's rate limit. Optional: $env:SIDEKICK_PROBE_LEAGUE (default Standard), $env:SIDEKICK_POESESSID.
$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot

$env:SIDEKICK_PROBES = '1'
try {
    dotnet test (Join-Path $repoRoot 'tests/Sidekick.Modules.Tests') `
        --filter "FullyQualifiedName~Sidekick.Modules.Tests.Probes" `
        --logger "console;verbosity=detailed"
    exit $LASTEXITCODE
}
finally {
    Remove-Item Env:SIDEKICK_PROBES -ErrorAction SilentlyContinue
}
