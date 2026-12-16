# Builds the same portable, self-contained win-x64 Sidekick that the "Fork build" workflow uploads, but into a fixed
# local folder, so a fresh build doesn't have to be downloaded from GitHub each time.
#
#   .\scripts\build-local.ps1               # publish the current checkout to %USERPROFILE%\Sidekick-local
#   .\scripts\build-local.ps1 -Pull -Run    # update main first, then start the new build
#   .\scripts\build-local.ps1 -Test         # also run the test suite, as the workflow does
#   .\scripts\build-local.ps1 -AllowBranch  # build a checkout that is not on main (refused otherwise)
#
# The build is portable (not installed through Velopack), so it never updates itself and an installed Sidekick is left
# alone.
param(
    # Where Sidekick.exe ends up. Kept outside the repository so a git clean can't wipe it.
    [string]$OutputDir = (Join-Path $env:USERPROFILE 'Sidekick-local'),
    # Fast-forward the current branch from origin before building.
    [switch]$Pull,
    # Run the test suite before publishing, like the workflow does.
    [switch]$Test,
    # Start Sidekick.exe once the build is in place.
    [switch]$Run,
    # Build even though the checkout is not on main (for trying a PR branch).
    [switch]$AllowBranch
)
$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repoRoot 'src/Sidekick.Avalonia/Sidekick.Avalonia.csproj'
# A fresh .NET install can come with a NuGet config that lists no package sources, which fails every restore. CI only
# uses nuget.org, so name it explicitly.
$nugetSource = 'https://api.nuget.org/v3/index.json'

function Invoke-Step([string]$name, [scriptblock]$command) {
    Write-Host "==> $name" -ForegroundColor Cyan
    & $command
    if ($LASTEXITCODE -ne 0) { throw "$name failed with exit code $LASTEXITCODE." }
}

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw 'The .NET SDK was not found. Install it with: winget install Microsoft.DotNet.SDK.10'
}

# -Pull only fast-forwards the checked-out branch, so a checkout left on an old PR branch would quietly build without
# what was merged since.
$currentBranch = git -C $repoRoot rev-parse --abbrev-ref HEAD
if ($currentBranch -ne 'main' -and -not $AllowBranch) {
    throw "The checkout is on '$currentBranch', not main. Run 'git -C $repoRoot switch main' first, or pass -AllowBranch to build this branch."
}

if ($Pull) { Invoke-Step 'git pull' { git -C $repoRoot pull --ff-only } }

if ($Test) {
    Invoke-Step 'dotnet build' { dotnet build (Join-Path $repoRoot 'Sidekick.slnx') -c Release --source $nugetSource }
    Invoke-Step 'dotnet test' { dotnet test (Join-Path $repoRoot 'Sidekick.slnx') --no-build -c Release }
}

# Publish to a staging folder first, so a failed build leaves the last working copy untouched.
$staging = "$OutputDir.staging"
if (Test-Path $staging) { Remove-Item $staging -Recurse -Force }
Invoke-Step 'dotnet publish' {
    dotnet publish $project -c Release -r win-x64 --self-contained true -o $staging --source $nugetSource
}

# A running copy locks its files, so the swap below would fail halfway.
$fullOutput = [IO.Path]::GetFullPath($OutputDir)
$running = Get-Process -Name Sidekick -ErrorAction SilentlyContinue |
    Where-Object { $_.Path -and $_.Path.StartsWith($fullOutput, [StringComparison]::OrdinalIgnoreCase) }
if ($running) {
    Write-Host '==> Stopping the running local build' -ForegroundColor Cyan
    $running | Stop-Process -Force
    $running | Wait-Process -Timeout 15 -ErrorAction SilentlyContinue
}

if (Test-Path $OutputDir) { Remove-Item $OutputDir -Recurse -Force }
Move-Item $staging $OutputDir

# Records what was built, since the portable build's own version number is always 1.0.0.0.
$commit = git -C $repoRoot rev-parse --short HEAD
$branch = git -C $repoRoot rev-parse --abbrev-ref HEAD
$dirty = if (git -C $repoRoot status --porcelain) { ' (with uncommitted changes)' } else { '' }
"$branch @ $commit$dirty, built $(Get-Date -Format 'yyyy-MM-dd HH:mm')" | Set-Content (Join-Path $OutputDir 'build-info.txt')

$exe = Join-Path $OutputDir 'Sidekick.exe'
Write-Host "Built $branch @ $commit$dirty" -ForegroundColor Green
Write-Host $exe -ForegroundColor Green

if ($Run) { Start-Process $exe -WorkingDirectory $OutputDir }
