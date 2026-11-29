# BE-DASH-001 - Main Application Dashboard API (backend notes)

Read-only aggregation over existing modules. No new table, no migration, no new core entity. Routes: `GET api/v1/dashboard/{summary|seo-health|issues-trend|websites|campaign-performance|recent-activity|capabilities}` (`OrgMember`).

## Common contract
- Query: optional `websiteId`, `from`, `to` (inclusive local dates, default last 30 days, max 90), `timeZone` (IANA/Windows id, default UTC). `websites` adds `page`/`pageSize` (<= 50); `recent-activity` adds `limit` (<= 50). There is deliberately no `organizationId`: the tenant is the token's `org_id`. A `websiteId` outside the organization is a 404 (checked before any read or cache).
- Envelope: `ApiResponse<T>`. Every unknown figure is `{available:false, value:null, reason}` - never 0. A failing optional section is logged, reported unavailable and `partial:true`; the other sections still return.
- Week boundary: ISO week, Monday 00:00 to next Monday 00:00 in `timeZone` (UTC default). Returned in `week` on the summary.

## Metric definitions
| Item | Source / rule |
|---|---|
| Websites monitored | `websites.status = Active` (paused/archived excluded) |
| Open problems | `ProblemService.GetOverviewAsync().CurrentProblemCount` (SEO + accessibility, not Resolved) |
| Weekly scans | completed `crawl_jobs` (status 2) with `completed_at` in the week |
| Current plan | `PlanService.GetCurrentPlanAsync` (name, code, status, period end) - never defaulted |
| SEO health | latest completed `seo_audit_snapshots.overall_score` per website, averaged; max 100; no-data when none. No second algorithm. Categories = Problems overview `ByCategory` |
| Issues trend | `seo_audit_snapshot_comparisons` (new/resolved/regressed, summed per local day) + `seo_audit_snapshots.total_issues` (open: last snapshot per website per day; null where none). Series: new, resolved, regressed, open |
| Website overview | one grouped statement per page: latest completed crawl, latest stored score, open findings (same "current" rule), schedule enabled |
| Campaign performance | campaigns created in range (`off_page_campaigns`); referral visits / leads / conversions summed from `RoiAnalysisService` per campaign website (cap 20, partial beyond); organic is its own always-separate figure (no source exists -> unavailable); no analytics integration is connected in this release |
| Recent activity | newest-first union of `off_page_campaign_activities`, `off_page_audit_events`, `fix_audit_events`, `cms_audit_events`, completed `crawl_jobs`. Only type/action, the campaign activity title, website and time are read; payload columns are never selected |
| Capabilities | role (Owner/Admin/Member), `max_websites` usage snapshot, `offpage_seo` plan switch, active website, running crawl. Informational: each action endpoint re-checks |

## Caching
`IDashboardCache` (in-memory, per instance), key `dashboard:{org}:{version}:{section}:{website}:{from}:{to}:{zone}:{roleScope}`, TTL `Dashboard:CacheSeconds` (default 30). `EvictOrganization` exists.

## Deviations / follow-ups
- Eviction hooks are NOT wired into existing write paths (regression engine, website, plan, campaign services): that would change constructors of existing services and their tests. Staleness is bounded by the short TTL. Wire them in a follow-up if needed.
- `Dashboard` options are not added to `appsettings*.json` (defaults apply).
- No index migration was added; review the plans of `Dashboard.Websites`, `Dashboard.WeeklyScans` and `Dashboard.Activity` on a large dataset (a `crawl_jobs (organization_id, status, completed_at)` index is the likely candidate). Next free migration number is V081 (the repo already has duplicate numbers; check the migrator order first).
- `seo_audit_snapshots.overall_score` is nullable; where the snapshot flow does not populate it the score and per-website health show no-data.
- The Dapper SQL is untested (no SQL harness).
- Frontend (`devgrowth-web`, outside this repo) still shows hard-coded cards; add `types/dashboard.ts`, `api/dashboardApi.ts` and slice state in a separate ticket.
