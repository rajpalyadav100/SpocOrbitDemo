# GAP-08: Show the results of the automatic post-crawl analyses (FE)

## Already in place (GAP-08)
- `GET /api/v1/websites/{websiteId}/crawl/jobs/{jobId}/post-runs` (`GetCrawlPostRuns` query) returns each module's status, reason and finish time.
  - Tenant-filtered through `crawl_jobs`: another tenant's or another website's job is a 404.
- `getCrawlPostRuns`, `CrawlPostRuns` types, `useCrawlPostRuns`.
- "Post-crawl analyses" panel on Crawl & Discovery for the latest crawl.

## Follow-up: Crawl History and Overview
Raised as story "GAP-10 — Show post-crawl analysis results". The ID GAP-10 already belongs to "Mark as Fixed", so this work is tracked here.

- **Shared list:** `PostCrawlModuleList` holds the module rows in `POST_CRAWL` order.
  - Normal mode: every module, with Not selected shown.
  - Compact mode: Not selected modules are left out. Skipped and Failed show their reason.
  - The Crawl & Discovery panel now uses it; its behaviour is unchanged.
- **Per-job loader:** `JobPostRuns` loads one job's results only while it is mounted.
  - It refreshes every 8 s while the run is Pending or Running, and stops on a final status or when unmounted.
  - It handles its own loading, error and empty ("No post-crawl analyses for this crawl.") states.
- **Overview:** a "Post-crawl analyses" card under the latest-crawl panel, linking to Crawl & Discovery.
  - It is keyed by the latest job's id and status, so it reloads when a crawl finishes and its run starts.
  - Hidden when there is no crawl.
- **Crawl History:** a new "Analyses" column with a Show/Hide button per row (`aria-expanded`).
  - Expanding a row loads that job's results into a detail row. Nothing loads for rows that are not opened, so a 50-row list makes no extra requests.
  - The Overview's 3-row history table is unchanged.
- **Styles** (`styles/layout.scss`): compact grid, detail row and button reset. The status pill colours already existed.

## Contracts (Breaking Change Check)
- No backend change: no route, DTO, port, DB or enum change, and no migration.
- The frontend uses the existing `CrawlPostRuns` contract as-is.

## Assumptions
- Skip and failure reasons from `results_json` are user-facing text.
- Processing and Pending are intermediate states. Done, Skipped and Failed are final.
- The Overview's Refresh button does not reload the strip. The strip refreshes itself while its run is active, and reloads when the latest job or its status changes.

## Tests
- `OnPageOverviewPage.test.tsx`: the strip shows Done, Failed with its reason, and Skipped with its reason, in run order, and hides Not selected modules. The crawl API mock gained `getCrawlPostRuns`.
- `components/RecentCrawlHistory.test.tsx`: nothing loads until a row is expanded. Expanding loads only that job and shows its results; collapsing removes them.
- `PostCrawlAnalysesPanel.test.tsx`: unchanged; it covers the refactor.

## Not done
- Lint, build and tests were not run.
- The optional backend `GetCrawlPostRunsRequestValidator` was not added. The route's `:guid` constraint and the 404 already cover bad ids.
