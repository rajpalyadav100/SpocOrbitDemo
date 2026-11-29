# DG-GAP-36: Product decisions D1, D4, D5 and D6 closed (Product)

## Decisions (2026-11-27)
Product accepted the default already in the code for all four decisions in Phase 1. No follow-up story was opened. The answers are recorded in the decisions table of `PHASE1-ONPAGE-GAP-TASKS.md` (the root copy and the `SpocOrbit-web/` copy).

| ID | Decision | Accepted default | Where it lives |
|---|---|---|---|
| D1 | Scoring weights and "Critical" | Overall = 100 - 10 x (weighted issues per crawled page), clamped to 0..100. Weights: Critical 10, High 5, Medium 2, Low 0.5. Technical: Error 5, Warning 2, Info 0.5. Critical = a High finding in the `Indexability` category. Method `weighted-severity-density-v1`. Scores are derived when a report is built and never stored. | `Application/Seo/Reports/OnPageScoring.cs`, `Tests/Application/OnPageScoringTests.cs` |
| D4 | At least one analysis when automatic crawling is on? | Not required. `OnPageSettingsService.SaveAsync` rejects only unknown module codes. `SaveCrawlConfigurationRequestValidator` checks shape only. | `Application/Services/OnPageSettingsService.cs`, `Application/Commands/SaveCrawlConfiguration/` |
| D5 | In-app crawl notifications and crawl emails | Both are kept. `report_on_scheduled_completion` and `report_on_manual_completion` are per-member opt-ins and default to 0 (off). | `Infrastructure/Scripts/SqlServer/V087__crawl_report_email_preferences.sql` |
| D6 | Keyword volume and rank provider | None. `NullKeywordMetricsProvider` returns no data, so the figures are `KeywordMetricsDto.Unavailable`. | `Infrastructure/Repositories/NullKeywordMetricsProvider.cs`, `Application/Ports/Out/IKeywordMetricsProvider.cs` |

## Delivered
- Documentation only. No code, API, DTO, schema or migration change.

## What would reopen a decision
- **D1:** a change to the weights or to the Critical rule. Bump `OnPageScoring.Method` (for example `-v2`); reports and "change vs previous" are recomputed when built, so the figures shift. Critical also depends on the `Indexability` category name, so renaming that category changes the Critical counts.
- **D4:** requiring at least one analysis means a `ValidationException` (key `modules`) in `OnPageSettingsService.SaveAsync` and in the crawl/configurations path, plus the web form. This breaks clients that save a schedule with no modules, and existing websites in that state need a plan.
- **D5:** changing the email defaults needs a new `V###` migration (never edit V087) and a decision about existing members' preference rows.
- **D6:** adding a provider means a new `IKeywordMetricsProvider` adapter registered in DI, secrets kept out of appsettings, outbound calls through `SsrfGuard`, and possibly a plan feature code. The services and API contracts do not change.

## Open items
- The two copies of `PHASE1-ONPAGE-GAP-TASKS.md` (`GrowthOrbit/` and `GrowthOrbit/SpocOrbit-web/`) have diverged in other sections. Only the D1, D4, D5 and D6 rows were synced here.
