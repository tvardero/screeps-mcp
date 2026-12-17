# Screeps MCP (C#)

ASP.NET Core (.NET 11) rewrite of azcoigreach/screeps-mcp using the official ModelContextProtocol C# SDK.

Env vars (prefix `SCREEPS_`): `SCREEPS_TOKEN` (or `SCREEPS_EMAIL` + `SCREEPS_PASSWORD`), `SCREEPS_SERVER`, `SCREEPS_BRANCH`, `SCREEPS_SHARD`.

    dotnet run --project src/ScreepsMcp --urls http://localhost:5000

- MCP (streamable HTTP): `/mcp`
- REST minimal APIs (one file per area in `src/ScreepsMcp/Endpoints`): `/health`, `/api/*`
