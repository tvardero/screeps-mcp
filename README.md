# Screeps MCP (C#)

.NET 11 rewrite of azcoigreach/screeps-mcp using the official ModelContextProtocol C# SDK, over stdio.

Env vars (prefix `SCREEPS_`): `SCREEPS_TOKEN` (or `SCREEPS_EMAIL` + `SCREEPS_PASSWORD`), `SCREEPS_SERVER`, `SCREEPS_BRANCH`, `SCREEPS_SHARD`.

    dotnet run --project src/ScreepsMcp

Example MCP client config:

    { "command": "dotnet", "args": ["run", "--project", "/path/to/src/ScreepsMcp"] }
