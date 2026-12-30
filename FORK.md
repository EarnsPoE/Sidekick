# EarnsPoE/Sidekick fork

This fork adds PoE2 features ported from the EarnsPoE Awakened PoE Trade fork. This page covers how to get a build,
how to test without the game, and what still needs a check in game.

## Features

| Feature | Where |
| --- | --- |
| Advanced copy (Ctrl+Alt+C) for price checks, so prefix/suffix and corruption headers are read | Settings > Game > "Use advanced copy (Ctrl+Alt+C) for price checks" (on by default) |
| Open prefixes / open suffixes filters on magic and rare PoE2 equipment, in two modes: "Empty" and "Empty or unrevealed" (click the chip to switch) | Price check, below the stat filters |
| Corrupted items pre-check their Corruption Enhancement stat | Price check; auto-select rule condition "Corruption Enhancement" |
| Skills granted by an item ("Grants Skill: Level 19 Idle Hands") are a stat filter, pre-checked with the item's skill level as the minimum | Price check, stat filters |
| Per-stat category picker: click the category chip on a checked stat to search it as explicit, fractured, desecrated, etc. | Price check |
| Alt+M opens the poe2db modifier page for the hovered item's base | Settings > Game > "Open the item class modifiers on poe2db" |
| Unidentified tier filter | Price check, misc filters ("Unidentified Tier") |
| Trade sign-in keeps the account session, "signed in" shows only while the trade site accepts it, and no search is sent during a rate limit lockout | Price check |
| Trade requests share their rate limits with PoE Pricing Genie: while a Genie that supports it is running, its governor checks GGG's last reported counts before each request. Without it, Sidekick uses its own limiter. A lockout is remembered after a restart. See [GENIE_LIMITS.md](GENIE_LIMITS.md) | Settings > Game > "Share trade search limits with PoE Pricing Genie" (on by default); the limit tooltip on the price check shows whether limits are shared |
| Stat data overrides (`data/poe2/overrides/<lang>/stats.json`) | See `data/poe2/overrides/README.md` |

## Getting a build

Every push to `main` or a `claude/*` branch runs the **Fork build** workflow. Open the run under
Actions > Fork build, and download `Sidekick-fork-win-x64-<commit>` (a zip of the portable app; run `Sidekick.exe`)
or `Sidekick-fork-linux-x64-<commit>` (an AppImage). You can also start the workflow by hand with "Run workflow".

The fork build is portable, so it never updates itself. Installed (Velopack) builds made by `release.yml` in this
fork update from this fork's GitHub releases, not from Sidekick-Poe/Sidekick (`src/Sidekick.Common/SidekickRepository.cs`).

Close an installed upstream Sidekick before you start the fork build: both register the same hotkeys and share the
same settings database, so settings you change in one show up in the other.

## Offline tests (no game, no network)

```
./scripts/test.sh          # or .\scripts\test.ps1 on Windows
```

This runs every test project. The ones that matter for new features:

- **Trade request snapshots** (`tests/Sidekick.Game.Parser.Tests/Trade`). Each `Fixtures/poe2-en/*.txt` is an item
  copied from the game. The test parses it, builds the trade filters and the trade search request, and compares them
  with `<name>.request.json`. To add a case, paste an item into a new `.txt` file and run
  `./scripts/test.sh --update-snapshots` (`-UpdateSnapshots` in PowerShell), then read the new or changed
  `.request.json` files in the git diff. A change to parsing or to the default query shows up there without opening
  the game. The snapshots hold the filters as they are when the price check opens, so filters that start unchecked
  (open affixes, unidentified tier) are listed but not in the request JSON.
- **Parser tests** for affixes (English and French), corruption, category picker, unidentified tier, overrides. These
  check the request for the open affix modes (`weight2`) and the unidentified tier filter once checked.
- **Component tests** (bUnit, `tests/Sidekick.Modules.Tests`) for the open affix filter and the stat filter chip.
- **Trade session and Genie tests** (`tests/Sidekick.Modules.Tests/Trade`) run the real trade client against a local website
  and a local Genie.
- **Handler tests**: the advanced copy setting drives `Copy(withAlt:)`; the Alt+M default is skipped when it clashes
  with another keybind.

## Live probes (network, run on your machine)

The probes send the snapshot requests to the real PoE2 trade API and fetch every poe2db page the Alt+M mapping can
open. They are skipped unless `SIDEKICK_PROBES=1`, which the script sets.

```
./scripts/run-probes.sh    # or .\scripts\run-probes.ps1
```

Optional environment variables: `SIDEKICK_PROBE_LEAGUE` (default `Standard`), `SIDEKICK_POESESSID` (if the trade
site asks you to sign in). The trade probe waits between requests to stay under the rate limit, so it takes a few
minutes. A failure prints the request and the API's error.

Run them after a PoE2 patch or a change to the query code. They answer, without the game:

- whether PoE2 accepts a `weight2` group over the empty/unrevealed pseudo stats ("Empty or unrevealed" mode);
- whether each poe2db slug still exists.

## Still needs a check in game

These depend on text or behaviour the tests cannot see. Each one has a fallback noted.

1. **Unrevealed mod text.** Copy a rare with an unrevealed desecrated mod with Ctrl+Alt+C. The parser counts a
   prefix/suffix as unrevealed when its block says "Unrevealed" or "Veiled", or has no stat line. If the open affix
   count is wrong, paste the item into a new fixture.
2. **Empty count vs unrevealed.** Search "Empty" on an item with an unrevealed mod and check that results with an
   unrevealed mod are not counted as empty. If they are, "Empty" already covers both and the second mode is redundant.
3. **Unidentified tier text.** Copy an unidentified item that shows a tier and check that the "Unidentified tier"
   filter appears with the right number.
4. **Waystone tiers on poe2db** (Alt+M on tiers 1–5, 6–10, 11+).
5. **Open affix limits by base.** `ItemAffixLimits` holds the per-side limits: equipment and waystones 1/3
   (magic/rare), jewels and tablets 1/2, flasks, charms and relics 1 (magic only), plus any "+# Prefix (Suffix)
   Modifier allowed" stat on the item. Rare tablets assume both atlas passives (4 mods). Check a rare jewel with 3
   mods and a rare waystone with free slots show the right "Open" counts, and that the trade site's empty prefix
   pseudo returns results for jewels and waystones.
