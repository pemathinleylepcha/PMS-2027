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

Step-by-step commands with verified results: [`Docs/RUNNING.md`](Docs/RUNNING.md).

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

The document is enriched rather than generated bare, so the reference page explains itself:

| Part | Where it comes from |
|---|---|
| Title, version, description, contact | `PmsDocumentTransformer` in `src/PMS.Api/OpenApi/` |
| `Bearer` security scheme (http, bearer, JWT) | `PmsDocumentTransformer` |
| Tag names and descriptions | `PmsDocumentTransformer`, matched to `[Tags]` on each controller |
| Per-operation security requirement | `PmsOperationTransformer`: added when the endpoint has `[Authorize]` and no `[AllowAnonymous]` |
| Operation summaries | XML doc comments, via `GenerateDocumentationFile` in `PMS.Api.csproj` |

`OpenApiTests` pins that contract: every operation must have a tag and a summary, every declared tag a
description, and the bearer requirement must appear on secured operations only. A new endpoint without
a `///` summary fails the suite instead of quietly rendering an untitled entry.

Because the summaries come from XML docs, `PMS.Api.csproj` sets `GenerateDocumentationFile` and
suppresses `CS1591`/`CS1573`. Removing that suppression turns every undocumented public member into a
build error under `TreatWarningsAsErrors`.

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
| `POST /api/auth/email/start` | Email a single-use sign-in link (always 202) |
| `POST /api/auth/email/verify` | Exchange the emailed link token for a session |
| `POST /api/auth/external` | Exchange an external provider's ID token for a session |
| `POST /api/auth/refresh` | Rotate a single-use refresh token into a new pair |
| `POST /api/auth/logout` | Revoke the session that owns a refresh token (anonymous, idempotent) |
| `POST /api/auth/logout-all` | Revoke every active session for the caller |
| `GET /api/auth/me` | Caller identity and the session the token belongs to |
| `GET /api/auth/sessions` | Caller's active sessions, current one flagged |
| `GET /health/live` | Liveness — process is up, no dependencies touched |
| `GET /health/ready` | Readiness — includes the database check |
| `GET /api/system/info` | Build identity and server time |
| `GET /api/system/appraisal-states` | The appraisal state machine, so the UI never duplicates it |
| `GET /api/forms/field-types` | Field types a template may use |
| `GET /api/forms/templates` | Published templates; drafts and archived versions for an Administrator |
| `GET /api/forms/templates/{id}` | One template with its JSON schema |
| `POST /api/forms/templates` | Create a draft template (Administrator) |
| `PUT /api/forms/templates/{id}` | Replace a draft's content (Administrator) |
| `POST /api/forms/templates/{id}/publish` | Publish a draft so it accepts submissions (Administrator) |
| `POST /api/forms/templates/{id}/archive` | Archive a template (Administrator) |
| `POST /api/forms/templates/{id}/submissions` | Submit answers to a published template |
| `GET /api/forms/submissions` | Caller's submissions, or all of them for an Administrator |
| `GET /api/forms/submissions/{id}` | One submission, for its owner or an Administrator |
| `POST /api/forms/uploads` | Upload a proof file (multipart `file`), returns its id |
| `GET /api/forms/uploads/{id}` | Upload metadata, for its owner or an Administrator |
| `GET /api/forms/uploads/{id}/content` | Upload bytes, for its owner or an Administrator |
| `GET /forms` | Server-rendered list of published forms (anonymous) |
| `GET /forms/{id}` | Server-rendered form fields for one published template (anonymous) |
| `POST /forms/{id}` | Submit a form from the browser (cookie, antiforgery) |
| `GET /forms/submissions/{id}` | Confirmation for the submitter (cookie) |
| `GET /forms/sign-in` | Browser sign-in: request a link, then exchange it for a cookie |
| `POST /forms/sign-out` | Clear the browser cookie (antiforgery) |
| `GET /scalar/v1` | Interactive API docs (development only) |
| `GET /` | Redirects to `/scalar/v1` in development only |
| `GET /sys` | System console — one browser page for seeding, user CRUD and forms |
| `GET /api/sys/status` | Environment, seeder, identity store and user count (Administrator) |
| `POST /api/sys/seed` | Run the configured seeder (Administrator) |
| `GET/POST/PUT/DELETE /api/sys/users` | User CRUD (Administrator) |

