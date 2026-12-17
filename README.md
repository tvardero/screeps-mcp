# Screeps MCP (C#)

> **Disclaimer:** 100% of the code in this repository was written by Claude (AI), directed by the repository owner.

.NET 11 rewrite of [azcoigreach/screeps-mcp](https://github.com/azcoigreach/screeps-mcp) using the official ModelContextProtocol C# SDK.

| Project | Purpose |
|---|---|
| `src/ScreepsMcp.Core` | Screeps API client, WebSocket console, service and MCP tools (shared) |
| `src/ScreepsMcp.Stdio` | MCP over stdio; for clients that start the server on demand |
| `src/ScreepsMcp.Http` | ASP.NET Core host: MCP over streamable HTTP at `/mcp`, REST minimal APIs (`src/ScreepsMcp.Http/Endpoints.cs`), `/health` |

Env vars (prefix `SCREEPS_`): `SCREEPS_TOKEN` (or `SCREEPS_EMAIL` + `SCREEPS_PASSWORD`), `SCREEPS_SERVER`, `SCREEPS_BRANCH`, `SCREEPS_SHARD`.

    dotnet run --project src/ScreepsMcp.Stdio
    dotnet run --project src/ScreepsMcp.Http --urls http://localhost:5000

Example stdio client config:

    { "command": "dotnet", "args": ["run", "--project", "/path/to/src/ScreepsMcp.Stdio"] }

Notes:
- Official servers (screeps.com) require an API token (`SCREEPS_TOKEN`); email/password works on private servers only.
- `SCREEPS_SHARD` (default `shard0`) is used when a tool call omits `shard`.
- Console logs, command results and CPU samples come over the WebSocket; without a token they are unavailable.
- Rate limits: a 429 with `x-ratelimit-*` headers (endpoint limit) is reported with its reset time; the global limit is retried briefly.

## Tests

    dotnet test --solution ScreepsMcp.slnx

xUnit v3 on Microsoft.Testing.Platform (pinned in `global.json`). Integration tests run the HTTP host in memory and the stdio host as a child process against a fake Screeps server; unit tests cover behavior. A GitHub Actions workflow runs them on every push to `main`, annotates failures, writes a job summary and uploads a TRX file.
