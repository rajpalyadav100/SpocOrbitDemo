# DG-ON-004 — Technical SEO & Indexability UI (FE notes)

Route: `/on-page-seo/technical-seo` (tab after Page Facts in `OnPageHeader`; no new sidebar item). Title: "Technical SEO & Indexability · SpocOrbit".

## Contract status — IMPORTANT
BE-ON-004 endpoints do **not** exist in `../SpocOrbit.Platform` yet. `types/technicalSeo.ts` and `api/technicalSeoApi.ts` follow a **draft** contract and must be aligned with the real DTOs/routes when they land:

| Purpose | Draft route (under `/v1/websites/{w}`) |
|---|---|
| Summary (cards, analytics, evaluation status) | `GET audits/{a}/technical-seo/summary` |
| Run Rule Engine (Idempotency-Key) | `POST audits/{a}/technical-seo/evaluations` |
| Rule results / indexability / canonicals / redirects / robots / response headers | `GET audits/{a}/technical-seo/{findings,indexability,canonicals,redirects,robots,response-headers}` (`pageNumber`, `pageSize`, `search`, `status`, `severity`, `category`, `sortBy`, `sortDirection`) |
| Recent audit runs / trend | `GET technical-seo/runs?limit=5`, `GET technical-seo/trends?limit=6` |
| Rules config | `GET technical-seo/rules`, `PUT technical-seo/rules/{code}` (`severity`, `enabled` only) |

## Decisions
- Page-local state; website, audit, tab, filters, sort and page live in the URL. No Redux slice.
- Audit = crawl job id (audit selector reuses crawl history, as Page Facts does). Recent Audit Runs and trend come from the new runs/trends endpoints.
- Comparison pills show only when `summary.changes` has a value. Indexability score is labelled a SpocOrbit heuristic.
- Severity total = sum of the displayed severity counts.
- Notices use `Alert` (on-page precedent). No confirm dialog: running the rules is not destructive.
- Rules edit is shown to Owner/Admin (inline role check). Backend authorization is the real gate; a 403 shows its message.
- Robots tab lists page-level directives only; a note separates them from robots.txt crawl restrictions.
- View action opens the existing `/fix-center/rules/:ruleCode`; indexability/robots/header rows open the existing page-facts detail.

## Gaps (UI omits rather than invents)
- Export: added by GAP-05 (see `GAP-05-NOTES.md`).
- Access-denied: only the API's error message is shown (the shared request hook does not expose the status code).
- Responsive layout is CSS-only (no viewport unit tests).
- `/seo` still ignores `?websiteId` (out of scope). Fix Center, Reports and History now read it (GAP-09, see `GAP-09-NOTES.md`).
