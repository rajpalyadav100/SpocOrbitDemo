# GAP-11: Links & Images KPI change figures computed by the backend (BE + FE)

## Change
- `LinksImagesSummaryDto` has a new last parameter, `IReadOnlyDictionary<string, double>? Changes = null`.
  - The keys are the camelCase KPI field names: `totalInternalLinks`, `outgoingLinks`, `brokenInternalLinks`, `redirectingInternalLinks`, `orphanPageCandidates`, `imagesAnalyzed`, `imageIssues`.
  - The values are the % change versus the previous analyzed audit, rounded to 1 decimal.
  - A KPI whose previous value was 0 is left out. `changes` is null when there is no previous audit or the analysis has not run.
- `LinksImagesService.GetSummaryAsync` finds the previous audit the same way Content Quality (DG-ON-006) does:
  - It calls `ListLatestPerAuditAsync(org, website, 6)` and takes the first run of a *different* audit whose `completed_at` is earlier.
  - Both snapshots go through the same `KpiFigures` helper, so the current and previous figures are defined identically: broken and redirecting come from LINK-001/LINK-002 findings, and image issues are the sum over image rules.
- **Frontend (`SpocOrbit-web`):**
  - `LiSummary.changes` and a new `LiKpiKey` type.
  - `LinksImagesPage` no longer makes a second summary request for the previous audit.
  - `LinksImagesStatCards` / `Trend` show the backend value. The colouring (`upIsGood`) stays in the UI.

## Contracts (Breaking Change Check)
- The change is additive. Routes, the envelope and status codes are unchanged. No migration is needed, and Ports and `IServiceContainer` are unchanged.
- An old frontend ignores `changes`. A new frontend on an old backend shows no arrows.

## Known differences from the previous FE behaviour
- The previous audit is now the most recent *analysis* completed earlier, not the next older crawl in the audit selector. An older audit that is re-analyzed later is therefore not used as the comparison. This is the same as in Content Quality.
- Only the latest 6 analyzed audits are considered. For an older audit, no change figures are returned.

## Tests
- `LinksImagesServiceTests.GetSummary_ChangeFigures_ComparedWithThePreviousAnalyzedAudit` checks:
  - there are no figures when there is no previous audit
  - the rounded % values are correct
  - KPIs with a zero baseline are left out
- `FakeLinksImagesRepo` changes:
  - `GetLatestCompletedAsync` now filters by audit.
  - `ListLatestPerAuditAsync` now returns the latest run per audit, as the SQL does, instead of a single row.
- `LinksImagesPage.test.tsx`: the cards render the backend `changes`, and only the selected audit's summary is requested.
