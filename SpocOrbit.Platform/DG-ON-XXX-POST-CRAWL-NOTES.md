# DG-ON-XXX — Automatic On-Page analyses after every crawl

> Replace `DG-ON-XXX` (here and in code comments) with the assigned story id.

## Problem
A scheduled (or manual) crawl only crawled. Technical SEO, Metadata & Headings, Content Quality, Links & Images,
Sitemaps, Structured Data, Page Performance and Recommendations each had to be started by hand from their tabs.

## Decisions (user, 2026-11-21)
- **Every completed crawl** triggers it, scheduled and manual alike.
- **Per-website selection** lives in the crawl configuration ("Run automatically after each crawl").
- **Page Performance is off by default.** It is slow and metered by `onpage_performance_pages`. When enabled, it still
  respects the plan limit.

## How it works
1. **Scheduling:** `CrawlExecutionService`, after a job is Completed, calls `IPostCrawlAnalysisService.ScheduleAsync`.
   This is best-effort; a failure only logs. It writes one `crawl_post_runs` row per job (unique, so it is idempotent),
   holding the website's selection.
2. **Stage `Analyses`:** `PostCrawlAnalysisWorker` (`Analysis:PostCrawl:Enabled`, DI scope per iteration,
   UPDLOCK/READPAST + lease) starts each selected module through the same service method as its Run button
   (`PostCrawlModuleStarter`). Each module keeps its own rules: completed audit, extracted page facts, plan limits,
   idempotent queueing, settings. A declining module (`DomainException`) is recorded as **Skipped** with its message;
   an unexpected error is recorded as **Failed**; the remaining modules still start.
3. **Stage `WaitingForAnalyses`:**
   - Recommendations are built from the analyses' findings, so the run re-checks every `WaitPollSeconds` (30) until no
     Metadata, Content, Links & Images, Sitemap or Structured Data run of the job is Pending/Running.
   - The wait is capped at `MaxWaitMinutes` (120).
   - Performance is not waited for, because it is slow and has its own recommendations.
   - Then rule-based Recommendations are generated.
4. **Final status:** `Completed`, or `CompletedWithErrors` when a module failed. Infrastructure errors retry up to
   `MaxAttempts` (10), then the run is `Failed`.

- **Defaults:** a website that never saved a selection runs `PostCrawlModules.Defaults`, which is everything except
  PagePerformance. An explicitly empty selection runs nothing.
- **Actor:** rows written by automatic runs use `Guid.Empty` as "system" (`recommendations.created_by`,
  `performance.requested_by`; both nullable, no user foreign key).
- **Audit Monitoring:** the snapshot, regression comparison and notifications already ran automatically after each
  crawl and are unchanged. The snapshot is built from crawl-time findings, so it does not wait for the analyses.

## API (additive, `/api/v1`)
- `GET websites/{id}/crawl/configurations`: `postCrawlAnalyses: string[]` (effective selection, in run order).
- `PUT …/configurations[/{id}]`: optional `postCrawlAnalyses: string[]`. Omitted keeps the selection, `[]` turns all
  off, an unknown code returns 422.
- Codes: `TechnicalSeo, Metadata, ContentQuality, LinksImages, Sitemaps, StructuredData, PagePerformance, Recommendations`.

## Schema
`V085__post_crawl_analyses.sql`: `seo_audit_configurations.post_crawl_modules_json` and the `crawl_post_runs` table
(unique `crawl_job_id`, due index). Additive and idempotent.

## Follow-ups
- ~~No API or UI yet shows a crawl's automatic-run outcomes.~~ Done in GAP-08 (below).
- Existing completed crawls are not back-filled; the next crawl of each website triggers the analyses.

## GAP-08: showing the results
- `GET websites/{websiteId}/crawl/jobs/{jobId}/post-runs` returns `{ crawlJobId, runStatus, completedAt, modules[] }`. Each
  module has `{ module, status, reason, finishedAt }`, in `PostCrawlModules.All` order. Another tenant's job, or a job of
  another website, returns 404. A job with no post-crawl run returns `runStatus: null` and no modules. Reads need only
  `[Authorize]`.
- Module status: `Done` (its own run is Completed/CompletedWithErrors), `Processing`, `Skipped` (the reason is the
  module's message), `Failed` (could not start, or its own run failed or was cancelled), `Pending` (selected, not
  started) or `NotSelected`.
- `finishedAt`: the module run's own `completed_at` (Recommendations: newest `created_at`). Skipped modules and modules
  that failed at start use the post-run's `completed_at`.
- `PostCrawlOutcomes` (Application) is shared with the crawl report email, so both read `modules_json`/`results_json`
  the same way. No schema change.
- UI: the "Post-crawl analyses" panel on Crawl & Discovery shows the latest crawl in `postCrawl.ts` order and polls
  while the run is Pending or Running.
