# GAP-11: Crawler robustness (BE)

Status: implemented. Not built or tested yet (the story asked for code only).

The ID GAP-11 is also used by `GAP-11-NOTES.md` (Links & Images KPI changes), so these notes are in a separate file.

## Items
| # | Item | Outcome | Test / check |
|---|------|---------|--------------|
| 1 | Two runners on one job; `ResetRunAsync` hitting NO ACTION FKs | Already fixed by GAP-15 (leased claim, owner-guarded writes, FK-ordered transactional reset). No code change was needed: all 16 FKs to `crawl_pages` are either deleted by the reset (9) or are protected history (7) | New live-SQL `CrawlJobClaimLiveSqlTests.ResetRunAsync_EveryCrawlPageForeignKeyIsHandled_AndPagesWithChildRowsAreReset`. Existing: claim and lease-reclaim live-SQL tests; `CrawlExecutionServiceTests.Execute_ResetFindsLeaseReclaimed_*` and `Execute_HeartbeatFindsLeaseReclaimed_*` |
| 2 | Rendered pages reported the requested URL as `FinalUrl` | `RenderedResult` gains optional `FinalUrl` and `RedirectChain`. `PlaywrightBrowserRenderer` returns `page.Url` and the chain built from `Request.RedirectedFrom`. `PlaywrightPageFetcher` uses the final URL only when it is absolute http(s). A different final host is SSRF-checked again; if it is blocked, the result is `ErrorKind.Blocked`, there is no HTML, and the requested URL is reported. The existing dedup in `CrawlExecutionService.RecordFetchedAsync` then applies unchanged | `PlaywrightPageFetcherTests.Fetch_RenderedRedirect_ReturnsFinalUrlAndRedirectChain`, `Fetch_RenderedRedirectToPrivateHost_IsBlocked`. The dedup itself is covered by `Execute_RedirectToAnotherDiscoveredPage_IsCountedOnceAsDuplicate` |
| 3 | In-process per-host rate limiter | Already fixed by GAP-15 (`IHostRateGate` on `crawl_host_rate_slots`, with in-process fallback). No code change | Existing: `Execute_SharedRateGate_ReservesSlotForEveryFetch`, `Execute_SharedRateGateFails_FallsBackToLocalPacingAndCompletes`. Staging check: two runners, same host, rate ≤ `RequestsPerHostSecond` |
| 4 | `include_subdomains` saved but unused | **Retired / hidden.** The column (V025, default 0) stays reserved and is not read, written or exposed in the API or UI. The global `Crawler:AllowSubdomains` (default true) is the only switch. Reading the column would have stopped sub-domain crawling for every site | None (no behaviour change) |
| 5 | `issuesFound` counted only the latest crawl touching a finding | `CrawlRunRepository.JobCols` reads `seo_audit_snapshots.total_issues` (unique per job, tenant-filtered) and falls back to the live `seo_findings` count when the job has no snapshot (running, or pruned by retention) | Live-SQL `CrawlJobClaimLiveSqlTests.GetDetailAsync_JobWithAuditSnapshot_IssuesFoundComesFromTheSnapshot` |

## Contracts (Breaking Change Check)
- API routes, `ApiResponse`, DTO shapes, frontend types: unchanged.
- The value of `issuesFound` for older jobs now matches their snapshot, which is usually higher than before. This shows in Recent Audit Runs and the trend chart.
- `RenderedResult`: two optional parameters were added. Existing renderers and fakes compile unchanged.
- No migration. `IServiceContainer` and Ports are unchanged.

## Staging checks
- Two runner instances on one large job: the second runner never claims it while the lease is live, and there are no duplicate `crawl_pages`.
- Two jobs on the same host: the observed request rate stays at or below `RequestsPerHostSecond`.
- JS rendering enabled on a site that redirects (server or JS redirect): `crawl_pages.final_url` holds the target, and the duplicate count goes up for a URL that redirects to an already-crawled page.
- Crawl history for an older job shows its snapshot `total_issues`.

## Known limitations / follow-ups
- Intermediate redirect hops of a browser navigation rely on the context route guard. Only the final host is re-checked in code. Confirm in staging that a redirect to an internal address is aborted.
- On JS-rendered sites that redirect, findings now carry the final URL. The first comparison after deploy can show findings as "resolved + new". `RuleSetVersion` was not bumped because the rules did not change.
- Confirm in staging that `total_issues` in the snapshot matches what users expect as "issues found" (the snapshot service's definition).
- ~~Not fixed (out of scope): `LinkImageValidator`, backlink and discovery fetches still pace per process, and `crawl_host_rate_slots` has no cleanup.~~ Fixed by GAP-25.
