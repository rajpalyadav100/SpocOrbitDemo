# GAP-15: Crawl runner safety (BE)

Status: implemented. Not yet built or tested (the story asked for code only).

## What changed
- **Leased claim.** `CrawlJobRepository.ClaimNextPendingAsync` claims either a Pending job or a Running job whose lease has expired. It does this in one `UPDLOCK, READPAST, ROWLOCK` statement, the same pattern as `crawl_post_runs`.
  - Each claim stamps a new `lease_owner` (`NEWID()`) and sets `lease_until = now + LeaseSeconds`, using database time.
  - Jobs claimed before GAP-15 have no lease. They become claimable `StaleJobMinutes` after their last heartbeat.
  - `CrawlRunnerWorker` no longer calls `RequeueStaleRunningAsync`. The method remains on `ICrawlRunRepository`, but the runner doesn't use it.
- **Only the owner writes.** These writes carry `lease_owner = @leaseOwner`:
  - `UpdateProgressAsync`. It is also the lease renewal and returns `bool`.
  - `SaveRunMetricsAsync`, `ResetRunAsync`, `SetPagesCrawledAsync`
  - the runner's `TransitionStatusAsync`
  - the `crawl_pages` insert
  
  A `null` owner skips the guard. User transitions such as cancel pass `null`.
- **Lost lease.** A heartbeat or reset that finds another owner stops the run (internal `StopReason.LeaseLost`) and logs a Warning. That runner then writes no status, metrics, usage, notifications, post-crawl schedule, regression comparison or snapshot. Nothing is persisted and there's no API change.
- **Lease renewal.** The lease is renewed after the reset and the site scan (start of `CrawlAsync`), after discovery, and on every progress flush (at most once a second).
- **`ResetRunAsync`.** It runs in one transaction with `XACT_ABORT`, guarded by the owner. It updates the job row first, which holds its lock until commit.
  - It then deletes the pages' crawl-time and page-derived child rows: `SEO_PageFacts`, `seo_page_metadata`, `seo_page_headings`, `seo_page_content_analysis`, `seo_page_links` (source and target), `seo_page_images`, `SEO_StructuredData` and `seo_page_performance_metrics`. The pages are deleted after that.
  - User-facing history is deliberately not deleted: page recommendations (and their versions, audit and CMS changes), and performance audit targets, issues, recommendations, fix plans and comparisons. These only exist for completed jobs. If one does exist, the FK error rolls the reset back and the job is marked Failed, so that history isn't lost.
- **Shared host pacing.** The new `IHostRateGate` (`HostRateGateRepository`) reserves the next slot for each host in `crawl_host_rate_slots`, in one atomic round trip. `CrawlExecutionService.PaceAsync` waits for that slot before each fetch, and the wait is bounded by the run's token.
  - The host key is `Uri.Host` in lower case. Hosts longer than 255 characters are paced in-process.
  - If the gate fails, the run falls back to the in-process `HostRateLimiter`. It logs one Warning per run and never fails the crawl.

## Schema
`V091__crawl_job_lease_and_host_rate.sql` is additive and idempotent:
- `crawl_jobs.lease_owner UNIQUEIDENTIFIER NULL` and `lease_until DATETIMEOFFSET NULL`
- filtered index `IX_crawl_jobs_running_lease (status, lease_until) WHERE status = 1`
- table `crawl_host_rate_slots (host_key PK, next_slot_at, updated_at)`. **It is not tenant data and has no `organization_id`, on purpose:** a target host is paced across all organizations.

## Options (`Crawler` section; the in-code defaults apply, `appsettings` is unchanged)
- `LeaseSeconds` (600, clamped to at least 60)
- `SharedHostRateLimit` (true)

## Contracts (Breaking Change Check)
- API, DTOs and the frontend: unchanged.
- Internal `Ports/Out` signatures changed:
  - `ICrawlJobRepository.ClaimNextPendingAsync`, `TransitionStatusAsync`, `SetPagesCrawledAsync`
  - `ICrawlPageRepository.AddAsync`
  - `ICrawlRunRepository.ResetRunAsync`, `UpdateProgressAsync`, `SaveRunMetricsAsync`
  - `IHostRateGate` is new.
  
  The test fakes were updated to match.

## Known limitations / follow-ups
- ~~`LinkImageValidator`, backlink and discovery fetches still pace per process with `HostRateLimiter`.~~ Fixed by GAP-25 (shared gate).
- A future FK to `crawl_pages` must be added to `ResetRunAsync`. GAP-11 added the live-SQL test that checks `sys.foreign_keys`
  (`CrawlJobClaimLiveSqlTests.ResetRunAsync_EveryCrawlPageForeignKeyIsHandled_AndPagesWithChildRowsAreReset`); it needs `SPOCORBIT_TEST_SQLSERVER`.
- ~~`crawl_host_rate_slots` keeps one small row per host ever crawled. Nothing cleans it up yet.~~ Fixed by GAP-25 (`AuditMaintenanceWorker` cleanup).
- If the lease is lost, the old runner can still write SEO findings and a11y results for the page it is currently processing (at most about 1 s of work) before its next heartbeat stops it.
