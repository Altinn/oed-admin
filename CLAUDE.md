# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this is

Internal admin application for **Digitalt Dødsbo** (Norwegian digital estate settlement). An ASP.NET Core 11 minimal-API backend (`oed-admin.Server`) serving a React 19 + Vite SPA (`oed-admin.client`). Staff use it to look up estates, inspect Altinn instances/events, manage the task queue, and grant/revoke superadmin role assignments.

The app is a **read-mostly window onto other systems' data**. It attaches to the existing `oed` and `oedauthz` PostgreSQL databases owned by other services, and calls Altinn/OED HTTP APIs. There are no EF Core migrations here — never add one; schema changes belong in the owning repository.

## Commands

Run from repo root unless noted.

```powershell
dotnet build                                    # server + QaTests only — does NOT build the SPA
dotnet run --project oed-admin.Server           # default 'http' profile: http://localhost:5199
dotnet run --project oed-admin.Server -lp https # https://localhost:7156
```

Either profile auto-launches Vite via SpaProxy; develop against the Vite URL, not the backend URL.

Client-only (from `oed-admin.client/`):

```powershell
npm ci             # install from the lockfile
npm run dev        # Vite on https://localhost:60475, proxies ^/api to the backend
npm run build      # tsc -b && vite build
npm run lint       # eslint .
npm test           # vitest run (jsdom + Testing Library); CI runs it before publish
```

The client needs `VITE_CLIENT_ID` (Entra ID app registration) and `VITE_ENVIRONMENT` at build/dev time; CI supplies both at `dotnet publish`.

**Nothing type-checks the SPA during normal development.** The esproj sets `ShouldRunBuildScript=false`, so `dotnet build` (and Visual Studio's Build) never runs `npm run build`; Vite's dev server transpiles TypeScript with esbuild, which strips types without checking them. `tsc` runs only via `npm run build` or `dotnet publish` — the latter *does* invoke `npm run build`, even with `--no-build`. A stale `node_modules` can therefore diverge from `package-lock.json` for a long time without any local symptom, then surface as a type error at publish. Run `npm ci` before trusting a `tsc` failure.

### Tests

`oed-admin.Server.Tests` is the xUnit project. It runs against a real Postgres through Testcontainers, so **it needs Docker**. Its schema comes from `OedDbContext` via `EnsureCreated` (never a migration). Plain `dotnet test` runs it, in CI/CD too.

```powershell
dotnet test oed-admin.Server.Tests
```

`QaTests` is a single opt-in SonarQube quality-gate runner, skipped unless `QATESTS=1`:

```powershell
$env:QATESTS = "1"; dotnet test ./QaTests/QaTests.csproj
```

It runs nightly via `.github/workflows/qa.yml` and needs `AZURE_STORAGE_SAS_TOKEN`. Its `CoverageOptions` collects coverage from `oed-admin.Server.Tests`.

## Architecture

### Vertical slice features

Every endpoint lives in `oed-admin.Server/Features/<Area>/<Operation>/` as a static `Endpoint` class plus `Request`/`Response` records in the same folder. Endpoints take dependencies via `[FromServices]` — there is no service/repository layer, and handlers query `OedDbContext`/`AuthzDbContext` directly with `.AsNoTracking()`.

All routes are wired centrally in `Features/Endpoints.cs` (`MapFeatureEndpoints`), which is also where authorization is applied per group. **A new feature folder does nothing until it is registered there.**

`Request` records expose a hand-rolled `IsValid()` that the endpoint calls first, returning `TypedResults.BadRequest()`. There is no FluentValidation or model-binding validation. Entity→DTO projection uses `Infrastructure/Mapping/PoorMansMapper` (reflection, name-matched properties).

### Authorization

Two policies, both defined in `Infrastructure/Authz`: `AtLeastReadRole` (roles `Read` or `Admin`) and `RequireAdminRole` (`Admin` only). Almost everything is admin-only; `Read` users get just estate `minimalsearch` and district courts, and the SPA routes them to a restricted UI (`RestrictedHome`). Roles come from Entra ID app roles in the JWT.

Auth is Entra ID JWT bearer end to end: MSAL in the browser (`src/msal.ts`), validated by `AddJwtBearer` on the server. The `EasyAuth` and `DevAuth` folders under `Infrastructure/` are vestigial — `AddAuth` does not wire them up.

`/api/qa` is deliberately unauthenticated (QA dashboard, read from a public-ish blob container).

### Audit logging

`AuditingLoggingMiddleware` wraps every request with an endpoint and writes an `AuditLogRecord` (user object id, name, roles, request body, response status, affected estate ids) to Azure Table Storage — or to `ILogger` in Development. For POST search endpoints it buffers the response body to extract estate ids, because they aren't in the route. This is a compliance requirement: personal data lookups must be traceable. Don't bypass it, and be careful adding endpoints that return estates without an `estateId` route value.

### Outbound clients

`Infrastructure/Altinn/ServiceCollectionExtensions.cs` registers four typed HTTP clients, each with its own Maskinporten scope: `IAltinnClient` (Platform), `IOedClient` (apps), `IOedAuthzClient`, `IOedEventsClient`. In Development against `http://localhost` the Altinn client swaps Maskinporten for `LocalTestTokenHandler`. Adding an outbound call generally means picking the right existing client rather than a new `HttpClient`.

### Reading OED_M

An estate's OED_M lives only in `oed.estate_model` (Altinn/oed#1907). Read it only through `IOedModelSource` (`Infrastructure/OedModel/`), which reads the row and nothing else: an estate with no row, or a row of another party, has no model (`OedModelMissing.NoRow`/`PartyMismatch`). Never read the Storage `oed` element: where one is left, it is a frozen copy from before the migration, and `GetInstanceData` refuses to serve it for an estate with a row. `EstateModel` is read-only (`OedDbContext.SaveChanges` throws on any change to it; `ExecuteUpdate`/raw SQL bypass that, so don't), and nothing here writes the `oed` element.

