---
name: create-tests
description: Create the minimum tests needed for the current story using this repo's xUnit + FluentAssertions + hand-written fakes approach. Use after implementing a story.
---

# Create Tests (story scope)

Scope: only code added or changed by the current story. Do not backfill coverage elsewhere. Project: `SpocOrbit.Platform.Tests` (`Application/`, `Infrastructure/`, `WebApi/`, `TestSupport/`).

## Steps
1. Test the service/handler logic, not Dapper SQL: put tests in `Tests/Application/<X>ServiceTests.cs` (see `WebsiteServiceTests.cs`, `CrawlServiceTests.cs`, `EntitlementServiceTests.cs`).
2. No mocking library is used. Write small in-memory fakes (e.g. `FakeWebsiteRepo`, `FakeEntitlements`) inside the test file or reuse existing ones.
3. Cover per behaviour: one positive, the key negative (validation/forbidden/not-found/conflict/402), and edge cases that matter to the story: tenant isolation (other org -> not found), idempotency, state transitions, limit reached.
4. Pure logic (SEO rules, URL normalization, state machine) gets direct unit tests (`SeoRulesTests`, `CrawlerHelpersTests`, `CrawlStateMachineTests`).
5. Endpoint smoke tests use `TestSupport/SpocOrbitWebApplicationFactory` (migrations disabled, no DB); do not add DB-dependent tests unless the story requires it and a SQL Server harness exists.
6. Style: xUnit `[Fact]`/`[Theory]`, FluentAssertions, names like `Method_Condition_Result`.
7. Run `dotnet test` on the sln (filter to the new tests first). Frontend has no test runner; do not add one unless the story requires it.

## Checklist
- Smallest set that proves the acceptance criteria.
- Deterministic (use `IClock` fake, no network, no real browser).
