# DG-OFF-005 (BE-OFF-005) - Backlink Quality Scoring Engine - backend notes

## Schema reconciliation (V062 + V063)
The story's schema was added as `V062__Backlink_Quality_Scoring_Database_Schema.sql` and is the approved base (not edited). `V063__backlink_quality_scoring.sql` only adds to it:
nullable `rule_set_version` / `algorithm_version` on scores and history, `run_id` on history, the `off_page_quality_runs` queue, unique rule-version indexes and the seeded v1 rules.
Mapping to the V062 vocabulary: engine status `scored` is persisted/returned as `completed` (`partial`, `not_scored` unchanged); `scoring_version` = 1 (algorithm generation) and the rule-set
fingerprint is in `rule_set_version`; V062 `scoring_method` only allows generic types, so the evaluator name is stored in `configuration_json` -> `evaluator` (API field `scoringMethod` is the
evaluator); outbound-pattern rules use category `other`; history event `corrected` is `score_corrected`.

Nothing was built or run for this ticket (instruction: no builds, no tests, no config changes). Review the compile state and run the new tests before merging.

## Adaptation to the repository
Story text says MVC / EF Core / `/api/websites/...`; the repo is Dapper + MediatR + `/api/v1`. Routes are under `/api/v1/websites/{websiteId}/off-page/quality/...`.

## Evidence sources (actually used; nothing assumed)
| Scoring input | Source |
|---|---|
| link type / rel semantics | `off_page_backlinks.link_type` (DG-OFF-003) |
| placement | `off_page_backlinks.placement_type` |
| source HTTP status | `off_page_backlinks.source_http_status` |
| canonical | `off_page_backlinks.source_canonical_url` |
| anchor / image alt | `anchor_text`, `image_alt_text`, `is_image_link` |
| freshness | `off_page_backlinks.last_checked_at`; latest finished `off_page_backlink_checks.id` is the evidence reference |
| eligibility | `off_page_backlinks.status` in (`active`, `redirected`) |
| robots/noindex, outbound count, topic, source-page quality | **not stored anywhere yet** -> always `unavailable` (rules exist and activate when evidence is supplied) |
| traffic / authority / ranking | never used, never invented (dashboard returns `unavailableMetrics`) |

## Algorithm `backlink-quality-v1` (see `BacklinkQualityEngine`)
- Quality rules = every category except `spam_risk`; weights normalised over the **evaluated** weight; confidence = evaluated weight / total weight x 100 (x0.7 when stale > 30 days). Score and confidence are separate.
- Required rules (seed: link attributes, editorial placement, source HTTP status) must be evaluated, else `not_scored` with a reason (never 0). Confidence >= 50 -> `completed` (scored), else `partial`.
- 5xx/408/429 are `unavailable` (temporary failure is never low quality or spam).
- Spam risk (higher = worse) multiplies the base score by `1 - risk/100 x maxPenaltyPct/100` (default 40): it can only lower the score. Spam uses risk-only signals (outbound excess, noindex); placement/attributes are scored once by their own rules.
- Rounding: 2 decimals, `MidpointRounding.AwayFromZero`, applied once per value. Grade bands (inclusive lower bound, single source `BacklinkQualityEngine.GradeBands`, returned by the API): A 80, B 70, C 50, D 30, F 0; A-B high, C medium, D-F low. Risk bands: low <= 33, medium <= 66, high. Relevance filter bands: high >= 70, medium >= 50, low.
- Seed weights (V063, the only place): link attributes 10, editorial 20, HTTP 10, indexability 10, anchor 5, outbound 10, topical relevance 20, source quality 15 (=100); spam rule weight 0 (multiplier).

## Lifecycle
- Queue: `POST .../quality/score` (selected ids or whole website, 202, `Idempotency-Key`), `POST .../scores/{id}/recalculate`. One queued/running run per website (unique index) prevents duplicate concurrent scoring; 409 otherwise.
- Worker `QualityScoringWorker` (`OffPage:Quality:Runner:Enabled`): requeues stale runs, queues due runs (no score, `next_reassessment_at` passed, or backlink re-verified after its score = evidence change), claims one run (`UPDLOCK, READPAST`), scores each backlink, never throws. Re-scoring is idempotent (upsert per backlink).
- Current score + history row are written in one SQL transaction (`SaveScoreAsync`). History is insert-only in the application. Automatic passes with no change refresh the current row without a history row.
- Rule changes (create / new version / enable-disable of organization rules) queue a website-level `rule_change` run for the website the change was made from.

## Deviations / limits (for review)
1. Evidence-change rescoring is detected by the worker (backlink `last_checked_at` newer than the score) instead of a hook in the DG-OFF-003 check-apply path, so DG-OFF-003 code is untouched.
2. Rule changes only queue a rescore for the originating website; other websites of the organization are rescored at their next scheduled reassessment (14 days).
3. Stale evidence is flagged (confidence x0.7, warning, reassessed after 1 day) but no verification check is auto-queued; use the existing DG-OFF-003 check queue.
4. System rules cannot be changed through the API (403); there is no platform-admin role in the repo. An organization rule with a system code overrides it for that organization only.
5. Scoring is gated by `offpage_seo`, not metered (DG-OFF-003/004 precedent). No AI is used in v1.
6. Because topic/source/outbound/robots evidence does not exist yet, most scores are `scored` at confidence 55 or `partial`; this is intentional and reported, not hidden.
7. `QualityOptions` has no appsettings section (config untouched); defaults apply. Bind `OffPage:Quality` / `OffPage:Quality:Runner` to override.
8. Not covered by automated tests (no SQL Server harness): the Dapper SQL, the transaction atomicity, migration V062 and the dashboard SQL aggregates.

## Frontend contract (hand-copied types needed later)
DTOs: `QualityDashboardDto`, `QualityScoreDto`, `QualityScoreDetailDto`, `QualityRulesDto`, `QualityRunDto`, `QualityHistoryDto` in `Application/Models/OffPage/QualityModels.cs`. Camel-case JSON, string statuses.

## UI contract (SpocOrbit-web `types/backlinkQuality.ts`, `api/backlinkQualityApi.ts`)
The frontend was built against an assumed contract; the backend now serves it (DG-OFF-004 precedent: facade `BacklinkQualityUiService` + pure `QualityUiMapper`), so the frontend needs no change.
Same routes serve both: story routes stay (`POST /score`, `GET /executions/{id}`, `PUT /rules/{id}`, `PATCH /rules/{id}/status`, `/scores/{id}/history`, `/backlinks/{id}/...`) next to the UI routes
(`POST /runs`, `POST /runs/preview`, `GET /runs/{id}`, `GET /rules/{id}`, `POST /rules/{id}/versions`, `PUT /rules/{id}/status`, `GET /history`, `GET /history/{changeId}`).
Mapping decisions: score `state` = scored | partial | stale (reassessment overdue) | not_scored (`ineligible` backlinks are never listed); `scoringVersion` = rule-set fingerprint (same value as `model.version`);
rule `version` = `v<n>`; `weight` = nominal weight, `contribution` = score x applied weight; spam rule is `kind: risk`; unavailable evidence -> component `unavailable`, evidence `unknown`;
`allowedActions` only for custom rules and only for owner/admin; recalculate accepts the UI's backlink id as well as a score id; a rule saved without `config` reuses the previous version's (or the system rule's) config for the same evaluator.
Not determined (returned null, shown as "Unavailable"): dashboard `kpis.change`, preview `staleEvidence` / `missingEvidence`. `filtered` run scope and rule `effectiveFrom` scheduling are not supported (scope validated; effectiveFrom ignored, new versions are effective immediately).
