# CLAUDE.md

C# (.NET 11) rewrite of azcoigreach/screeps-mcp: an MCP server for Screeps over stdio and HTTP. All code is written by Claude, directed by the repository owner (tvardero).

## Layout

- `src/ScreepsMcp.Core`: Screeps API client, console WebSocket, `ScreepsService`, `ScreepsTools` (MCP tools). Shared by both hosts.
- `src/ScreepsMcp.Stdio`: generic host, MCP over stdio. stdout carries the protocol, so all logs go to stderr.
- `src/ScreepsMcp.Http`: ASP.NET Core host, MCP at `/mcp`, REST minimal APIs, `/health`. All endpoints live in the single root file `Endpoints.cs` (C# 14 `extension` block).
- `tests/ScreepsMcp.Tests`: xUnit v3 on Microsoft.Testing.Platform.
- Reference for the Screeps API: github.com/screepers/node-screeps-api (source and guides); docs.screeps.com may not be reachable from the sandbox.

## Commands

The sandbox has no .NET by default. Install the SDK pinned in `global.json`:

    curl -sSL https://dot.net/v1/dotnet-install.sh -o /tmp/dotnet-install.sh
    bash /tmp/dotnet-install.sh --channel 11.0
    export PATH=$HOME/.dotnet:$PATH DOTNET_ROOT=$HOME/.dotnet DOTNET_CLI_TELEMETRY_OPTOUT=1

(needs the dot.net, builds.dotnet.microsoft.com and nuget hosts allowed).

    dotnet build
    dotnet test --solution ScreepsMcp.slnx
    dotnet test --project tests/ScreepsMcp.Tests --filter-method "*Name*"

The stdio integration tests start `src/ScreepsMcp.Stdio/bin/{config}/net11.0/ScreepsMcp.Stdio.dll`, so build first. Run with `dotnet run --project src/ScreepsMcp.Stdio` or `...Http --urls http://localhost:5000`.

## Workflow

- Commit straight to `main` (no pull requests). Pull before editing: the owner also commits there.
- CI (`.github/workflows/test.yml`) builds and tests on every push to `main`.
- Commit messages end with the attribution lines the harness requests (Co-Authored-By and Claude-Session).

## Code style (owner's rules)

- .NET 11, pinned in `global.json` (also pins the MTP test runner).
- No primary constructors: classic constructors with fields. Positional records for plain DTOs are fine.
- LINQ instead of spread collection expressions (`[.. x]`); empty `[]` is fine.
- Options: data annotations on `ScreepsOptions`, registered with `AddOptionsWithValidateOnStart<T>().Bind(...).ValidateDataAnnotations()`.
- Configuration comes from `builder.Configuration.AddEnvironmentVariables("SCREEPS_")` (`SCREEPS_TOKEN` binds to `Token`); no manual env routing.
- Service registration is inline in each host's `Program.cs`, not in an extension method.
- Avoid one-file folders; put such files in the project root.
- All namespaces are prefixed with `tvardero.` (for example `tvardero.ScreepsMcp.Screeps`). Project and folder names are not.
- `TreatWarningsAsErrors` is false; only nullable warnings are errors (`WarningsAsErrors` = `nullable`).
- Throw `McpException` only for errors the caller can act on (missing credentials, bad input, an error returned by the Screeps API). Unexpected exceptions stay generic for the client and are logged on the server. No blanket try/catch in tools.
- No emojis in code, messages or docs.

## Testing approach

- Prefer integration tests. They share one host: the assembly fixture `ScreepsHostsFixture` starts a fake Screeps server (HTTP and WebSocket), the HTTP host in memory and an MCP client once for the whole run. Reuse it; do not start extra hosts per test.
- Use unit tests only for behavior checks (ring buffer, rate limits, token refresh, validation).
- Test parallelism is off (`xunit.runner.json`) because tests share host state.

## Screeps API notes

- Auth: API token in `X-Token` and `X-Username`. Email/password only works on private servers (`POST /api/auth/signin`); official servers need `SCREEPS_TOKEN`.
- Shard is required on official servers; `SCREEPS_SHARD` (default `shard0`) is used when a call omits it.
- Console logs, command results and CPU samples arrive over the WebSocket (`/socket/websocket`, `auth <token>`, `subscribe user:<id>/console`, `/cpu`, optional `gz:` zlib frames).
- Rate limits: global 120 requests per minute (retried briefly); endpoint limits send `x-ratelimit-*` headers and are reported with their reset time.
- Memory payloads may be `gz:` plus base64 zlib.
