#!/usr/bin/env bash
# Runs the live probes against the PoE2 trade API and poe2db.tw. They take a few minutes because they stay under the
# trade site's rate limit. Optional: SIDEKICK_PROBE_LEAGUE (default Standard), SIDEKICK_POESESSID (if the trade site
# asks you to sign in).
set -euo pipefail
repo_root="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)"

SIDEKICK_PROBES=1 dotnet test "$repo_root/tests/Sidekick.Modules.Tests" \
    --filter "FullyQualifiedName~Sidekick.Modules.Tests.Probes" \
    --logger "console;verbosity=detailed"