The migration's admin page, its `/api/maintenance/oedmodel` endpoints and the `IOedSystemAdminClient` phase, copy, orphan and run methods were removed with oed's endpoints in Altinn/oed#1907. `IOedSystemAdminClient` still serves the declaration-PDF migration.

### Data migration

The Storage → `estate` backfill (`InstanceToDbDataMigration`) was removed in Altinn/oed#1903: it was never registered, and the oed app's copier backfills missing `Estate` rows. `Infrastructure/DataMigration/Models/` remains because search and count read `OedInstanceData` from it.

### Client

React Router with role-gated route trees in `App.tsx`. Data fetching is TanStack Query; every call goes through `utils/msalUtils.ts#fetchWithMsal`, which silently acquires an access token and sets the bearer header — use it rather than bare `fetch`. Query key factories live in `src/queries/`. UI is Digdir Designsystemet (`@digdir/designsystemet-react`); user-facing text is Norwegian.

## Deployment

Push to `main` triggers `.github/workflows/CI-CD-admin-app.yml`: build → `dotnet test` → publish → Azure App Service (test), then production behind a manual approval gate. Dependencies are managed by Renovate against Altinn's shared config.

## Project tooling

Checked in under `.claude/`:

- **`/new-endpoint`** — scaffolds a vertical slice and registers it in `Features/Endpoints.cs` with an authorization policy. Bundles a template drawn from `Features/Estate/GetEstate/`.
- **`/setup-dev`** — local environment setup (dev certificates, the two databases, user secrets, `VITE_CLIENT_ID`). Its `scripts/check-prereqs.ps1` reports what is missing without changing anything.
- **`security-reviewer`** subagent — audits a diff for missing authorization policies, personal-data exposure through `PoorMansMapper`, and endpoints the audit middleware cannot extract an estate id from.
- **`sonar-preflight`** subagent — predicts SonarQube findings on a diff before the nightly gate does. Server C# only; the SPA is excluded from the scan.
- Two `PostToolUse` hooks in `.claude/hooks/`: eslint on edited client sources, and a reminder when a new `Features/**/Endpoint.cs` is not yet registered. Both need Git Bash and Node on `PATH`.

## Source control
- Write the commit subject as a plain imperative sentence, with no Conventional Commits type (`fix:`, `chore(deps):`). Start it with the oed issue the commit belongs to, written `Altinn/oed#<number>`, when it is obvious which issue that is: `Altinn/oed#1956 Store declaration PDFs in blob storage`. A commit made by squashing a branch carries the same tag.
- The issue is obvious when the branch name carries the number (`feature/1962-nuget-updates` gives `Altinn/oed#1962`), or when the user, the conversation or the PR names it. In every other case, ask which issue the commit belongs to, or whether there is one, before committing: a branch without a number (`main`), more than one candidate issue, or an issue guessed from the topic of the change.
