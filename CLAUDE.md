# Takamura

Personal finance manager focused on **budgeting**. Category names in Spanish (e.g. "Hipoteca", "Gasolina", "Ahorro").

Product vision: `README.md` (zero-based budgeting with rollover and sinking funds). Read it before changing how budgets, balances or allocations behave.

**Scope vs. code today:** the README now includes multiple users with shared budgets and one currency per budget with hand-entered exchange rates. **None of that is built yet**: the implementation starts from scratch on `NekotaCamp`. Use cases, requirements and decisions for it live in `docs/offline/` (local-only, gitignored; start with `docs/offline/requirements/feature-catalog.md`). Every new entity, column or endpoint must trace to a use case (`UC-NNN`) or requirement (`NFR-...`) there.

## Architecture

Vertical slice architecture: one directory per feature (`Features/Bills/`), one subdirectory per action (`Create/`, `Retrieve/`...). All logic and infrastructure live in `Takamura.Application`; `Takamura.API` is presentation only. **The full layout, naming and rules are in [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)**; read it before adding or moving code.

The branch `NekotaCamp` starts the implementation over: `src/Takamura.sln` is empty and projects are added as they are built.

Stack: .NET 9, C# with `Nullable` + `ImplicitUsings`, EF Core 9 SqlServer, FluentResults.

## Commands

```bash
dotnet build src/Takamura.sln                         # every project in the solution
dotnet test src/Takamura.sln                          # every test project
dotnet run --project src/Takamura.API --launch-profile http   # http://localhost:5240  (docs: /scalar/v1, spec: /openapi/v1.json)
```

EF Core migrations (design-time factory reads the env var `TakamuraConnectionString`):

```bash
export TakamuraConnectionString="..."   # never commit it
dotnet ef migrations add <Name> --project src/Takamura.Application
dotnet ef database update --project src/Takamura.Application   # ASK THE USER FIRST (unless it targets the local container below)
```

"Verify" means: the solution builds with no new warnings, every test passes, and, when behaviour changed, a smoke test against the local database below.

### Local database (Docker)

A local SQL Server 2022 container is used for smoke tests and migrations, so nothing touches Azure:

```bash
colima start --vm-type vz --vz-rosetta              # Apple Silicon: SQL Server is x86-only and needs Rosetta
docker start takamura-sql                           # created once with mcr.microsoft.com/mssql/server:2022-latest on port 1433
set -a; . ./.env; set +a                            # .env (gitignored) holds the local SA password and both connection-string env vars
dotnet ef database update --project src/Takamura.Application   # applies migrations to the LOCAL container only
```

Load `.env` before `dotnet run` so the API uses the container instead of Azure. The container still holds the previous version's schema and mock data: drop and recreate its database before the first NekotaCamp migration.

## Config & secrets

- API connection string key: `ConnectionStrings:TakamuraConnectionString`. Locally in `src/Takamura.API/appsettings.Development.json` (gitignored). Never print, copy, or commit it.
- **Databases (DEC-011):** NekotaCamp uses a **new, empty Azure SQL database**, a sibling of the previous one with the same specifications, created only by this repo's migrations. No data is migrated; the first budget month is January 2027. The **previous database must never be touched**, and the current `appsettings.Development.json` still points at it: replace that connection string once the new database exists. Treat any write against the new one (migrations, test data) as production.
- Deploys happen automatically on push to `develop`. Don't push to `develop`/`master` without the user asking.

## Working agreements for Claude

- Follow `docs/ARCHITECTURE.md` exactly; a user-facing feature goes in Application and API.
- After changes, build the solution and run the tests. If `dotnet` isn't available, say so instead of claiming it compiles.
- Don't edit files under `Migrations/` by hand; generate them with `dotnet ef`. Never run `database update` against Azure without explicit approval; the local container is fine.
- Keep commits small, imperative, English ("Added X" is the existing style).
- Project skills (`.claude/skills/`) win over generic plugin skills that cover the same ground: `new-feature` over `agent-skills:api-and-interface-design` / `incremental-implementation`. Use the `agent-skills:*` ones as complements: `deprecation-and-migration` to plan expand/contract before a destructive schema change, `spec-driven-development` / `planning-and-task-breakdown` for the work in `docs/offline/`, and the `code-reviewer` agent as an optional second opinion on a review.
- Always implement changes in `ub-mode`: load the global `ub-mode` skill before writing or changing code (features, fixes, refactors), even when the user doesn't mention it, and say so at the start. It applies on top of the project skills, which still define where code goes.
- With `ub-mode` active, its "push to the main line at the end" means push the current working branch only. Never push to `develop` (it deploys to Azure) or `master` as part of ub-mode; merging there still needs the user's explicit request.