Every response carries `X-Correlation-Id`; an inbound value is reused, otherwise one is generated.

## Authentication

Passwordless. There is no password anywhere in the system: identity is proven either by a single-use
link delivered to the account's email, or by an external OAuth/OIDC provider.

**Email link flow.** `POST /api/auth/email/start` issues a 256-bit token, stores only its SHA-256 hash,
and emails `{Auth:MagicLinkBaseUrl}?token=...`. The frontend page reads `token` from the query string
and posts it to `/api/auth/email/verify`, which consumes the link and returns a session. The link is
single-use, expires after `Auth:LoginLinkLifetime` (15 minutes), and is never accepted as a GET so it
cannot leak through caches or referrers. `start` always answers 202 with the same body, so it cannot be
used to enumerate accounts.

**External providers.** `POST /api/auth/external` takes a provider key and an ID token. The token is
validated against the provider's published OIDC metadata — signature, issuer, audience, lifetime — and
never trusted unverified. A first sign-in links the provider subject to an existing provisioned account
by verified email; an unverified email claim is refused. Providers are configured under
`ExternalProviders:Providers` and are rejected while `Authority` or `ClientId` is empty.

**Sessions and tokens.** Bearer JWT access tokens (HS256, 15 minutes) plus opaque refresh tokens
(7 days) stored as SHA-256 hashes and rotated on every use. Reusing a consumed refresh token is treated
as a leak and revokes the whole session. Authorisation is deny-by-default: an endpoint must opt out with
`[AllowAnonymous]`, so an unmatched route returns 401 rather than 404.

**Rate limiting.** `email/start`, `email/verify` and `external` are limited per client IP
(`RateLimiting:EmailLogin:PermitLimit`, default 10 per minute) because each request can send mail.

Identity stores are in-memory placeholders (`InMemoryUserStore`, `InMemorySessionStore`,
`InMemoryRefreshTokenStore`, `InMemoryLoginLinkStore`, `InMemoryExternalLoginStore`) behind
`IUserStore` / `ISessionStore` / `IRefreshTokenStore` / `ILoginLinkStore` / `IExternalLoginStore`.
Replace the registrations in `PMS.Infrastructure/DependencyInjection.cs` with EF Core and Redis
implementations without touching the application layer.

### Development sign-in

In Development the API seeds one account per role, mints an ephemeral signing key, and logs outgoing
email instead of sending it — so the sign-in link appears in the API console. Tokens stop validating
when the process restarts.

| Email | Role |
|---|---|
| `faculty@pms.local` | Faculty |
| `hod@pms.local` | Hod |
| `dean@pms.local` | Dean |
| `hr@pms.local` | Hr |
| `vc@pms.local` | ViceChancellor |
| `admin@pms.local` | Administrator |

```bash
curl -X POST http://localhost:5278/api/auth/email/start \
  -H "Content-Type: application/json" \
  -d '{"email":"faculty@pms.local"}'
# then copy the token from the logged link and:
curl -X POST http://localhost:5278/api/auth/email/verify \
  -H "Content-Type: application/json" \
  -d '{"token":"<token from the link>"}'
```

## Seeding

Development and test data is defined once in `SeedData` (`PMS.Application/Seeding`) and written by one
of two seeders, so the in-memory and SQL paths cannot drift apart.

| Seeder | Writes through | Use when |
|---|---|---|
| `InMemoryDataSeeder` | `IUserStore` | The app runs on the placeholder stores (the default) |
| `SqlDataSeeder` | `PmsDbContext` | The app runs on SQL Server |

