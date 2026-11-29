# DG-ON-002-FE — Crawl Orchestration & Safe URL Discovery UI

Route: `/on-page-seo/crawl-discovery` (tab "Crawl & Discovery", next to Overview; "Crawl History" is unchanged).
State: page-local (`useSelectedWebsite` / `useWebsiteData` / `useCrawlJobDetail`), no new Redux slice. Charts are inline SVG (no chart library exists).

## Backend contract used (matches `SpocOrbit.Platform` DG-ON-002-BE-NOTES.md; all under `/v1/websites/{id}/crawl`)
| UI need | Route |
|---|---|
| Latest job, schedule | `GET status`, `PUT schedule` |
| Start / cancel | `POST jobs` (body `{ sources }`, `Idempotency-Key`, 202), `POST jobs/{jobId}/cancel` |
| Progress %, counts, elapsed | `GET jobs/{jobId}` (`progressPercent`, `counts`, `elapsedSeconds`, `issuesFound`) |
| Recent runs, trend | `GET jobs?page=&pageSize=` (paged envelope) |
| Configuration, policy, allowed domains, rule-set | `GET configurations` (one object; limits in **seconds / bytes**) |
| Save configuration | `PUT configurations/{configurationId}`, or `PUT configurations` while `configurationId` is null |
| Errors / Warnings / Info | `GET seo/overview` |

## Derived in the UI (no endpoint exists)
- **Policy panel** = `configurations.policy` flags + `allowedDomains` + `ruleSetVersion`. "Enforce crawl limits" is not shown (no backend flag).
- **URL status** = job `counts` (Fetched=crawled, Queued, Skipped, Failed); "Other" only when `discovered` exceeds their sum.
- **Crawl Progress chart** = snapshots of `counts` collected on each poll while the page is open (no time-series endpoint); empty until 2 points.
- **Audit History Trend** = completed items of the history page. The API pages by count only, so periods are Last 6 / 10 / 30 **audits** (the story's "30/90 days" cannot be queried).
- **Sitemap location** shown as `{origin}/sitemap.xml` (backend also reads robots.txt-declared sitemaps).

## Not available from the backend yet (shown as "not available", never invented)
- Indexability summary (no endpoint) — `IndexabilitySummary` takes `items={null}`.
- Percentage deltas on the stat cards; human-readable audit ids (the table shows the first 8 chars of the job id).
- Source-specific discovery errors; `Queued`/`Cancelling` statuses (backend sends Pending → shown "Queued"; "Cancelling" shown after a cancel request is accepted).

## Other decisions
- Audit rows are not links (no detail route). Metric cards do not navigate (no filter contract).
- Fixtures: `features/onpage/crawlDiscovery.fixtures.ts` is imported by tests only.
