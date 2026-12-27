# AGENTS.md

Instructions for coding agents working in this repository. Read this before changing code.

## What this is

PMS-2027 — a faculty performance management system for SMU / SMIMS running on a reusable dynamic form
and workflow platform. Requirements are in `Docs/`; `Docs/specifications.md` is the consolidated view and
`Docs/Dynamic_Form_Platform_Main_Working_Area_Daily_Tracking.md` holds the trackers and decision log.

## Commands

Full runbook with verified results: `Docs/RUNNING.md`.

```bash
dotnet build PMS.sln                 # must stay at 0 warnings, 0 errors
dotnet test PMS.sln                  # unit + integration
dotnet run --project src/PMS.Api     # http://localhost:5278

cd web && npm run lint               # oxlint
cd web && npm run build              # tsc -b && vite build
cd web && npm run dev                # http://localhost:5173
```

Run `dotnet build` and `dotnet test` before claiming a change works. The build is a gate, not a
formality: warnings are errors and analyzers run at `latest-recommended`.

## Layout and dependency direction

`Api → Infrastructure → Application → Domain`. `Domain` references no other project and no packages.
Put a type in the lowest layer that can own it.

| Project | Owns |
|---|---|
| `PMS.Domain` | Entities, enums, state machines, invariants. No I/O, no framework types. |
| `PMS.Application` | Use cases, abstractions (`IClock`), DTOs, `AddApplication()`. |
| `PMS.Infrastructure` | EF Core `PmsDbContext`, Redis, SendGrid, `AddInfrastructure(config)`. |
| `PMS.Api` | Controllers, middleware, auth, health checks, OpenAPI/Scalar, `Program.cs`. |

## Conventions

- File-scoped namespaces; primary constructors; `sealed` unless inheritance is designed for.
- `ArgumentNullException.ThrowIfNull` on public entry points.
- Logging uses `[LoggerMessage]` source-generated delegates. `CA1848` is an error, so
  `logger.LogError(...)` with a message template will not compile.
- Server validation is authoritative. Client validation is usability only; never treat hidden or
  read-only fields as security controls.
- Errors use the problem-details contract with `code` and `traceId` extensions.
- Test method names use underscores (`Draft_can_only_move_to_submitted`). `CA1707` is suppressed per
  test project.

## Package management

Central package management is on. Add a `<PackageVersion>` to `Directory.Packages.props` and a
version-less `<PackageReference>` to the `.csproj`. A `Version=` attribute on a `PackageReference`
fails the build.

`Microsoft.Bcl.Cryptography` is pinned to `10.0.16` in `Directory.Packages.props` because the version
pulled in transitively by the JWT packages has a known high-severity advisory and `NU1903` is an error.

## Gotchas

- `dotnet new sln` produces `.slnx` on .NET 10. This repo uses the classic `PMS.sln` for tooling
  compatibility — do not regenerate it as `.slnx`.
- `Directory.Build.targets` conditions using `$([System.String]::Copy('$(MSBuildProjectName)').EndsWith('.Tests'))`
  evaluate to `False` here even when the name matches. Set per-project properties in the `.csproj`
  instead of relying on that condition.
- `python` and `python3` are broken on this machine (`0x80070003`). To read a `.docx`, unzip it and
  parse `word/document.xml` with Node.
- `*.docx` is in `.gitignore` and the two files in `Docs/` are untracked on purpose: Word stores author
  metadata in `docProps/core.xml`. They exist locally only, so a fresh clone has the Markdown record and
  not the Word originals. Do not re-add them with `git add -f`.
- The API registers JWT bearer auth unconditionally. With an empty `Jwt:SigningKey` every token is
  rejected, which is the intended deny-by-default posture. In Development an ephemeral key is minted at
  startup so login works without configuration; tokens stop validating on restart.
- Authorisation uses a fallback policy requiring an authenticated user. Any new endpoint must add
  `[AllowAnonymous]` to be reachable, and unmatched routes return 401 rather than 404.
