# GAP-31 - Close the open items in AI recommendations (BE + FE)

Closes three open items from `DG-ON-011-NOTES.md`. Nothing was built or run by the author (no `dotnet build/test`, no `npm run build`).

## Idempotency-Key on recommendation writes
- Routes: POST `recommendations` (create), `bulk-actions`, `{id}/versions/{versionId}/restore`, `generate-rules` read the optional `Idempotency-Key` header
  (create also accepts `idempotencyKey` in the body, like `ai/generate`). The frontend already sent the header; no FE change was needed.
- Store: `V097__recommendation_request_idempotency.sql` -> `seo_recommendation_requests`, unique `(organization_id, operation, idempotency_key)`.
  The AI usage log was not reused (it is the credit ledger).
- Behaviour (`RecommendationService.RunIdempotentAsync`): the key is claimed BEFORE the write, so two concurrent requests with one key never both write.
  Same key + same payload -> the stored response is replayed. Same key + different payload -> 409. Key still in flight -> 409; a claim unfinished for
  5 minutes (crashed request) is taken over. A failed write releases the claim so a corrected retry can run. No key -> unchanged behaviour.
- The payload hash includes the website id; keys are scoped per organization and operation, so nothing replays across tenants or websites.
- A replay returns the response as it was stored (later edits are not reflected); allowed actions are recomputed for the caller's current role.

## Tag filter
- GET list and GET export take `tag` (max 40, trimmed, blank = none). SQL: `EXISTS (SELECT 1 FROM OPENJSON(r.tags_json) ...)`; matching is case-insensitive
  under the default `*_CI_*` collation (assumption). Not indexable; fine at per-website volumes.
- FE: `RecListParams.tag`, URL param `tag`, a "Filter by tag" box in the list (also used by the CSV export, which shares the filters).

## expectedImpact
- Filled in (not removed): derived from the highest linked finding severity and, for rule recommendations, the number of pages of the audit with the same
  rule (`affectedPageCount`, now stored in `evidence_json` at rule generation). Factual text, no promised numbers (`RecommendationRuleMapper.ExpectedImpact`).
- No linked finding (manual/AI-only) -> null, and the UI keeps hiding the field. Rule records generated before GAP-31 get severity-only text.

## Rollback
Deploy the previous build; V097 is additive, so the table is simply unused.
