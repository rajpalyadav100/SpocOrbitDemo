# DG-OFF-009 / BE-OFF-009 — AI Content and Linkable Asset Generator (backend notes)

## Decisions (plan defaults; open questions were not answered)
- Migration is **V071__content_assets_reconcile.sql** (V070 was already taken by Campaign Management). V068 is untouched. V071 adds brief/fact-check/tags/publication columns, version hash/word count/parent/idempotency key, widened type/status checks, a version-immutability trigger and one-open-review-per-version.
- Sources and fact-check live in JSON columns on the asset (`source_evidence_json`, `fact_check_json`); the brief in `brief_json`. No new tables.
- Metering reuses `onpage_ai_credits` via `ContentAiGateway` (same cost/temperature as strategy). Prompt version `off-content-prompt-1.0`.
- Body format: markdown or plain text only (no sanitizer exists; script-capable markup is rejected via `ContentSafetyGuard`).
- Generation is synchronous (no run table/worker); idempotent per `Idempotency-Key` (unique `(asset_id, idempotency_key)`). Failed or invalid output creates nothing and is not charged.
- Export returns content in the API payload (markdown/text); it never changes publication status. Export is audited.
- Autosave updates the current draft in place (base version id + checksum guard); explicit save, restore and generation create immutable versions; saving over a non-draft version creates a new draft, so approval is never inherited.
- Review: reviewer is an org member, not the submitter/author; only the assigned reviewer decides. Approval sets `approved_version_id` to exactly that version.
- Publication: manual confirmation only, requires the approved version to be current; never creates or reports a backlink (DG-OFF-003 is authoritative).

## Not implemented (deferred)
Separate brief PUT (brief is edited through the asset update), review comments/annotations, DOCX/PDF/HTML export, file evidence upload, CMS publishing, retention/legal-hold behaviour, generation-failure metrics (failures are not persisted), dashboard SQL and Dapper repositories are untested (no SQL harness).
