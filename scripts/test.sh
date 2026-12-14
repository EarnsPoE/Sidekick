#!/usr/bin/env bash
# Runs the offline test suite. --update-snapshots rewrites the trade request snapshots (review the diff after).
set -euo pipefail
repo_root="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)"

if [[ "${1:-}" == "--update-snapshots" ]]; then
    export SIDEKICK_UPDATE_SNAPSHOTS=1
    shift
fi

dotnet test "$repo_root/Sidekick.slnx" "$@"

if [[ "${SIDEKICK_UPDATE_SNAPSHOTS:-}" == "1" ]]; then
    git -C "$repo_root" status --short -- tests/Sidekick.Game.Parser.Tests/Trade/Fixtures
fi
