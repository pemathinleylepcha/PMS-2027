# PMS-2027

Faculty performance management system for SMU / SMIMS, built on a reusable dynamic form and
workflow platform. Requirements and decisions live in [`Docs/`](Docs) — start with
[`Docs/specifications.md`](Docs/specifications.md).

## Layout

```
PMS.sln
global.json                  SDK pin (10.0.405, latestFeature roll-forward)
Directory.Build.props        shared compiler + analyzer settings
Directory.Packages.props     central package versions
src/
  PMS.Domain/                entities, enums, state machines — no dependencies
  PMS.Application/           use cases, abstractions (IClock), DI composition
  PMS.Infrastructure/        EF Core, Redis, SendGrid, DI composition
  PMS.Api/                   controllers, middleware, auth, health checks, OpenAPI/Scalar
tests/
  PMS.UnitTests/             domain and application logic
  PMS.IntegrationTests/      API surface via WebApplicationFactory
web/                         React 19 + Vite + TypeScript
deploy/nginx/pms.conf        reverse proxy, static hosting, TLS, load balancing
.github/workflows/ci.yml     build + test + lint on push and PR
Docs/                        requirements, specifications, trackers
```

Dependencies point inward: `Api → Infrastructure → Application → Domain`. `Domain` references nothing.

## Prerequisites

- .NET SDK 10.0.405 (see `global.json`)
- Node.js 22+
- SQL Server (LocalDB is enough for development)
- Redis — optional; the API falls back to an in-process cache when `Redis:ConnectionString` is empty

## Run

```bash
# API — http://localhost:5278, Scalar docs at /scalar/v1
dotnet run --project src/PMS.Api

# Frontend — http://localhost:5173, proxies /api and /health to the API
cd web && npm install && npm run dev
```

### Scalar API reference

Open <http://localhost:5278/scalar/v1> while the API runs in Development. Opening
<http://localhost:5278/> redirects there, so there is no bare 404 to work around.

Scalar is mapped only when `ASPNETCORE_ENVIRONMENT=Development`, together with the OpenAPI document at
`/openapi/v1.json`. Both are absent in other environments by design — expose them deliberately if a
non-development environment ever needs them.

## Build and test

```bash
dotnet build PMS.sln
dotnet test PMS.sln

cd web && npm run lint && npm run build
```

The build treats warnings as errors and runs the .NET analyzers at `latest-recommended`, so a clean
build is a real gate rather than a formality.

## Endpoints

| Route | Purpose |
|---|---|
| `GET /health/live` | Liveness — process is up, no dependencies touched |
| `GET /health/ready` | Readiness — includes the database check |
| `GET /api/system/info` | Build identity and server time |
| `GET /api/system/appraisal-states` | The appraisal state machine, so the UI never duplicates it |
| `GET /scalar/v1` | Interactive API docs (development only) |
| `GET /` | Redirects to `/scalar/v1` in development only |

Every response carries `X-Correlation-Id`; an inbound value is reused, otherwise one is generated.
Errors use the problem-details contract with `code` and `traceId` extensions.

## Configuration

Settings live in `src/PMS.Api/appsettings.json` with empty secrets. Supply real values through
environment variables, `dotnet user-secrets`, or the deployment secret store — never source control.

| Key | Purpose |
|---|---|
| `ConnectionStrings:Pms` | SQL Server connection string; defaults to LocalDB |
| `Redis:ConnectionString` | Empty disables Redis and uses an in-process cache |
| `SendGrid:ApiKey`, `SendGrid:FromEmail` | Outbound email; empty means email is not configured |
| `Jwt:Issuer`, `Jwt:Audience`, `Jwt:SigningKey` | Token validation; empty `SigningKey` denies every token |

## Conventions

- File-scoped namespaces, primary constructors, `sealed` by default.
- `ArgumentNullException.ThrowIfNull` on public entry points.
- Structured logging via `[LoggerMessage]` source-generated delegates — `CA1848` is an error.
- Validation is authoritative on the server; client validation is usability only.
- New packages go in `Directory.Packages.props`, not in a `.csproj`.

## Status

Phase 1 (scaffolding) is complete: buildable solution, layered projects, health checks, problem-details
errors, correlation ids, JWT/RBAC wiring, EF Core + Redis + SendGrid composition, React shell, CI.
See `Docs/specifications.md` §8 for the milestone plan and §11 for open decisions.
