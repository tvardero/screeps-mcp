# Screeps MCP (C#)

.NET 11 rewrite of azcoigreach/screeps-mcp using the official ModelContextProtocol C# SDK, over stdio.

Env vars (prefix `SCREEPS_`): `SCREEPS_TOKEN` (or `SCREEPS_EMAIL` + `SCREEPS_PASSWORD`), `SCREEPS_SERVER`, `SCREEPS_BRANCH`, `SCREEPS_SHARD`.

    dotnet run --project src/ScreepsMcp

Example MCP client config:

    { "command": "dotnet", "args": ["run", "--project", "/path/to/src/ScreepsMcp"] }

Notes:
- Official servers (screeps.com) require an API token (`SCREEPS_TOKEN`); email/password works on private servers only.
- `SCREEPS_SHARD` (default `shard0`) is used when a tool call omits `shard`.
- Console logs, command results and CPU samples come over the WebSocket; without a token they are unavailable.
- Rate limits: a 429 with `x-ratelimit-*` headers (endpoint limit) is reported with its reset time; the global limit is retried briefly.
