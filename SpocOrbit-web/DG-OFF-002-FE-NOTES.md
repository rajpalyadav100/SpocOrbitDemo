# DG-OFF-002 / FE-OFF-002 — Discovery & Crawling UI (frontend notes)

## What was built
Routes under `/off-page-seo/discovery` (own shell `DiscoveryShell`, declared before `/off-page-seo` in `routes/AppRoutes.tsx`):
`` (overview) · `new` · `runs` · `runs/:runId` · `domains` · `domains/:domainId` · `pages` · `pages/:pageId` · `sources`.
Code is in `src/features/offpage/discovery/`, API in `src/api/discoveryApi.ts`, DTOs in `src/types/discovery.ts`, styles in the `.so-disc` block at the end of `layout.scss`.

Entry point: a **Discovery & Crawl** tab in the Off-Page SEO tab bar (`features/offpage/OffPageSeoPage.tsx`). The sidebar (`navLinks.ts`) is unchanged.

## Backend contract
Aligned with BE-OFF-002 (`SpocOrbit.Platform` → `Controllers/v1/OffPageDiscoveryController.cs`, `Models/OffPage/DiscoveryModels.cs`). Facts that shape the UI:
- **A run belongs to exactly one source** (`POST runs { sourceId }`). Runs have no name, description or run type. The wizard therefore either
  creates a new source from the entered values or uses a saved one, then starts the run. If the source was created but the start failed,
  a retry starts the run for that source instead of creating a duplicate.
- **Retry creates a new linked run** (`attempt`, `parentRunId`); there is **no resume**. Run actions come from `canCancel` / `canRetry`.
- **No progress total** exists, so no percentage or donut is shown, only counts and elapsed time (from the run's timestamps).
  "Stale" is shown for a *running* run whose status and counts are unchanged for 2 minutes (there is no heartbeat field).
- Lists are `PagedResult<T>` (default page size 20, max 100). Run history filters: status, sourceId, search, from, to. Domain filters: runId,
  status, relevance (high >= 70, medium 40-69, low < 40, as the backend defines), sourceType, search. Page filters: runId, domainId, status, sourceType, search.
- Source types: seed_url, sitemap, competitor, existing_crawl (no URL), manual (competitor/manual accept a bare domain). Source settings: maxPages,
  maxDepth, requestsPerHostSecond, followLinks, include/exclude patterns; server ceilings clamp values. robots.txt, SSRF protection and size/time/content-type
  caps are mandatory and not settable (shown as "Always on").
- Enable/disable is `PATCH sources/{id}/status`. There is no source delete.
- Page details come from the stored extraction evidence (headings, outbound links, relevance score, final URL, redirects); anything missing reads "Not available".
- Domain details are the domain DTO plus its pages (`pages?domainId=`). The API has no per-domain errors/warnings or relevance explanation.

## Not built (no backend support)
- Run name/description, Discovery-Only run type, multi-source runs, resume, source delete, date-range filters on domains/pages, relevance filter on pages.
- Pages have no relevance column (only the stored evidence score is shown on the page detail).

## Not changed
Logo/brand, sidebar order, header, other modules, `api/client.ts`, auth, global CSS.

## Pre-existing items noted, not touched
Off-Page overview marketing copy and "Last sync: —" placeholder.
