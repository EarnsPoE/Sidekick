# Sharing trade limits with PoE Pricing Genie

Sidekick and PoE Pricing Genie search the trade website from the same IP address, so GGG counts their requests together.
When the running Genie offers the interface below, Sidekick asks its governor before every trade request.

This page describes what Sidekick's client (`src/Sidekick.Apis.Common/Genie`) sends and expects. Genie's side is designed
and built in the Genie project, which can change this interface. If it does, change the client and this page to match.
**Genie does not offer the interface yet**, and the client was only tested against a stand-in.

## Finding Genie

Sidekick reads `sidekick.json` in `%APPDATA%\PoEPricingGenie` before each request. The file should exist only while Genie
is running and sharing. Sidekick never writes to that folder.

```json
{"version": 1, "port": 51234, "token": "..."}
```

Sidekick then calls `http://127.0.0.1:<port>/` with `Authorization: Bearer <token>`. Bodies are JSON and times are RFC 3339.

## Asking for permission

`POST /v1/lease`, with `kind` being `search`, `fetch` or `other`:

```json
{"version": 1, "app": "sidekick", "kind": "search", "new_sign_in": false}
```

| Answer | Body | What Sidekick does |
| --- | --- | --- |
| `200` | `{"lease": "<url-safe id>", "budget": [<window>, ...]}` | Sends the request |
| `409` | `{"reason": "limit", "retry_at": "...", "window": <window>, "budget": [...]}` | Waits up to 10 seconds in total, otherwise shows `window` and the retry time |
| Anything else, or nothing within 500 ms | | Uses its own limiter and shows that limits are not shared |

`reason` is `limit` (a window is full), `lockout` (GGG refuses requests) or `busy` (another request is in flight). Without
`retry_at`, Sidekick asks again after 100 ms.

`new_sign_in` is true from a sign-in until the next lease. The limits known for Sidekick are then obsolete, because GGG
gives signed-in users other limits. A lockout still applies.

## Reporting the result

`POST /v1/lease/<id>`, after every request, with only the `X-Rate-Limit-*` and `Retry-After` headers of GGG's response:

```json
{"sent": true, "status": 200, "headers": {"X-Rate-Limit-Policy": "...", "X-Rate-Limit-Rules": "Account,Ip"}}
```

`status` is 0 when no response arrived. `sent` is false when Sidekick did not send the request after all, so it does not
count. The answer is `200` with `{"budget": [...]}`.

## Window

A limit as it applies to Sidekick, with the latest count either app knows:

```json
{"policy": "trade-search-request-limit", "rule": "Ip", "limit": 600, "period_s": 21600, "used": 120, "restricted_s": 0}
```

## What Sidekick relies on

- The limits and counts come from GGG's responses, never from fixed numbers.
- A manual search does not wait for the queue, pacing or budget share of Genie's own searches.
- A lease ends by itself when Sidekick never reports back, for example after a crash. Sidekick waits up to 100 seconds for GGG.
- A lease is dropped when Sidekick closes the connection before the answer.

Cookies, search queries and listings are never sent to Genie.
