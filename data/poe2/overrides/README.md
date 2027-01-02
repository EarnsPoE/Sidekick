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

`<language>/trade-filters.json` is a list of options missing from the trade filters. An entry whose option the
generated data already has is ignored. Fields: `categoryId`, `filterId`, `id`, `text`, and optionally `before` (the id
of the option to insert it before, otherwise it goes last) and `reason`. Example:

```json
[
  { "categoryId": "trade_filters", "filterId": "price", "before": "exalted_divine", "id": "exalted_chaos_divine", "text": "Exalted, Chaos, or Divine Orbs" }
]
```

Only add an option to the languages whose trade site lists it (`<site>/api/trade2/data/filters`), since its id is sent
to that site. This is why `zh` has no `exalted_chaos_divine`.

After an upstream data refresh, run the tests: `StatOverrideFileTests` and `TradeFilterOverrideFileTests` fail on any
entry the generated data now covers, so it can be deleted.