- Identity stores are in-memory singletons behind `IUserStore` / `ISessionStore` / `IRefreshTokenStore` /
  `ILoginLinkStore` / `IExternalLoginStore`. They hold object references, so `UpdateAsync` is
  effectively a no-op; do not rely on them for durability. Swap the registrations in
  `PMS.Infrastructure/DependencyInjection.cs` for EF Core and Redis implementations.
- Authentication is passwordless. There is no password hash, no `IPasswordHasher`, and no password
  column — do not reintroduce one. Sign-in is an emailed single-use link or an external OIDC provider.
- A session is bound to the user it was created for. `GetUserAsync`, `RefreshAsync` and `LogoutAsync`
  all assert `session.UserId == token.UserId`; dropping that check lets a token carrying one user's
  `sub` and another user's `sid` authenticate as the first user.
- `IEmailSender` is `DevelopmentEmailSender` in Development (logs the message, so the sign-in link is in
  the console) and `UnconfiguredEmailSender` elsewhere (throws). Wire SendGrid before relying on emailed
  links outside Development.
- Seeding is one definition (`SeedData`) with two writers (`InMemoryDataSeeder`, `SqlDataSeeder`) chosen
  by `Seed:Provider`. The provider must match the store the API reads from, or seeded rows are invisible.
  Both seeders are idempotent on the normalised email. `Seed:EnsureSchema` uses `EnsureCreated` and is a
  development convenience only — use migrations for anything real.
- `PmsDbContext` maps the identity tables (`Users`, `UserSessions`, `RefreshTokens`, `LoginLinkTokens`,
  `ExternalLogins`) via `IEntityTypeConfiguration` classes in `Persistence/Configurations`. `User.Roles`
  is a primitive collection mapped to a JSON column.
- The system console lives at `/sys` (`wwwroot/sys/index.html`) and talks to `/api/sys`. Every
  `/api/sys` action requires the Administrator role; seeding is also refused outside Development unless
  `Seed:Enabled`. Static files are served before authorisation, so the page itself is public HTML — keep
  it free of data and let the API enforce access. Its Forms panel calls `/api/forms/*` instead, so the
  write actions there need the Administrator role and it shows drafts a non-administrator cannot see.
- `IUserStore` gained `ListAsync` and `DeleteAsync` for the console. Any future SQL implementation must
  provide both, or `/api/sys/users` breaks.
- Forms follow the same provider rule as seeding: `Forms:Provider` must match the store the API reads,
  or a template created through one path is invisible to the other. `InMemory` is the default so a
  local run needs no database; `Sql` uses `EfFormTemplateStore` / `EfFormSubmissionStore`.
- `FormSchema.Parse` is the only way to obtain a `FormSchema`, and it rejects unknown field types,
  duplicate field names, a select without options and malformed JSON. Publishing re-parses, so a
  template cannot reach `Published` with a schema the server cannot validate against.
- A published template is immutable and a submission copies `TemplateKey` + `TemplateVersion`. Do not
  add an edit path for published templates without versioning them, or stored answers become
  uninterpretable.
- SQLite cannot translate `ORDER BY` on `DateTimeOffset`, so `EfFormSubmissionStore` orders newest
  first in memory after materialising. Keep provider-specific ordering out of the query.
- A proof answer is one object with a `kind` of `upload` or `link`, and `proofModes` on the field limits
  the accepted kinds. The domain checks the shape; only `FormService` can check that an upload belongs
  to the submitter, so that check lives in `CheckUploadOwnershipAsync`. Dropping it lets a client cite
  another user's file id.
- Uploads are written by `LocalFormFileStorage` under `Forms:UploadDirectory` with a server-generated
  name, and it throws on any stored name containing a separator or `..`. Never pass a client file name
  to it. The bytes must stay outside `wwwroot`.
