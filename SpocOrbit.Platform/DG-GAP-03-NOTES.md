# GAP-03 — Enforce plan limits for On-Page usage (BE)

## Decisions (2026-11-26)
- **Residual scope.** DG-GAP-14 already delivered the meter facade (`IOnPageUsageMeter` over `IEntitlementService`), blocking on a missing row for On-Page metered codes, the V090 seed, metering plus compensation for crawls, AI, performance, reports, exports, CMS and keyword mappings, and the DG-ON-016 correction. The reservation ledger (`onpage_usage_reservations`, reserve/commit/release) is not built.
- **AI key.** AI usage stays on `onpage_ai_credits`. No `onpage_ai_operations_per_month` code is added.
- **Fail-closed everywhere.** A missing or disabled plan row never means unlimited.
- **Limit errors.** These stay the existing 402 `EntitlementException` envelope (`upgradeRequired/feature/limit/used`).

## Delivered
- `PlanLimitLookup.MaxPagesPerWebsiteAsync`:
  - A missing or disabled `max_pages_per_website` row returns **0** (not included) instead of null (unlimited).
  - Null now means only that the row is enabled and has no limit.
  - Affects settings, schedules, crawl configuration and the crawl runner.
- Crawl runner (`CrawlExecutionService.ApplyPlanLimitAsync`):
  - A missing or disabled row caps the run at one page, reported as `PageLimitReached`.
  - A lookup failure, or a plan with no page limit, keeps the job's snapshot limit, so a run never widens.
- `SeoService.GenerateCopySuggestionAsync`:
  - Calls `EnsureWithinLimitAsync(onpage_ai_credits, 10)` before any page fetch or provider call.
  - Records 10 credits only after the provider returns a suggestion.
- Free plan, at most 8 pages per website: unchanged. V083 seeds it, `RequireMaxPagesPerWebsiteAsync` enforces it at creation, and the runner re-clamps.

## Not done / open
- ~~No seed script.~~ Closed by GAP-32: approved values ship in `V098__gap32_onpage_limit_values.sql` (V092 was already taken by `seo_rule_ownership`). See `DG-GAP-32-NOTES.md`.
- **Copy suggestion cost.** A copy suggestion costs 10 credits (the standard generation cost in `AiCreditCosts`). Product should confirm.
- **Blocked settings saves.** A plan without a usable `max_pages_per_website` row can no longer save On-Page settings, because max pages is validated against 0.
- **Shared AI pool.** `onpage_ai_credits` is shared with the Off-Page AI gateways.
- **Limit overshoot.** Check and record are still separate steps, so concurrent requests can slightly exceed a limit (accepted in GAP-14).
- **Stale CLAUDE.md.** It names `devgrowth-web` (the frontend is `SpocOrbit-web`) and says 422 bodies carry `upgradeRequired` (only 402 does).
- **Frontend error text.** `toErrorMessage` turns 402 errors into raw text. Not in scope.
