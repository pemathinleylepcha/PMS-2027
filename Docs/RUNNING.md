# Running PMS-2027

Every command here was executed on this machine on 2026-12-27 and its result recorded. Where a command
could not run, that is stated rather than assumed.

## Prerequisites

| Tool | Required | Status on this machine |
|---|---|---|
| .NET SDK | 10.0.405 (pinned by `global.json`) | Installed — `dotnet --version` → `10.0.405` |
| Node.js | 22+ (for `web/` only) | **Not installed** — `node` and `npm` are not on PATH |
| SQL Server | Optional; only for `--Seed:Provider=Sql` | LocalDB present but broken (see below) |
| Redis | Optional | Not required for in-memory mode |

The API runs with no external dependencies in its default configuration: identity, forms and seeding
all use in-memory stores.

## Build

```bash
cd C:/Users/Thinley/Documents/WORK/PMS-2027
dotnet build PMS.sln
```

Expected: `Build succeeded. 0 Warning(s) 0 Error(s)`. Warnings are errors here, and the analyzers run at
`latest-recommended`, so a warning fails the build.

## Test

```bash
dotnet test PMS.sln
```

Expected: `100 passed, 0 failed` — 34 unit (`PMS.UnitTests`) and 66 integration
(`PMS.IntegrationTests`).

## Run the API

```bash
dotnet run --project src/PMS.Api
```

Listens on <http://localhost:5278> by default. To pin a different port:

```bash
dotnet run --project src/PMS.Api --urls http://localhost:5293
```

### Endpoints to check once it is up

| Path | Expected | Meaning |
|---|---|---|
| `/health/live` | 200 | Process is alive; touches no dependency |
| `/health/ready` | 503 without SQL Server | Readiness includes a database check |
| `/scalar/v1` | 200 | Interactive API reference |
| `/openapi/v1.json` | 200 | OpenAPI document |
| `/` | 302 → `/scalar/v1` | Development-only landing redirect |
| `/api/system/info` | 200 | Anonymous build identity and server time |
| `/api/forms/templates` | 401 | Deny by default without a token |
| `/forms/sign-in` | 200 | Browser sign-in page |

`/health/ready` returning 503 is correct when no database is reachable. Use `/health/live` for smoke
checks that must not depend on infrastructure.

## Sign in without a password

There is no password anywhere. Sign-in is an emailed single-use link.

```bash
curl -X POST http://localhost:5278/api/auth/email/start \
  -H "Content-Type: application/json" \
  -d '{"email":"faculty@pms.local"}'
```

In Development the link is written to the API console by `DevelopmentEmailSender` — copy the token from
the logged link, then:

```bash
curl -X POST http://localhost:5278/api/auth/email/verify \
  -H "Content-Type: application/json" \
  -d '{"token":"<token from the link>"}'
```

The response carries `tokens.accessToken` and `tokens.refreshToken`. Send the access token as
`Authorization: Bearer <accessToken>` — `Bearer` is the scheme prefix, not part of the stored token.

For the browser flow, open <http://localhost:5278/forms/sign-in> instead; the emailed link lands on
`/forms/sign-in/complete` and sets the `pms.auth` cookie.

Seeded accounts, all `@pms.local`: `faculty`, `hod`, `dean`, `hr`, `vc`, `admin`.

## Seeding

```bash
# in-memory (default)
dotnet run --project src/PMS.Api --Seed:Enabled=true

# SQL Server
dotnet run --project src/PMS.Api --Seed:Provider=Sql --Seed:EnsureSchema=true
```

`Seed:Provider` must match the store the API actually reads from. Seeding SQL while the app reads
in-memory stores writes rows nothing will read. `EnsureSchema` calls `EnsureCreated`, which is a
development convenience and must be replaced by migrations before anything real depends on the schema.

## Forms on SQL Server

```bash
dotnet run --project src/PMS.Api --Forms:Provider=Sql --Seed:Provider=Sql --Seed:EnsureSchema=true
```

Upload bytes always go to disk through `LocalFormFileStorage`, whatever the metadata store is.

## Frontend

```bash
cd web && npm install && npm run dev     # http://localhost:5173
cd web && npm run lint                   # oxlint
cd web && npm run build                  # tsc -b && vite build
```

**Not verified here:** Node.js is not installed on this machine, so these three commands could not be
run. Install Node 22+ first.

## Known local problems

| Symptom | Cause | Action |
|---|---|---|
| `MSB3027` / file locked by `PMS.Api` | `dotnet run` leaves a child `PMS.Api.exe` behind | `taskkill /T /F /IM PMS.Api.exe` |
| `database '' on server ''` | Empty connection string; `GetConnectionString` returns `""`, not `null` | Fixed in `3237874`; test with `string.IsNullOrWhiteSpace` |
| `/health/ready` always 503 | LocalDB is broken here: `sqllocaldb start MSSQLLocalDB` fails with "Unexpected error occurred inside a LocalDB instance API method call" | Expected; use `/health/live` |
| `Author identity unknown` on commit | No global git identity on this machine | Set repo-locally; commits also need `git -c commit.gpgsign=false` |
| `bash` in PowerShell says "no installed distributions" | PowerShell resolves `bash` to the WSL launcher | Use `& "C:\Program Files\Git\bin\bash.exe" script.sh` |

## Verified on 2026-12-27

| Command | Result |
|---|---|
| `dotnet build PMS.sln` | Build succeeded, 0 warnings, 0 errors |
| `dotnet test PMS.sln` | 100 passed, 0 failed (34 unit, 66 integration) |
| `dotnet run --project src/PMS.Api --urls http://localhost:5293` | Started, live in 1s |
| `/health/live`, `/scalar/v1`, `/openapi/v1.json`, `/api/system/info`, `/forms/sign-in` | 200 |
| `/` | 302 → `/scalar/v1` |
| `/api/forms/templates` unauthenticated | 401 |
| `/health/ready` | 503 — correct, no database |
| `node --version`, `npm --version` | Not found — frontend commands not run |
