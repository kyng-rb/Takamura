# Takamura

Personal finance manager focused on **budgeting**. Category names in Spanish (e.g. "Hipoteca", "Gasolina", "Ahorro").

Product vision: `README.md` (zero-based budgeting with rollover and sinking funds). Read it before changing how budgets, balances or allocations behave.

**Scope vs. code today:** the README now includes multiple users with shared budgets and one currency per budget with hand-entered exchange rates. **None of that is built yet**: the implementation starts from scratch on `NekotaCamp`. Use cases, requirements and decisions for it live in `docs/offline/` (local-only, gitignored; start with `docs/offline/requirements/feature-catalog.md`). Every new entity, column or endpoint must trace to a use case (`UC-NNN`) or requirement (`NFR-...`) there.

## Architecture

Vertical slice architecture: one directory per feature (`Features/Bills/`), one subdirectory per action (`Create/`, `Retrieve/`...). All logic and infrastructure live in `Takamura.Application`; `Takamura.API` is presentation only. **The full layout, naming and rules are in [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)**; read it before adding or moving code.

The branch `NekotaCamp` starts the implementation over: `src/Takamura.sln` is empty and projects are added as they are built.

Stack: .NET 11 (the latest stable release), C# with `Nullable` + `ImplicitUsings`, EF Core 11 SqlServer, FluentResults. Tests: xUnit and Testcontainers (SQL Server in Docker). Web client: React 19, TypeScript, Vite, Mantine, TanStack Query and Router, Vitest.

**Local first (DEC-014):** everything runs locally (SQL Server in Docker) until the whole application works; Azure comes after, on free tiers that sleep when idle (DEC-027, with the setup steps). One free app, `takamura-nekota-api`, serves the API and the web client. Pushing a `release-*` tag runs `.github/workflows/deploy.yml`, which never touches the database: pending migrations go first with `scripts/migrate.sh`. Never push a tag without the user asking.

## Commands

```bash
dotnet build src/Takamura.sln                         # every project in the solution
dotnet test src/Takamura.sln                          # every test project
dotnet run --project src/Takamura.API --launch-profile http   # http://localhost:5240  (docs: /scalar/v1, spec: /openapi/v1.json, health: /health)
(cd src/Takamura.Web && npm run dev)                   # web client on http://localhost:5173, forwards /api to :5240
(cd src/Takamura.Web && npm run check)                 # web client: types, lint, tests and build
scripts/quality.sh                                    # the three quality gates below (or: crap | dry | mutate)
```

EF Core migrations (design-time factory reads the env var `TakamuraConnectionString`):

```bash
set -a; . ./.env; set +a                                     # loads TakamuraConnectionString for the local database
dotnet ef migrations add <Name> --project src/Takamura.Application --output-dir Infrastructure/Database/Migrations
dotnet ef database update --project src/Takamura.Application   # local database only
scripts/migrate.sh                                           # Azure's takamura-nekota; only with the user's approval, before the release that needs it
```

Local token (UC-001, DEC-003): the API reads tokens like Entra's, and locally `dotnet user-jwts` signs them. `src/Takamura.API/appsettings.Development.json` (gitignored) needs `Auth:SubjectClaim` = `sub` and an email in `Auth:AllowedEmails`; `user-jwts create` writes the issuer and audiences there and keeps the key in user secrets:

```bash
dotnet user-jwts create --project src/Takamura.API --name <subject> --scope access_as_user --claim email=<allowed email> --output token
```

"Verify" means: the solution builds with no new warnings, `npm run check` passes when the web client changed, every test passes (integration tests start their own SQL Server with Testcontainers, so Docker must be running), and, when behaviour changed, a smoke test against the local database below.

Web client (`src/Takamura.Web`, DEC-024; layout and rules in `docs/ARCHITECTURE.md`): run `npm ci` once. After changing an endpoint, run `npm run api:types` with the API running. `npm run token -- <subject> <allowed email>` signs a local token into `.env.local` (gitignored) so `npm run dev` starts signed in; `TAKAMURA_API=<url>` in the same file points it at another API.

### Quality gates (ub-mode in .NET)

`ub-mode`'s own tools (`crapper`, `dryer`, `mutator`) don't support C#. Use these equivalents (local tools in `dotnet-tools.json`; jscpd runs with `npx`, so Node is needed). `scripts/quality.sh` runs all three and fails when a gate fails; CI (`.github/workflows/ci.yml`) runs it on every push to NekotaCamp, mutating only what the push changed (`scripts/quality.sh mutate <commit>`). Reports go to `artifacts/quality/` (gitignored):

