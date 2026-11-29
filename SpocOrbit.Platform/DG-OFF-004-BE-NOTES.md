# DG-OFF-004 — BE notes

Website & competitor intelligence. Routes: `/api/v1/websites/{websiteId}/off-page/{competitor-intelligence|competitors|competitor-analyses|competitor-comparison|competitor-link-gaps}` (OrgMember reads, OrgAdmin writes).

## Added
- `V060__competitor_intelligence.sql` (V058/V059 untouched): `off_page_competitors`, `off_page_competitor_analysis` (lease/idempotency like V059 runs), `off_page_competitor_domains` (evidence for common/competitor-only sets), `off_page_competitor_link_gaps`, and `industry` / `topics_json` on `off_page_website_settings`. No cascade deletes; competitors are archived, never deleted.
- Domain `CompetitorValues`, `CompetitorOptions` (`OffPage:Competitors`), pure `CompetitorDomain` (the one normalizer), `CompetitorLogic` (set math, bounded scores with explanations, topic words), `CompetitorAiContract` (prompts + strict output validators).
- Services `CompetitorService`, `CompetitorAnalysisService`, `CompetitorExecutionService`, `CompetitorAiGateway`; Dapper repositories; 7 commands + 11 queries; `OffPageCompetitorsController`; `CompetitorAnalysisWorker` (`OffPage:Competitors:Runner:Enabled`).

## How evidence works (no external SEO provider)
- The app has no inbound-link source. A referring domain is the domain of a **discovered, crawled page (DG-OFF-002) whose stored outbound links include the competitor**. Only the first 50 outbound links per page are stored, so every comparison carries a coverage note and is never exhaustive.
- The target baseline is DG-OFF-003: only `active` backlinks are verified. If the website has no backlink records the baseline is unavailable: common / competitor-only / target-only counts stay null and each gap is flagged `needs_validation`. A domain whose backlink exists but is unverified is also flagged.
- Gaps are re-checked on every run: a gap becomes `acquired` only when a verified (active) backlink from that domain exists. The API can set only discovered / qualified / dismissed / in_progress. A refresh keeps the user's earlier decision for the same domain.
- Traffic, organic keywords and authority are always null (no supported internal source); `metricSources` says so.

## AI
- Existing `IRecommendationAiClient` only. Credits (`onpage_ai_credits`) are checked before and recorded only after the output passes strict validation (known members only, markup stripped, domains must come from the supplied list). Disabled, timeout, limit reached or invalid output never charges and never fails an analysis.
- Suggestions are read-only and labelled "needs review"; adding one is a normal add-competitor call.

## Deviations from the approved plan
- Analysis uses discovery evidence that already exists and does **not** start a competitor crawl itself (no outbound fetch, so no new SSRF surface). With no discovered pages the analysis fails with `no_evidence`; with none of the competitor's pages, content analyses finish `partially_completed`.
- `website-profile/analyze` runs one AI call inline (bounded by the AI client timeout) instead of queuing; the profile update is not a long job.
- Added a fourth table (`off_page_competitor_domains`) so common domains have stored evidence.
- Gap `suggested_target_url` is not populated (no target-page matching in R1). Keyword analysis derives words from competitor page titles/headings only.
- Not metered per item (gated by `offpage_seo` like DG-OFF-001..003); `OffPageService` capability flag `competitor_analysis` left as `not_available`.
- Frontend (Competitor Intelligence tab) is not part of this change.
- Nothing was built or run (per instruction): compile and run `dotnet test` before merging.

## UI contract (added after the frontend was built against an assumed API)
The frontend (`SpocOrbit-web` `competitorApi.ts`, `types/competitor.ts`) calls `/api/v1/websites/{id}/off-page/competitor-intelligence/*`. The backend now serves that contract through `OffPageCompetitorIntelligenceController` and `CompetitorIntelService`, a thin facade over the existing services; the story routes in `OffPageCompetitorsController` stay as they were (only its duplicate `competitor-intelligence/overview` action was removed).
- `V061` adds `industry` on competitors, link evidence columns on the referring-domain table, `off_page_competitor_settings` and `off_page_competitor_suggestion_dismissals` (V060 is not edited).
- Vocabulary mapped in the facade: gap status `open` = stored `discovered`; analysis types `full` / `backlinks` / `topics` = `full` / `link_gap` / `content`; sources `ai_suggestion` / `discovery` / `search` = `ai_suggested` / `internal_research` / `other`; the competitor description is the stored notes.
- Link gaps are one row per referring domain across competitors; a status change applies to every competitor's gap for that domain. `verifiedBacklinkId` is returned only for an acquired gap that has a verified DG-OFF-003 backlink.
- `POST analyses` queues one analysis per selected competitor (every active one when none is selected; `scope = all` also includes inactive) and returns the first. `analysisId` on `comparison` is accepted but ignored (only the latest stored results are compared).
- Settings: the scope, the AI-summary switch and a **scheduled refresh** (the worker queues a full analysis for already-analyzed active competitors once the interval has elapsed; it does not re-check the plan entitlement).
- Suggestions: `GET suggestions` is discovery research only; AI re-ranking is opt-in with `?useAi=true` because it is metered. Dismissals are stored per website.
- Not supported by the stored data: competitor `sort` is ignored; gap/competitor names in grouped rows fall back to the domain; `analysis.pagesAnalyzed` is the competitor's discovered pages.