- The API registers `AddControllersWithViews()`, not `AddControllers()`, so Razor views compile into
  the assembly. `FormsViewController` renders `Views/FormsView/*.cshtml`: MVC resolves views from the
  controller name, so the folder must match it. A mismatch surfaces as a 500 "view was not found",
  not a 404.
- Razor reads `@section` as a directive, so a loop variable named `section` fails the build with
  `RZ2005`. Name it something else, e.g. `formSection`.
- The form pages render published templates only. `GET /forms` and `GET /forms/{id}` are
  `[AllowAnonymous]`; submitting needs the `PmsCookie` scheme, because a browser navigation cannot send
  the bearer token the API requires. Do not add drafts or other users' data to the anonymous pages.
- `PmsCookie` is registered next to bearer authentication but is never the default challenge scheme.
  `DefaultChallengeScheme` stays `JwtBearer`, so an unauthenticated API call answers 401 instead of
  redirecting to `/forms/sign-in`. A `PmsSmart` policy scheme is the default *authenticate* scheme and
  forwards to bearer when an `Authorization` header is present, the cookie otherwise; that is what
  populates `HttpContext.User` for a browser page.
- `[AllowAnonymous]` anywhere in the chain wins over `[Authorize]`, including on a single action. It is
  therefore per-action on `FormsViewController`, never on the class, or the submit action would be
  reachable anonymously.
- `POST /forms/{id}` and `POST /forms/sign-out` carry `[ValidateAntiForgeryToken]`. A page that posts
  must render `@Html.AntiForgeryToken()`, and a client must send the antiforgery cookie back with the
  token or the request fails with 400 "could not be decrypted". A page with two forms (the layout's
  sign-out form and the page's own) renders two tokens; take the one inside the form being posted.
- `Auth:MagicLinkBaseUrl` is the React route in `appsettings.json` and the skeleton complete endpoint in
  `appsettings.Development.json`, so the emailed link lands on the browser flow without the React app.
  Change it back when the frontend takes over sign-in.
- MVC rejects `[property: Required]` on record positional parameters with
  "validation metadata defined on property ... will be ignored". Put validation attributes directly on
  the parameter (`[Required] string Email`) or the request returns 500.
- `IConfiguration.GetConnectionString` returns `""` when the key exists but is empty, so a
  `?? fallback` never fires and EF is handed an empty string — the symptom is
  `Opening connection to database '' on server ''`. Always test with `string.IsNullOrWhiteSpace`.
- `/health/ready` includes a database check, so it fails without SQL Server. Use `/health/live` in
  tests and smoke checks that must not depend on infrastructure.
- Scalar and the OpenAPI document are mapped only in Development. `GET /` redirects to `/scalar/v1`
  there; in other environments `/` is a 404.
- Operation summaries in the OpenAPI document come from XML doc comments, so `PMS.Api.csproj` sets
  `GenerateDocumentationFile` and suppresses `CS1591`/`CS1573`. A new endpoint without a `///` summary
  fails `OpenApiTests` rather than rendering an untitled entry in Scalar. Tag names come from `[Tags]`
  on the controller and must match a description in `PmsDocumentTransformer`.
- `dotnet run` leaves a child `PMS.Api.exe` behind when the task is stopped. If a rebuild fails with
  `MSB3027` / file locked by `PMS.Api`, kill it: `taskkill /T /F /PID <pid>`.

## Do not

- Commit secrets, connection strings, API keys or tokens. `appsettings.json` keeps them empty.
- Add a package without a central version entry.
- Bypass server-side validation because the client already validates.
- Mark a task `DONE` in `Docs/` without the acceptance criteria and tests passing.
- Accept an external contribution. The repository is source-available under `LICENSE`, which forbids
  modification and redistribution, and `CONTRIBUTING.md` says pull requests are closed without review.
  Do not merge a fork, apply a patch from an issue, or add a contributor's code.
