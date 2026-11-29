# BE-ON-010 — Keyword Mapping and Cannibalization Signals (notes)

Backend only. Follows the DG-ON-006 / BE-ON-009 pattern (run queue + worker). Repo discovery found **no** keyword library, keyword-to-URL mapping, rank tracking, search intent or cannibalization code (`DG-ON-001-BE-NOTES` marked them DEFER), so those are built here. Nothing is built that duplicates an existing system.

## REUSE / EXTEND / BUILD
| Area | Decision |
|---|---|
| Page title, headings, main text, canonical | REUSE `SEO_PageFacts` via `IContentAnalysisRepository.LoadPagesAsync` (tenant + website + audit filtered through `crawl_jobs`). |
| Content similarity | REUSE `ContentText.Shingles/Jaccard` (DG-ON-006); page type via `ContentPageFactory`. |
| Audit run | REUSE `crawl_jobs` (`auditId` = crawl job id). |
| Run queue / worker | EXTEND the DG-ON-006 pattern (filtered unique active-run index, `UPDLOCK, READPAST` claim + lease, `Enabled` flag). No new scheduler. |
| Create Fix Task | REUSE `seo_findings` (fingerprint upsert) + Fix Center review mark (`IFixCenterService.UpsertReviewMarkAsync`). No task table exists, none is added. |
| Thresholds | EXTEND options pattern: `CannibalizationOptions` (`Analysis:Cannibalization`). |
| Keyword library, mappings, history, candidates, runs | BUILD in `V039__keyword_mapping_cannibalization.sql` (6 tables, all additive/idempotent). |
| Keyword metrics / rank data | PORT only (`IKeywordMetricsProvider`); the registered `NullKeywordMetricsProvider` returns nothing, so every metric is `available: false` and null. No provider or rank-tracking job is created, nothing is estimated. |
| EF Core migration | NOT USED: the repo uses Dapper + embedded T-SQL (CLAUDE.md rule 6). |

## Endpoints (`/api/v1/websites/{websiteId}/...`)
Mappings (`keyword-mappings`): `GET summary`, `GET search?q=`, `GET history`, `GET` (list), `GET {mappingId}`, `POST` (201), `PUT {mappingId}`, `DELETE {mappingId}` (archives).
Candidates (`cannibalization`): `POST analyze` (202, body `{auditId}`), `GET` (list), `GET {candidateId}`, `GET {candidateId}/evidence`, `PATCH {candidateId}/status` (body `{status?, notes?}`), `POST {candidateId}/fix-task`.
Paging query is `pageNumber`/`pageSize` (max 100). Candidate filters: `search, status, intent, impact, minSimilarity, maxSimilarity, auditId, sortBy, sortDirection`.
Route decision (Q4): mappings are website-level (a mapping is not tied to one audit); the audit enters through `analyze` (body), `summary?auditId=` (default: latest completed audit) and the `auditId` candidate filter.

## Rules enforced
- One active primary per page and website (filtered unique index + service check, 409); no duplicate active page/keyword (unique index, 409); keywords unique per organization (case-insensitive) and reused.
- Page URL must be an http(s) URL on the website's host (relative `/path` accepted); stored normalized (no fragment, no trailing slash).
- Mapping change + history row in one transaction (`seo_keyword_mapping_history`); candidate change + history in one transaction (`seo_keyword_cannibalization_history`).
- Candidate statuses: Open, InReview, Accepted, Dismissed, Resolved. Allowed: Open→InReview/Accepted/Dismissed; InReview→Open/Accepted/Dismissed; Accepted→InReview/Dismissed/Resolved; Dismissed→Open; Resolved→Open. A candidate not detected by the latest successful run is auto-resolved (history `AutoResolved`); a Resolved one detected again is reopened. UI mapping: Mark as Reviewed = Accepted, Ignore This Run = Dismissed.
- Default candidate list and dashboard count both exclude Resolved (`status=All` lists everything), so counts match the lists. Mapping list and counts both use Active mappings by default.

## Detection (advisory only)
Starting point: a keyword with several pages where at least one is primary. Duplicate primaries are always reported; a primary/secondary overlap needs at least one supporting signal. Signals (weights feed impact; thresholds in options): duplicate primary (2) / primary-secondary overlap (1), shared search intent (1), content overlap ≥ `ContentSimilarityThreshold` (2), title/heading words (1), several ranking URLs from an authorized provider (2). Impact Low/Medium/High from `MediumImpactScore` (3) and `HighImpactScore` (5). No keyword density, nothing is merged, no canonical or content is changed. Search intent is a rule-based heuristic and is `null` when unsure. Every response carries `label: "Potential candidate"` and a limitations text.

## Configuration (`Analysis:Cannibalization`, all optional)
`Enabled, PollIntervalSeconds, LeaseSeconds, MaxAttempts (3), MaxMappings, MaxPages, MaxCandidates, MaxPagesPerKeyword, MinWordsForSimilarity, ContentSimilarityThreshold (0.5), MediumImpactScore, HighImpactScore`. No secrets involved.

## Background processing
Analysis is computed fully in memory first and persisted afterwards, so a failed run never overwrites earlier results. Transient failure: run goes back to Pending until `MaxAttempts`, then Failed (`ANALYSIS_FAILED`). Permanent: too many mappings → Failed (`ANALYSIS_REJECTED`). An abandoned Running run is reclaimed after `LeaseSeconds`. Provider failure only drops rank data.

## Deployment / rollback
Deploy: ship code; V039 runs on startup (additive). Rollback: `Analysis:Cannibalization:Enabled=false` (API still queues, nothing processed). V039 can stay applied. Manual staging checks: apply V039, create mappings, run an analysis for a completed audit, compare `summary` counts with the lists, check logs for failed runs.

## Known limitations / decisions to confirm
- No metrics/rank provider is integrated: volume, difficulty, position, ranking URLs and history are always unavailable until a provider is wired behind `IKeywordMetricsProvider`.
- Fix task = Fix Center review mark on a `seo_findings` row (`KEYWORD-CANNIBALIZATION`); there is no Fix Center guidance template for this rule code yet.
- No entitlement/plan limit was added (no keyword feature code exists); the DG-ON-016 "keyword mappings" meter is not wired.
- Mapping history is one row per mapping change (previous/new keyword and role); a page's full previous/new secondary list is reconstructed from the rows.
- No DB, worker-loop or HTTP integration tests exist in the repo harness; tests cover services, engine and migration text only.
