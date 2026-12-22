---
name: new-feature
description: Build a new Takamura feature or action (e.g. Bills/Create) as a vertical slice in Application and API, in ub-mode. Use when adding an endpoint, an action to an existing feature, or a new business area (budgets, categories, bills, assignments, pool entries, balances...). Prefer this over generic API-design or implementation skills (e.g. agent-skills:api-and-interface-design) in Takamura.
---

# New feature or action

Where code goes and how it is named is defined in `docs/ARCHITECTURE.md`. Read it first; this skill only gives the order of work.

## 1. Pin down what to build

- Find the use case (`UC-NNN`) or requirement (`NFR-...`) in `docs/offline/` that asks for it. If none exists, stop and ask the user: nothing is built without one.
- From it, write down the feature, the action, the input, the output, the rules and each error with its status code.
- Ask the user about anything the use case leaves open. Do not fill gaps silently.

## 2. Load ub-mode

Load the `ub-mode` skill and follow it for everything below.

## 3. Shape the data

- If the feature is new, create its directory and its module (`Add<Feature>()`), and add the call to `Program.cs`.
- If the action needs a new entity, column or relationship, model it so illegal states cannot be written, then generate the migration with `dotnet ef migrations add` (never edit it by hand, never apply it to Azure).

## 4. Build the action, test first

For each rule in step 1, one at a time:

1. Write a test in `Takamura.Application.Tests` that calls `Handle` the way the API will, and see it fail for the expected reason.
2. Make the smallest change in the action's service that passes it.

Then refactor with the tests green. Move code to the feature root only when a second action needs it.

## 5. Expose it over HTTP

- Add the endpoint and, if needed, the request in API under the same feature and action folders.
- Call its `Map` from `Map<Feature>()`.
- Declare every response type and the OpenAPI metadata.
- No business rule goes in the endpoint.

## 6. Verify

- `dotnet build src/Takamura.sln` with no new warnings.
- `dotnet test`: all tests green.
- If behaviour changed, smoke-test the endpoint against the local SQL Server container, never Azure.

## 7. Report

List the use case covered, the routes added, the files touched, the tests written and the ub-mode log.
