# GAP-38: Unfinished post-crawl modules make their issues look Resolved (BE)

Follow-up to the "Late modules" known limit in `GAP-33-NOTES.md` and `GAP-37-NOTES.md`.

## Confirmation
- **Confirmed from the code.** The snapshot and the comparison run even when a module failed, was skipped, was still running at `MaxWaitMinutes`, or was not selected. That module's open findings are missing from the job, so:
  - `GetResolvableAbsentStatesAsync` returned them and `IssueLifecycleEngine` marked them **Resolved**;
  - `RegressionEngineService` classified them Resolved or NotRechecked.
  
  Both came back as **Regressed** on the next crawl.
- **Correction to the story.** `crawl_post_runs.results_json` only records start outcomes (Started, Skipped, Failed). A module is "Done" only when its own run completed, which is how `PostCrawlOutcomes.BuildModules` already computes it (Completed, CompletedWithErrors or Partial).

## Change
- **Module ownership.** `PostCrawlModules.RulePrefixes` maps each module to its rule-code prefixes:

  | Module | Prefixes |
  |---|---|
  | TechnicalSeo | `TECH-` |
  | Metadata | `META-`, `HEAD-` |
  | ContentQuality | `CONTENT-` |
  | LinksImages | `LINK-`, `IMG-` |
  | Sitemaps | `SM-` |
  | StructuredData | `SD-` |

  `PostCrawlModules.IsHeld(ruleCode, finishedModules)` is true for a code owned by a module that did not finish. Crawl-time rule IDs (`BROKEN`, `IMG_ALT`, …) match no prefix and are never held.
- **Finished modules.** `PostCrawlOutcomes.FinishedModules(postRun, moduleRuns)` returns the modules whose status is Done.
- **Snapshot.** `AuditSnapshotService` drops held states from the resolvable-absent list. They get no transition and keep their current classification and review status.
- **Comparison.** `RegressionEngineService` carries held absent **SEO** items forward as **Unchanged** (agreed decision). They stay current (`is_current = 1`), stay in the next "previous" set, and add no New or Regressed counts, so no extra critical alerts. Accessibility items are unaffected.
- **Post-crawl run.** `PostCrawlAnalysisService` reads the module runs once and passes the finished set to the comparison and the snapshot, both in the final stage and on give-up. It uses the in-memory outcomes, so Recommendations recorded in the same attempt are included. If the module runs can't be read, or the dependency is missing, the set is empty and a Warning is logged: nothing module-owned is resolved.
- **Crawl completion.** When there is no post-crawl run (no modules selected, or scheduling threw), `CrawlExecutionService` passes an empty set, because no module ran for the job.

## Contracts
- `IAuditSnapshotService.CreateForCompletedJobAsync` and `IRegressionEngine.RunComparisonAsync` gain an optional last parameter `IReadOnlySet<string>? finishedModules = null`:
  - `null`: no filtering (legacy);
  - empty set: no module finished.

  Callers still compile, but implementers must add the parameter.
- The `PostCrawlAnalysisService` constructor gains an optional last parameter `IAuditNotificationRepository? moduleRuns = null`. It is already registered as scoped, so DI resolves it. There is no cycle.
- **Unchanged.** No API routes, DTOs, enums, SQL, repositories or frontend changes. No migration.

## Known limits
- **Not-selected modules.** A module that is turned off no longer resolves its old issues from crawls. They stay open until the module runs again (by design).
- **Partial runs.** CompletedWithErrors and Partial count as Done (existing `BuildModules` rule). Pages that were not fetched are still guarded by the page-fetched checks.
- **Partial findings.** If a timed-out module already wrote some findings for this job, those are classified normally. Only *absence* is held.
- **Manual re-runs.** A module re-run from its tab after the snapshot is still not appended to that snapshot (GAP-33). It no longer causes false Resolves.
- **Noted, out of scope.** The prefixes are also hard-coded in each module's rule-status SQL predicate; they were not refactored to use the registry.

## Tests
- `PostCrawlOutcomesTests`: `FinishedModules` keeps only Done modules (Failed, Skipped, Processing, Pending and NotSelected are excluded).
- `AuditSnapshotServiceTests`: with Metadata unfinished, the absent `META-` state gets no transition and the `TECH-` state is Resolved.
- `RegressionEngineServiceTests`: with Metadata unfinished, the absent `META-` item is Unchanged and the `TECH-` item is Resolved.
- `PostCrawlAnalysisServiceTests`: Metadata fails to start and ContentQuality is still running at `MaxWaitMinutes`, so the comparison and snapshot receive only `TechnicalSeo`.
- `CrawlExecutionServiceTests`: without a post-crawl run, both receive an empty set.

## Verification (dev DB)
1. Select TechnicalSeo and Metadata for a site, make Metadata fail, crawl, and wait for `crawl_post_runs.stage = 'Done'`.
2. `seo_issue_lifecycle_events` for the job has no `new_classification = 'Resolved'` rows for `META-`/`HEAD-`. Fixed `TECH-` issues do resolve.
3. `crawl_comparison_items` for the job lists the open `META-`/`HEAD-` items as `Unchanged`.
4. On the next crawl with Metadata succeeding, those issues are Unchanged/Persistent or Resolved, never Regressed.