Both are idempotent: rows are matched on the normalised email and skipped when present, so startup
seeding on every launch never duplicates. `SeedResult` reports how many were created and skipped.

```jsonc
"Seed": {
  "Enabled": false,      // Development seeds regardless; other environments must opt in
  "Provider": "InMemory", // must match the store the API actually reads from
  "EnsureSchema": false   // SQL only: EnsureCreated before seeding, a dev convenience
}
```

`Provider` has to match the store in use. Seeding SQL while the API reads the in-memory stores writes
rows nothing will ever read. To run on SQL Server locally:

```bash
dotnet run --project src/PMS.Api --Seed:Provider=Sql --Seed:EnsureSchema=true
```

`EnsureSchema` calls `EnsureCreated`, which is fine for a throwaway development database and must be
replaced by migrations before anything real depends on the schema.

Seeded accounts: `faculty@`, `hod@`, `dean@`, `hr@`, `vc@`, `admin@` `pms.local`, one per role.

## Forms

The dynamic form engine starts with a versioned template and a submission. A template is a JSON
schema; the server parses and validates it before storing, and validates every submitted answer
against the published schema, so a hidden or read-only field is never trusted from the client.

```json
{
  "sections": [
    {
      "id": "employee-information",
      "title": "Employee Information",
      "fields": [
        { "name": "employeeName", "type": "text", "label": "Employee Name", "readOnly": true },
        { "name": "performanceRating", "type": "select", "label": "Performance Rating", "required": true, "options": [1, 2, 3, 4, 5] },
        { "name": "remarks", "type": "textarea", "label": "Remarks", "maxLength": 2000 }
      ]
    }
  ]
}
```

Supported types: `text`, `textarea`, `number`, `select`, `checkbox`, `date`, `email`, `proof`
(`GET /api/forms/field-types`). Unknown types, duplicate field names, a select without options and
malformed JSON are rejected with `FORM_SCHEMA_INVALID` and per-node errors.

A template may also use the component aliases `input-text`, `input-number` and `remark`, which map to
`text`, `number` and `textarea`. `FormFieldTypes.All` publishes the canonical names only.

`number` accepts decimals, not just whole numbers: totals are floating point because averages, medians
and modes are computed from them. A submission carrying `3.75` is stored as `3.75`.

`proof` answers with one object whose `kind` is `upload` or `link`, and `proofModes` on the field limits
which kinds it accepts (both when omitted):

```json
{ "name": "evidence", "type": "proof", "label": "Evidence", "proofModes": ["upload", "link"] }
```

```json
{ "kind": "link", "url": "https://example.org/reference" }
{ "kind": "upload", "fileId": "<id from POST /api/forms/uploads>", "fileName": "evidence.pdf" }
```

A link must be an absolute `http`/`https` URL with no embedded credentials, so a `javascript:` value
cannot reach a rendered page. An upload id is bound to the user who created it: a submission that cites
someone else's file is rejected with `VALIDATION_FAILED`, and reading that file returns 404.

Uploads are stored outside the web root under `Forms:UploadDirectory` (default
`<app>/uploads`) with a server-generated name, so the client's file name never becomes a path. The
content type must be in `Forms:AllowedContentTypes` (PDF, PNG, JPEG, DOCX, XLSX by default) and the file
must be at most `Forms:MaxUploadBytes` (10 MB by default); anything else is `FORM_UPLOAD_INVALID`.

Lifecycle: `Draft` → `Published` → `Archived`. Only a draft can be edited; publishing freezes the
schema so a submission always refers to a configuration that cannot change underneath it. A
submission copies the template key and version, so a later template change cannot reinterpret it.

`Forms:Provider` selects the store:

| Provider | Store | Use when |
|---|---|---|
| `InMemory` (default) | `InMemoryFormTemplateStore`, `InMemoryFormSubmissionStore`, `InMemoryFormUploadStore` | Local run with no database |
| `Sql` | `EfFormTemplateStore`, `EfFormSubmissionStore`, `EfFormUploadStore` on `PmsDbContext` | SQL Server |

