# DG-ON-001-FE — On-Page SEO Foundation

## What was built
- `/on-page-seo` (Overview) and `/on-page-seo/crawl-history`, first item under Monitoring.
- Code in `src/features/onpage/`; reuses `Dialog`, `StatCard`, `SeverityBadge`, `.so-table`, `.so-skeleton`.

## API contract used (backend: `../SpocOrbit.Platform`)
All routes are `/v1/websites/{websiteId}/...` (the story's top-level `/crawl/jobs`, `/seo/findings` do not exist).
- `GET seo/overview`: summary counts, top issues, top pages, recent issues (each list capped at 5; `summary` is null until a crawl completes).
- `GET crawl/status`: latest job (used for the status panel and polling).
- `GET crawl/jobs`: latest 50 jobs, no paging, no issue counts.
- `POST crawl/jobs`: optional `Idempotency-Key` header.

## Known gaps (backend dependencies)
- **Issues Found per past crawl:** not provided. Only the crawl the overview describes shows a total; other rows show "—".
- **Overview counts are website-wide current findings**, not a per-crawl snapshot.
- **Top Pages "View all":** no page-level screen exists, so it links to the existing Problems page filtered by website.
- **Crawl start errors:** the API returns 403 for an unverified site (message only) and 429 with `Retry-After`. It never returns 402/409 here; they are mapped defensively.
- **Reused job:** `POST crawl/jobs` returns the existing job when one is queued/running, indistinguishable from a new one, so the success text avoids claiming a new job.
- **`/seo` ignores `?websiteId`.** SEO Issues links carry it, but the existing page does not read it (out of scope).
- Fix Center, Reports and History cannot receive the selected website. Resolved by GAP-09 (see `GAP-09-NOTES.md`).

## Decisions
- Start Crawl is gated on website verification only; the API has no role gating.
- Sub-nav omits History (per the story).
- Rule names are derived from `ruleCode` (e.g. `SEO_TITLE_MISSING` -> "Title missing"); the API sends codes only.
