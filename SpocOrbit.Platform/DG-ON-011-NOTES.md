# DG-ON-011 / BE-ON-011 - Page Optimization Recommendations and AI Assistance

Backend only. Nothing here was built, run or deployed by the author: see "Not validated".

## Contract decision
The first backend cut followed the story's route table (`/api/v1/on-page-seo/recommendations`). The frontend (`SpocOrbit-web/src/api/recommendationsApi.ts`,
`src/types/recommendations.ts`) had been written against an assumed website-scoped contract, and every call returned 404. The backend was aligned to the
frontend (decision recorded in the conversation): routes, parameter names, enum values and response shapes now match `types/recommendations.ts`.
Base route: `api/v1/websites/{websiteId}/recommendations` (same convention as Cannibalization, Metadata, Content).

## Reused vs new
| Need | Decision |
|---|---|
| Website / crawl / page / findings / page facts | Reused (`websites`, `crawl_jobs`, `crawl_pages`, `seo_findings`, `SEO_PageFacts`); read-only, filtered by `organization_id`/`website_id` (crawl pages via `crawl_jobs`). |
| `fix_recommendations` | **Not reused**: it is the Fix Center per-finding code-fix cache. V040 only added an index to it. |
| Fix Task | Reused `IFixCenterService.UpsertReviewMarkAsync` for the first linked finding (`createFixTask`); a Fix Center refusal never fails the recommendation action. |
| Billing / usage | Reused `IEntitlementService`; new monthly feature code `onpage_ai_credits`. |
| AI provider | Reused the existing OpenAI-compatible settings (`SeoAi`). New port `IRecommendationAiClient`; `ISeoCopyAssistant` is untouched. |
| Authorization | `OrgMember` (reads, create, edit, review, complete, copy) / `OrgAdmin` (approve, dismiss, delete, bulk, settings PUT). Approving/dismissing via the edit form is also admin-only. |

## Schema
`V041__recommendations.sql` (tables, indexes, plan feature seed) and `V042__recommendation_contract_alignment.sql` (title widened to 500, `ai_suggestion_json`,
`allowed_models_json`, and the type/source check constraints widened for `TitleMeta`, `Other`, `RuleAndAi`, `Manual`; legacy values stay valid). V042 is the one
place a constraint is dropped and re-added; each swap is guarded and runs once. Never edit an applied script. Deletion is soft (`deleted_at`); nothing cascades.

## Endpoints (`api/v1/websites/{websiteId}/recommendations`)
GET `overview?auditId`, GET list (`pageNumber`, `pageSize`, `auditId`, `search`, `type`, `priority`, `status`, `source`, `dateFrom`, `dateTo`, `sortBy`, `sortDirection`),
GET `export` (CSV), GET `evidence?pageUrl&auditId`, POST create, GET/PUT/DELETE `{id}`, POST `generate-rules {auditId}`, POST `{id}/approve|dismiss|review|complete|copy`,
POST `bulk-actions`, GET `{id}/evidence|related-issues|activity|versions|versions/{versionId}`, POST `{id}/versions/compare`, POST `{id}/versions/{versionId}/restore`,
POST `ai/generate` (optional `Idempotency-Key` header), POST `{id}/ai/explain`, GET `ai/usage`, GET `ai/usage/history`, GET/PUT `settings`.

## Behaviour notes
- Types: `TitleMeta` (title + meta description together), `HeadingOutline`, `ContentBrief`, `FaqIdeas`, `InternalLinks`, `Other`. Sources: `Rule`, `Ai`, `RuleAndAi`, `Manual`; the server decides the source (clients cannot create `Rule`).
- Allowed actions/statuses are computed on the server from status and role (`RecommendationContract`); the UI only shows what is sent.
- Status machine: Pending -> InReview/Approved/Dismissed; InReview -> Pending/Approved/Dismissed; Approved -> InReview/Completed; Dismissed -> Pending; Completed terminal. 409 otherwise. New records start Pending/InReview only.
- Edit is limited to Pending/InReview; delete to Pending/Dismissed (soft). Concurrency: optimistic `current_version` (a concurrent writer gets 409).
- Every record change + its version + audit row is one SQL transaction; versions are append-only; restore appends a new version.
- Create/AI take a page URL (not a page id); it must be on the website's domain, and is linked to the crawled page when one exists.
- AI: constant system prompt; crawled/user text only in delimited, cleaned, capped data blocks; no tools; strict JSON schema, sanitization, same-site link check. Failed, invalid, cancelled or retried (same key) generations are not charged. Saved AI text is sanitized plain text. Prompts/page text are never logged.
- Performance metrics: no provider is integrated; `performanceMetrics` is an empty list (never zero values).
- Overview `aiUsage` is null when the organization hides AI usage (setting) .
- Credit cost per generation is code (`AiCreditCosts`); allowances live in `plan_features` (Free off, then 200 / 1000 / 5000 per month - product assumption).

## Configuration (no appsettings change was made)
Optional section `RecommendationAi` (all defaulted). AI stays off until `SeoAi:Enabled`, `BaseUrl` and `Model` are set; the key goes in user-secrets/env (`SeoAi__ApiKey`).

## Rollback / disable
Disable AI: `SeoAi__Enabled=false`. Disable rule generation per organization in the settings. Rollback: deploy the previous build; V041/V042 are additive/widening, so the extra tables and columns are simply unused.

## Not validated / open items
No build, test run, staging or Key Vault validation was performed. Open: plan limits and credit costs, provider model list, DB-backed tests do not exist in this repo.
Closed by GAP-31 (see `GAP-31-NOTES.md`): `Idempotency-Key` on create/bulk/restore/generate-rules, the `tag` list/export filter, and `expectedImpact`.