Upload bytes always go to disk through `LocalFormFileStorage`, whatever the metadata store is.

```bash
dotnet run --project src/PMS.Api --Forms:Provider=Sql --Seed:Provider=Sql --Seed:EnsureSchema=true
```

`EnsureSchema` creates the form tables along with the identity tables. The EF mapping and the unique
index on `(Key, Version)` are covered by tests against SQLite; SQL Server itself is not verified on
this machine.

### Server-rendered pages

`GET /forms` and `GET /forms/{id}` are MVC views under `src/PMS.Api/Views/FormsView/`, rendered by
`FormsViewController`. They are deliberately plain: no CSS and no client script. Only published
templates are rendered, which matches the API's visibility rule for a non-administrator, so the pages
carry no drafts and no user data.

Submitting needs a browser session, because a navigation cannot send a bearer token. The cookie scheme
`PmsCookie` is registered next to bearer authentication but is never the default challenge scheme, so an
unauthenticated API call still answers 401 instead of redirecting. A default policy scheme picks the
handler per request: bearer when an `Authorization` header is present, the cookie otherwise.

Sign-in reuses the passwordless link flow. `GET /forms/sign-in` asks for an address, the emailed token is
exchanged at `GET /forms/sign-in/complete`, and the resulting cookie carries the same `sub`, `email`,
`name`, `role` and `sid` claims as the bearer token. In Development `Auth:MagicLinkBaseUrl` points at
that complete endpoint, so the link lands on the browser flow without the React app. `POST /forms/{id}`
requires the cookie and an antiforgery token, validates the answers through `IFormService` against the
published schema, and redirects to `GET /forms/submissions/{id}`. A rejected answer re-renders the form
with the schema's per-field errors and what the user typed.

The view folder is `FormsView`, not `Forms`, because MVC resolves views from the controller name
(`FormsViewController`). Renaming the controller means renaming the folder with it. The sign-in views
live in `Views/FormsSignIn/`, matching `FormsSignInController`.

## System console

Open <http://localhost:5278/sys> for a single browser page that drives seeding, user CRUD and form
templates — no Swagger round-trips and no editing `.cs` files to change fixture data.

The page is plain HTML served from `src/PMS.Api/wwwroot/sys/index.html`. It signs in with the same
passwordless flow (request a link, paste the token from the API console), keeps the access token in
`sessionStorage`, and calls `/api/sys/*` with a bearer token.

Every `/api/sys` action requires the **Administrator** role, so sign in as `admin@pms.local`. Seeding is
additionally refused outside Development unless `Seed:Enabled` is set. The status panel warns when
`Seed:Provider` disagrees with the store the API actually reads from, because that combination seeds
rows nothing will read.

The **Forms** panel lists templates with their status, version and field count, creates a draft from the
schema JSON in the editor, and publishes or archives a version. Publish and archive ask for confirmation
first, because a published template is immutable. A **Submissions** table below it shows every stored
submission with its answers; an administrator sees all of them, not just their own. The panel calls
`/api/forms/*`, so it needs the Administrator role for the write actions and shows drafts that a
non-administrator would not see.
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
| `Forms:Provider` | `InMemory` (default) or `Sql`; must match the store the API reads |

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

## Licence

**Source-available, not open source.** See [LICENSE](LICENSE).

| Permitted | Not permitted |
|---|---|
| Viewing and reading the source | Modifying or creating derivative works |
| Building, running and deploying it unmodified | Redistributing, sublicensing or selling it |
| Personal, educational and internal organisational use | Merging it into another work |

External contributions are not accepted — see [CONTRIBUTING.md](CONTRIBUTING.md). Security reports go
through [SECURITY.md](SECURITY.md), not a public issue. For anything outside these terms, written
permission from the copyright holder is required.
