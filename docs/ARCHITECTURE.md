# Architecture

Takamura uses **vertical slice architecture**: code is grouped by feature, not by technical layer. One directory holds everything about one feature, and inside it each action has its own subdirectory.

Every change is built in `ub-mode` (test first, smallest change, then refactor). See `CLAUDE.md`.

## Projects

```
src/
  Takamura.sln
  Takamura.Application/          # All logic and infrastructure: features, entities, EF Core, database
  Takamura.API/                  # Presentation only: HTTP endpoints over Application
  Takamura.Web/                  # The web client: React and TypeScript, not part of the solution
  Takamura.Application.Tests/    # Tests of the actions, mirroring Application's folders
  Takamura.API.Tests/            # Tests through HTTP: the real API in memory over a Testcontainers SQL Server
  Directory.Build.props          # Settings every project shares: net11.0, nullable, warnings as errors, analyzers
```

- **Application** owns the business rules, the entities, the `DbContext`, migrations and every other piece of infrastructure.
- **API** references Application. It binds requests, applies authorization, calls the action and maps the result to HTTP. It holds no business rules and never touches the `DbContext`.
- **Web** is a separate npm project that only talks to the API over HTTP. It holds no business rules: the API validates and computes, and the client shows its answers, errors and warnings. See [Web client](#web-client).

## Features

A feature is one business area, named as a plural noun: `Bills`, `Budgets`, `Categories`. Each one exists in Application and has a matching folder in API.

```
Takamura.Application/
  Features/
    Bills/
      Bill.cs                    # entity
      BillConfiguration.cs       # EF Core configuration for Bill
      BillsModule.cs             # AddBills(IServiceCollection): registers everything Bills needs
      Create/
        CreateBillService.cs
      Retrieve/
        RetrieveBillsService.cs
      Update/
      Delete/
  Infrastructure/
    Database/                    # DbContext, conventions, converters, design-time factory, migrations
    InfrastructureModule.cs      # AddInfrastructure(IServiceCollection, IConfiguration)
  Common/                        # Building blocks with no business meaning: EntityBase, error types, Result helpers

Takamura.API/
  Program.cs
  Features/
    Bills/
      BillsEndpoints.cs          # MapBills(IEndpointRouteBuilder): the route group + every action's Map
      Create/
        CreateBillEndpoint.cs
        CreateBillRequest.cs
      Retrieve/
        RetrieveBillsEndpoint.cs
  Common/                        # ResultExtensions.ToHttp: Result → HTTP status and problem details

Takamura.Application.Tests/
  Features/
    Bills/
      Create/
        CreateBillServiceTests.cs
```

### The feature root

The root of a feature directory holds only:

- **Classes shared by its actions**: the entity, its EF configuration, and enums, value objects or helpers that two or more of its actions use.
- **The module**: one static class with one extension method that registers everything the feature needs (`services.AddBills()`). Nothing outside the module registers the feature's services.

Code used by a single action lives in that action's directory. Code moves up to the root only when a second action needs it.

### Actions

Each subdirectory is one action, named with an English verb: `Create`, `Retrieve`, `Update`, `Delete`. Use the use case's own verb when it names one (`Assign`, `Copy`, `Close`).

In Application, an action is one file, `<Verb><Thing>Service.cs`, that holds:

- `record <Verb><Thing>Input`: what the caller sends.
- `record <Verb><Thing>Output`, when it returns data.
- `class <Verb><Thing>Service`: a single `Handle(input, cancellationToken)` that returns `Result` or `Result<TOutput>`.

Rules:

- An action is self-contained. It never calls another action's service, in its own feature or in another.
- Validate at the top of `Handle`: input first, database checks after. Messages have no trailing period: `X is required`, `X must be ...`, `X does not exist`.
- Errors are typed so the API can map them to status codes (NFR-API-02): validation → 400, forbidden → 403, not found → 404, stale version → 412, missing version → 428.
- Reads use `AsNoTracking()` and project with `Select`. Writes that touch several rows are atomic (NFR-DATA-04).

In API, an action is `<Verb><Thing>Endpoint.cs`, a static class with `Map(RouteGroupBuilder group)`, plus `<Verb><Thing>Request.cs` when the body or route needs mapping to the input. The endpoint maps the service's `Result` to HTTP and declares every response type and its OpenAPI metadata (NFR-API-04): `WithName`, `WithSummary`, the feature's `WithTags`, and `Produces` for each status.

Versions travel as text: an output that carries its row's version implements `IVersioned` (`RowVersion`, the `rowversion` as a number in a string, from `RowVersions.Format`). `ToVersioned()` answers 200 with that version as the `ETag`; `ToCreated(location)` answers 201 with the `ETag` and the `Location` of the record's GET (NFR-API-03, C10). A change reads the version from `[FromHeader(Name = EndpointConventions.IfMatch)]`; `ProducesChangeProblems()` and `ProducesBudgetProblems()` declare the problem responses those endpoints share.

Routes have at most three `/` (DEC-019). A feature maps two route groups: `api/budgets/{id}/<plural>` for listing and creating, and `api/<plural>/{recordId}` for reading, changing and deleting one record (`api/budgets/{id}/bills` and `api/bills/{billId}`). An action on a record is one word after its id (`api/months/{monthBudgetId}/close`). Years, months and other values that are not ids go in the body or the query.

## Across features

- An action may **read** another feature's entities through the `DbContext`. Bills can check that a budget exists.
- An action never calls another feature's actions.
- Logic that several features need belongs to the feature that owns the concept, not to `Common`. `BalanceCalculator` lives in `Balances`, is registered by `AddBalances()`, and is injected where it is needed (NFR-MAINT-01).
- `Common` holds only building blocks with no business meaning. If a class needs a business word to describe it, it belongs to a feature.
- `BudgetAccess` (in `Budgets`) is the one place for C1 and the roles of catalog §2: `CanRead` (members; 404 for anyone else), `CanWrite` (Owner and Editor; 400 `Budget is archived`, C12) and `CanManage` (Owner; 403 `Only the owner can do this`) and `CanManageActive` (Owner, in a budget that isn't archived: inviting, changing a role, transferring). A record addressed by its own id (`api/categories/{categoryId}`) is first found through the filtered `DbSet` (404 `Category does not exist`), then checked against its budget.
  `BudgetAccess.Read` runs a filtered list: every input error first (C8), then `CanRead`, then the read; its overload for one month (`?year&month`, read with `Calendar.Month`) takes the parsed month. `BudgetAccess.WriteRow` changes one money row addressed by its id (`IBudgetRow`): it checks `CanWrite`, takes the budget's write lock, loads the row, checks `If-Match` (C10), runs the change and commits only when it succeeds. A row that reaches its budget through another row (a subcategory through its category) passes a query that answers its budget. A money row on one envelope (`Allocation`, `SinkingFundTarget`) derives from `EnvelopeRow` (budget and subcategory). `BudgetAccess.ManageBudget` does the same for the budget itself, by its owner, also while it is archived (C12).
- Money writes that can break an invariant (pool never negative, C14; month budget and allocations) run inside `db.BeginBudgetWrite(budgetId)`: a transaction holding an exclusive `sp_getapplock` per budget, so two writers to one budget are serialized and a check always reads committed numbers.
- Balances are never stored: `BalanceCalculator` builds `PoolLedger` and `EnvelopeLedger` (pure, immutable) from the rows on every read (catalog §4.2, §4.3). Bills keep only original amounts; `RateTable` (in `ExchangeRates`, loaded by `ExchangeRateResolver.Table(db)`, the one lookup every conversion uses) converts them on read with the latest rate on or before their date (C4, DEC-022), and a bill without a rate counts 0. A rate is universal (DEC-017): `ExchangeRate` has no budget and no `Membership` filter, admins (`Auth:AdminEmails`) write it, and its history shows in every budget. Sinking funds follow the same idea: `FundProgress` applies catalog §4.5 to a cycle and an envelope month, pure; each cycle is its own row (one active per envelope, a filtered unique index), and closing a cycle saves it before adding the next one so the index never sees two.
- Sharing (UC-003 to UC-005): an invitation keeps only the SHA-256 of its token; whoever holds the token answers it, so `InvitationAnswers` finds it by hash ignoring `Membership` (the caller isn't a member yet) and answers every token that can't be used with 404. A person with no account may call only the routes marked `TakesInvitation` (`AuthenticateUserFilter` holds them as a `Newcomer`); accepting creates the account through `UserAccounts`, which UC-001 uses too. Member actions (`MemberRows`) find a member through a budget the caller sees, then lock the budget; a transfer writes the old owner as Editor before the new Owner, so the one-owner index never sees two.
- Background work: `PeriodicWorker` (in API `Common`) runs something on start and every so often; one failed run is logged and the next tries again. The deployed API sleeps when nobody uses it (DEC-027), so every start is a wake-up: `StartupHealthCheck` logs its health and the workers catch up. `ScheduledBillsWorker` (UC-030) only calls `ScheduledBillRunner` (in `ScheduledBills`) on start and every 12 hours; `ScheduledBills:Enabled` = false turns it off, and the API tests do (they start it themselves in one test). The runner finds due schedules ignoring `Membership` (nobody is signed in), then runs each one in its own DI scope, signed in as its author through `CurrentUser.SignIn`, under the budget's write lock: the bills it records are the author's (C7) and audited as theirs, and one schedule never stops another. A unique `(ScheduledBillId, Date)` index on `Bill` makes a second run or a second instance harmless. A bill and a scheduled bill hold the same lines (`BillLineBase`), and both check their content through `BillDrafts.Content`.
- Files (UC-045, DEC-026): a bill's images are rows (`BillImage`) whose files live in `BillImageStore`, a private Blob Storage container (Azurite locally). The file is stored before its row, so a failure leaves at most a file without a row. Removing an image or its bill keeps the file; `CleanBillImagesService`, run daily by `BillImagesWorker` (`BillImages:Enabled` = false turns it off), deletes files with no row after a day and those deleted more than 30 days ago. It trusts the database it reads: **each database needs its own storage**, or one would delete the other's files. The API serves the bytes itself, so the bill's own access rules apply.
- Reports reuse each other's computations through a public method that skips the access check (`RetrieveProgressService.Report` for UC-038), called only after the caller checked access.
- Lists that keep a position (categories, subcategories) renumber their siblings 1..n on every reorder, move or delete through `SortOrders` (UC-011 A6).
- Building blocks in `Common`: `Text.Required` (trimmed, required, at most 100 characters, C8 messages); `db.TrySaveUnique()` saves and answers false when a unique index rejects the row, so the index is the one place that decides a duplicate; `Money` (format `$1,150.00`, rounding away from zero, amount checks), `YearMonth`, `Calendar` (GMT-6 today, past dates, C5), `Filters` (paging, date ranges, `WhereIf` for optional filters), `EnumNames` (an enum by its name, C8 message listing the names) and `RowVersions` (`If-Match`: missing 428, stale 412).

## Registration

`Program.cs` lists every feature explicitly, so it shows the whole application in one place:

```csharp
builder.Services
    .AddInfrastructure(builder.Configuration)
    .AddBills()
    .AddBudgets();

var api = app.MapGroup("api")
    .RequireAuthorization()
    .AddEndpointFilter(new AuthenticateUserFilter(...));
api.MapBills();
api.MapBudgets();
```

There are two calls per feature because ASP.NET Core registers services before the app is built and maps routes after. There is no discovery by reflection.

Every feature maps under the `api` group (`Map<Feature>(this IEndpointRouteBuilder api)`). The group needs a valid bearer token with the scope `access_as_user` (NFR-SEC-01; the same policy is the fallback for anything outside it) and runs `AuthenticateUserFilter`, which signs the caller in (UC-001) before any endpoint runs. Services read the caller through `ICurrentUser`. Only `health`, the files of the web client, and the OpenAPI document and Scalar in Development and Testing, allow anonymous callers. A rejected token gets 401 without saying why.

Any environment other than Development and Testing is **deployed**: the API starts only with the authority of one Entra tenant and no local signing key, takes only RS256 tokens with the `scp` claim (DEC-003), and answers only over https (`WebProtection`, NFR-SEC-08). Everywhere, a user may send 300 requests a minute (NFR-SEC-07).

## Database

- A new, empty SQL Server database whose schema comes only from this repo's migrations. No data is migrated from the previous version (DEC-011).
- One `DbContext` in `Infrastructure/Database`. It applies every `IEntityTypeConfiguration` in the assembly, so a feature's configuration lives next to its entity.
- Entities inherit `EntityBase` from `Common` and are created through static factories. The `DbContext` fills `EntityBase` on save (status, timestamps, author from `CurrentUser`); nothing else writes it.
- Conventions are set once in the `DbContext`: money as `decimal` (NFR-DATA-01), user text as `nvarchar(100)` (NFR-DATA-06), enums as `varchar(20)` strings, `DateTime` as UTC `datetime2` (NFR-DATA-09), `RowVersion` as `rowversion`.
- Two named query filters live in the `DbContext` (NFR-SEC-03): `SoftDelete` on every entity, and `Membership` on every budget-owned entity, which shows only rows of budgets the caller is a member of (C1). Unique indexes ignore deleted rows with `TakamuraDbContext.NotDeletedSql`. Ignoring a filter is the exception: authentication ignores `SoftDelete` to find disabled users, answering an invitation ignores `Membership`, the scheduled-bill run ignores `Membership` (UC-030), and history and members read former accounts. `IgnoreQueryFilters` applies to the whole query, not only to the `DbSet` it follows: a query that joins other entities writes their `Status` check out (`MemberRows.Read`), or reads the ignored set in a query of its own (`RetrieveHistoryService`). `BudgetMember` is the membership itself and has no `Membership` filter: read it only scoped to a budget the caller sees (through `budget.Members`, after a `BudgetAccess` check, or joined to `db.Budgets`), never from `db.BudgetMembers` on its own. A test checks that `Budget` and every entity with a `BudgetId` declare the filter.
- Soft delete (C6): an action calls `db.Remove(entity)`; on save the `DbContext` turns it into `Status = Deleted` with who and when, so no row is ever removed.
- Audit trail (UC-041, NFR-DATA-10): on every save the `DbContext` asks `AuditTrail` (in `History`) for what is about to change, saves, then adds one `AuditEntry` per changed row and saves again, in the caller's transaction or one it opens. An update keeps `{ field: [old, new] }`, a create or delete the whole row; bookkeeping columns and binary values (token hashes) are left out. A bill's (or scheduled bill's) entry carries its lines before and after, and a change to its lines alone counts as a change to it. Users and lines have no entries of their own. `AuditEntry` is append-only: not an `EntityBase` (no soft delete, no version); it has the `Membership` filter like every budget row, and entries for every budget (`BudgetId` null) pass it. `ExecuteUpdate`/`ExecuteDelete` bypass both the bookkeeping and the audit, so actions don't use them.
- Opening a connection waits about 90 seconds for a database that is waking up (`InfrastructureModule`, DEC-027). Don't add EF's `EnableRetryOnFailure`: it rejects the transactions of `BeginBudgetWrite`.
- Migrations are generated with `dotnet ef`, never edited by hand. Their folder's `.editorconfig` marks them as generated code, so analyzers skip them.

## Tests

`Takamura.Application.Tests` mirrors the folders of Application. Each action gets its tests before its code (`ub-mode`). Tests call `Handle` the way the API does and check what a user would see. Integration tests start their own SQL Server with Testcontainers, never Azure and never the local development database (NFR-TEST-02): `SqlServerFixture` starts one per test project and applies the migrations, and `AzuriteFixture` starts a Blob Storage the same way. Tests don't clean up; each creates its own users (`TestUsers`, `TestBudgets` arrange data), so their data never meets. The fixture and these helpers live in `Takamura.Application.Tests` and are linked into `Takamura.API.Tests`. `Takamura.API.Tests` checks what only HTTP shows (status codes, problem details, routes, ETag, `If-Match`) and holds the end-to-end scenarios in `Scenarios/` through `TakamuraApi`, the real API in memory, with `TestTokens` signed by a key only the test run knows. Test names read as sentences with underscores. Quality gates (CRAP, duplication, mutation) are listed in `CLAUDE.md` and run with `scripts/quality.sh` (NFR-TEST-06).

## Adding to the architecture

Every new feature, entity, column or endpoint traces to a use case (`UC-NNN`) or requirement (`NFR-...`) in `docs/offline/`. Change this file when the architecture changes, in the same commit.

## Web client

```
Takamura.Web/
  scripts/                       # dev-token.mjs (local sign-in), api-types.mjs (types from the OpenAPI document)
  src/
    api/                         # schema.ts (generated, never edited), client.ts, queries.ts (every read, and useWrite)
    app/                         # router, shell, and what every screen of a budget shares (useBudget)
    auth/                        # who is signed in: entra.ts once deployed, a token of our own locally (session.ts)
    features/<feature>/          # one directory per area, like the API: its pages, forms and tests
    lib/                         # money and months, pure
    theme/                       # color profiles and their contrast test
    ui/                          # pieces more than one feature uses
    test/                        # mounts the whole app against a fake API
```

- **Types** come from the API: after changing an endpoint, run `npm run api:types`. Nothing is typed by hand twice.
- **Writes** go through `useWrite`, which refreshes every read (balances depend on everything) and shows the API's warnings. A change sends the `rowVersion` it was made from with `ifMatch`.
- **The address** holds what a person would share or reload: the budget, the month, the filters of the bills.
- **Colors** are only the CSS variables of `theme/palettes.ts`. A new profile is one more entry there, and its test demands WCAG AA contrast.
- **Icons**: the API keeps a key (`shopping-cart`); `ui/icons.ts` lists the ones the app can draw, and draws a neutral one for any other.
- **Tests** render the app at an address and check what a person sees and what is sent, not components on their own.
- The browser only talks to its own origin, so CORS stays closed. Locally Vite forwards `/api`; deployed, the API serves the built client (`WebClient`): the deploy copies `dist` into the API's `wwwroot`, which is never committed. Its Content Security Policy allows only our own files and the sign-in's address.
- **Sign-in** is Entra when the build names a tenant (`.env.production`) and a local token otherwise. Every request asks for the token, so it is renewed without anyone noticing; a 401 goes back to the sign-in screen.
