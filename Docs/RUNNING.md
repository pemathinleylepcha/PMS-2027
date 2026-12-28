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

## One command

`scripts/run.sh` (Git Bash) and `scripts/run.ps1` (PowerShell) start the API and the frontend together,
wait until both answer, and stop both on Ctrl+C.

```bash
./scripts/run.sh                       # API 5278, Vite 5173
./scripts/run.sh -p 5300 -w 5174       # different ports
./scripts/run.sh --no-web              # API only
./scripts/run.sh --no-seed --no-build  # skip seeding and the build
```

```powershell
.\scripts\run.ps1
.\scripts\run.ps1 -Port 5300 -WebPort 5174
.\scripts\run.ps1 -NoWeb
.\scripts\run.ps1 -NoSeed -NoBuild
```

Both scripts clear an orphaned `PMS.Api.exe` first, which is what otherwise fails the next build with
`MSB3027`. Logs go to `.run/api.log` and `.run/vite.log`, and a failed start prints the tail of the
relevant log instead of only reporting that it failed.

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

Node 26.15.1 / npm 11.21.3 are installed here; lint reports 0 warnings and the build passes.

The React app is the primary UI. It signs in with the same passwordless flow as the API and keeps the
bearer pair in `localStorage`, refreshing it once on a 401.

| Route | Page |
|---|---|
| `/sign-in` | Email entry; `POST /api/auth/email/start` |
| `/auth/verify?token=...` | Exchanges the emailed token via `POST /api/auth/email/verify` |
| `/dashboard` | Identity, counts, recent submissions, workflow states |
| `/forms` | Published templates |
| `/forms/{id}` | Renders the template schema, scores marks, submits |
| `/submissions`, `/submissions/{id}` | Own submissions and their answers |
| `/admin` | Users, forms, campaigns and email automation (HR and Administrator only) |

The API also serves the built SPA from `web/dist`, so the whole app works from the API origin alone
once `npm run build` has run: `/dashboard`, `/admin` and `/sign-in` return the shell on
`http://localhost:5278`, while `/api/*` keeps its JSON 404 (401 when anonymous). `Spa:Root` overrides
the folder. Without a build the fallback is skipped and `/` redirects to Scalar in Development.

`Auth:MagicLinkBaseUrl` decides where the emailed link lands. Both point at the SPA's `/auth/verify`
route — `appsettings.json` at `http://localhost:5173/auth/verify` (Vite) and
`appsettings.Development.json` at `http://localhost:5278/auth/verify` (API origin). The link must land
on the SPA, not on the Razor page: `POST /api/auth/email/verify` is what stores the bearer pair the
React app reads.

That same call also sets the `PmsCookie`, so one link signs the browser in for both surfaces. Cookies
ignore the port, so a session started on `:5278` is also visible to `:5173`; the app calls
`GET /api/auth/me` on load and adopts a cookie session when no bearer pair is stored. Signing out
clears both (`POST /api/auth/logout` and `POST /api/auth/cookie/sign-out`).

Vite's SPA fallback serves `index.html` for deep links, so `/auth/verify` works on a hard reload. The
API does the same for its own origin, so a production reverse proxy only has to forward to the API.

## Known local problems

| Symptom | Cause | Action |
|---|---|---|
| `MSB3027` / file locked by `PMS.Api` | `dotnet run` leaves a child `PMS.Api.exe` behind | `taskkill /T /F /IM PMS.Api.exe` |
| `database '' on server ''` | Empty connection string; `GetConnectionString` returns `""`, not `null` | Fixed in `3237874`; test with `string.IsNullOrWhiteSpace` |
| `/health/ready` always 503 | LocalDB is broken here: `sqllocaldb start MSSQLLocalDB` fails with "Unexpected error occurred inside a LocalDB instance API method call" | Expected; use `/health/live` |
| `Author identity unknown` on commit | No global git identity on this machine | Set repo-locally; commits also need `git -c commit.gpgsign=false` |
| `bash` in PowerShell says "no installed distributions" | PowerShell resolves `bash` to the WSL launcher | Use `& "C:\Program Files\Git\bin\bash.exe" script.sh` |
| `scripts/run.sh` fails with `bad substitution` and `Repository D:/` | The `bash` on PATH is BusyBox ash, which rejects `BASH_SOURCE` and `pipefail` | Fixed: the script re-execs under Git Bash, or use `& "C:\Program Files\Git\bin\bash.exe" scripts/run.sh` |
| `error CA2026` or other analyzer errors that CI does not show | `global.json` is resolved from the working directory, so building from outside the repo picks the newest SDK (11.0.100 here) and its analyzers | Build from the repo root; both run scripts now do |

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
| `node --version`, `npm --version` | Node 26.15.1, npm 11.21.3 |

## Verified on 2026-12-27 (run scripts)

| Check | Result |
|---|---|
| `bash -n scripts/run.sh` | Syntax OK |
| `run.ps1` parser check | Syntax OK |
| `./scripts/run.sh --port 5298 --web-port 5174` | API live, Vite ready, both URLs printed |
| `./scripts/run.sh` endpoints | `/health/live` 200, `/scalar/v1` 200, `/forms` 200, Vite 200, proxy `/api/system/info` 200, proxy `/api/forms/templates` 401 |
| `.\scripts\run.ps1 -Port 5302 -WebPort 5177` | Same six results |
| Ctrl+C / task stop | both ports free, no `PMS.Api.exe`, no `node.exe` |
| Logs | `.run/api.log` and `.run/vite.log` written, `.run/` ignored by git |

## Verified on 2026-12-27 (React UI)

Driven with agent-browser against Edge, API on 5278 and Vite on 5173.

| Check | Result |
|---|---|
| `/sign-in` | Renders; submitting `faculty@pms.local` shows "Check your inbox" |
| `/auth/verify?token=...` | Token exchanged, redirected to `/dashboard` |
| `/dashboard` | Identity, 10 available forms, workflow table |
| `/forms` | 10 published templates listed |
| `/forms/{id}` | 5 sections, marks, weightages, total 115, all inputs render |
| Submit | Navigated to `/submissions/{id}`; answers persisted (7 answers) |
| `/submissions` | Lists the submission with version and timestamp |
| `npm run lint` | 0 warnings, 0 errors |
| `npm run build` | Passes |
