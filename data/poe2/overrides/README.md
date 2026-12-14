# Fork data overrides

Files here correct the generated data in `data/poe2/<language>/` without editing it, so an upstream data refresh
can't undo a fix. They are optional: a missing file means no overrides.

`<language>/stats.json` is a list of entries:

| Kind | Fields | Effect |
| --- | --- | --- |
| New stat or alias | `text`, `tradeIds` | Adds a stat. Use it for wording the data doesn't have yet, mapped to an existing or new trade id. `#` stands for each number, as in the generated files; the line pattern is built from the text. |
| Add trade ids | `match`, `addTradeIds` | Adds ids (like a missing category) to every stat whose text equals `match`. |
| Replace trade ids | `match`, `replaceTradeIds` | Replaces the ids of every stat whose text equals `match`. |

Every entry can carry a `reason`. Example:

```json
[
  { "text": "+#% to Fire Resistance while Shapeshifted", "tradeIds": ["explicit.stat_1234567890"], "reason": "New in 0.5, not in the data yet" },
  { "match": "+# to maximum Life", "addTradeIds": ["sanctum.stat_3299347043"], "reason": "Missing category" }
]
```

After an upstream data refresh, run the tests: `StatOverrideFileTests` fails on any entry the generated data now
covers, so it can be deleted.
