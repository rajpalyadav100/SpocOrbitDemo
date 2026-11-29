# DG-ON-009 / FE-ON-009 — Structured Data Detection & Validation UI

## Routes
- `/on-page-seo/structured-data` (dashboard; tabs Issues, Affected Pages, Schema Entities, Schema Types, Validation History via `?tab=`)
- `/on-page-seo/structured-data/issues/:issueId`, `/on-page-seo/structured-data/entities/:entityId` (both need `websiteId` + `auditId` in the query)

## Contract
Types and API mirror BE-ON-009 `StructuredDataController` / `StructuredDataModels.cs` (`/v1/websites/{w}/audits/{a}/structured-data/{summary|run|issues|issues/{id}|issues/{id}/status|pages|entities|entities/{id}}`).
Paging parameter is `pageNumber`. An earlier draft guessed the shapes and crashed on the real summary (`.map` of undefined); list fields are now read defensively.

## Backend gaps (UI shows what exists, nothing is invented)
- CSV export: added in GAP-07 for the Issues and Schema Entities tabs (see `GAP-07-NOTES.md`). It is disabled on the other tabs.
- No schema-types endpoint: the Schema Types tab lists the summary's schema type distribution (entity counts only; no per-type valid/invalid/affected-pages).
- No validation-history endpoint: the Validation History tab says so; per-issue history is on the issue detail page.
- Pages list only has pages WITH structured data, so "no structured data" vs "not analyzed" cannot be shown per page; the summary's with/without counts are charted.
- Issues have no source-format filter; pages have no format filter. No source error position, so no line highlight.
- Summary has validation sources, not a JSON-LD vs Microdata split; "Validation Sources" is charted instead.

## Decisions
- Template: FE-ON-008 Sitemaps. Page-local state in the URL, no Redux slice.
- Mark as Fixed disabled (Resolved follows a passed verification). Ignore asks for confirmation; Reopen does not. The status API's real scope (rule-wide) is unconfirmed, the ticket label "Ignore This Run" is kept.
- Create Fix Task links into the existing Fix Center (`source=structured-data`); no task-creation API.
- Parsing, validation and rich-result eligibility are separate badges; the backend disclaimer is shown.
- Insight `level` is free text on the backend; it only picks the icon tone, the sentence is the backend's.

## Not done
- Responsive behaviour was not checked in a browser. Tests, typecheck and build have not been run.

## GAP-10 addendum (decision D3)
"Ignore This Run" now sends `IgnoredThisRun` (this audit only); a separate "Ignore Rule" sends `Ignored` (whole website). Both ask for confirmation (`IgnoreIssueDialog` takes a `scope`). Mark as Fixed is enabled and sends `Fixed` without a confirmation. The disabled menu item and the verification note are removed.