| ub-mode | .NET equivalent | Gate |
|---|---|---|
| Crapper (CRAP score) | coverlet (coverage, `src/coverlet.runsettings`) + ReportGenerator (merge) + `scripts/crap.py` | every method CRAP < 10 |
| Dryer (duplication) | jscpd (`.jscpd.json`) | no clones reported (C#, min 50 tokens) |
| Mutator (mutation testing) | Stryker.NET (`stryker-config.json`) | no surviving mutants left unexplained; break below 80% |

### Local database (Docker)

SQL Server runs in Docker for development and smoke tests; nothing touches Azure:

```bash
colima start --vm-type vz --vz-rosetta              # Apple Silicon: SQL Server is x86-only and needs Rosetta
docker start takamura-sql-pruebas                   # test database: mssql/server:2022-latest on port 1434, volume takamura-pruebas-data
docker start takamura-azurite                       # bill images (DEC-026): Blob Storage emulator on port 10000, volume takamura-azurite-data
docker start takamura-sql                           # previous container, port 1433
set -a; . ./.env; set +a                            # .env (gitignored): local SA password and connection-string env vars
```

- **`TakamuraPruebas`** (container `takamura-sql-pruebas`, port 1434) is the local test database: the API and `dotnet ef` use it (`.env` points `TakamuraConnectionString` and `ConnectionStrings__TakamuraConnectionString` at it). Its data lives in the named volume `takamura-pruebas-data` and survives restarts and removing the container; it is seeded with test budgets and is where records created through the API are kept. Never delete the volume without the user asking. `artifacts/seed/seed.py` (local only, gitignored: it carries the owner's real 2026 bills) recreates the three seeded budgets through the API on an empty database and skips any that exist.
- **`TakamuraNekotaCamp`** (container `takamura-sql`, port 1433) was NekotaCamp's first local database, used for smoke tests until 2026-12-22. `.env` keeps its string as `TakamuraNekotaCampConnectionString`.
- **`Takamura`** in `takamura-sql` is the previous version's database with mock data. Don't use it and don't change it.
- **`takamura-azurite`** holds the files of the bill images of `TakamuraPruebas` (`.env` points `ConnectionStrings__TakamuraImages` at it). Never delete its volume without the user asking, and never point another database at it: the daily cleanup would delete these files. To create it: `docker run -d --name takamura-azurite -p 127.0.0.1:10000:10000 -v takamura-azurite-data:/data mcr.microsoft.com/azure-storage/azurite:latest azurite-blob --blobHost 0.0.0.0 --location /data`.
- Tests never use these containers: Testcontainers starts a throwaway SQL Server and Azurite per test run.

## Config & secrets

- API connection string keys: `ConnectionStrings:TakamuraConnectionString` and `ConnectionStrings:TakamuraImages` (Blob Storage). Locally in `src/Takamura.API/appsettings.Development.json` (gitignored). Never print, copy, or commit it.
- **Databases (DEC-011, DEC-014):** NekotaCamp starts on a **new, empty database** with no data migrated; the first budget month is January 2027. Locally it is `TakamuraPruebas`; in Azure, `takamura-nekota`. The **previous Azure database must never be touched**. `appsettings.Development.json` holds no connection string any more: the API takes it from `.env`, so load `.env` before `dotnet run`.
- The `develop` branch still has the previous version's deploy workflow. Don't push to `develop`/`master` without the user asking.

## Working agreements for Claude

- Follow `docs/ARCHITECTURE.md` exactly; a user-facing feature goes in Application and API.
- After changes, build the solution and run the tests. If `dotnet` isn't available, say so instead of claiming it compiles.
- Don't edit files under `Migrations/` by hand; generate them with `dotnet ef`. Never run `database update` against Azure without explicit approval; the local container is fine.
- Keep commits small, imperative, English ("Added X" is the existing style).
- Project skills (`.claude/skills/`) win over generic plugin skills that cover the same ground: `new-feature` over `agent-skills:api-and-interface-design` / `incremental-implementation`. Use the `agent-skills:*` ones as complements: `deprecation-and-migration` to plan expand/contract before a destructive schema change, `spec-driven-development` / `planning-and-task-breakdown` for the work in `docs/offline/`, and the `code-reviewer` agent as an optional second opinion on a review.
- Always implement changes in `ub-mode`: load the global `ub-mode` skill before writing or changing code (features, fixes, refactors), even when the user doesn't mention it, and say so at the start. It applies on top of the project skills, which still define where code goes.
- With `ub-mode` active, its "push to the main line at the end" means push the current working branch only. Never push to `develop` or `master` as part of ub-mode; merging there still needs the user's explicit request.
