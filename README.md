# Screeps MCP (C#)

ASP.NET Core (.NET 11) rewrite of azcoigreach/screeps-mcp using the official ModelContextProtocol C# SDK.

Env vars (prefix `SCREEPS_`): `SCREEPS_TOKEN` (or `SCREEPS_EMAIL` + `SCREEPS_PASSWORD`), `SCREEPS_SERVER`, `SCREEPS_BRANCH`, `SCREEPS_SHARD`.

    dotnet run --project src/ScreepsMcp --urls http://localhost:5000

- MCP (streamable HTTP): `/mcp`
- REST minimal APIs (all in `src/ScreepsMcp/Endpoints.cs`): `/health`, `/api/*`

Notes:
- Official servers (screeps.com) require an API token (`SCREEPS_TOKEN`); email/password works on private servers only.
- `SCREEPS_SHARD` (default `shard0`) is used when a tool call omits `shard`.
- Console logs, command results and CPU samples come over the WebSocket; without a token they are unavailable.
- Rate limits: a 429 with `x-ratelimit-*` headers (endpoint limit) is reported with its reset time; the global limit is retried briefly.
