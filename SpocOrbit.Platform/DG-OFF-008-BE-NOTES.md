# DG-OFF-008 (BE-OFF-008) - AI Outreach and Prospect CRM: backend notes

## Scope of this delivery (phases 1-3 of the approved plan)
Prospect CRM foundation, contacts, notes/timeline, the suppression list and the pre-send compliance gate. **Nothing in this delivery sends mail.**

Not delivered (deferred, each needs the decisions listed under "Open decisions"): DG-OFF-007 opportunity import, AI draft generation, approval/send/schedule/retry, provider webhooks and reply
classification, the dashboard send and response figures, outreach configuration, compliance-events endpoint, CSV import, the SPA.

## Adaptations to the repository
- Story says EF Core / `/api/websites/...`; the repository is Dapper + MediatR and `/api/v1/websites/{websiteId}/off-page/...`.
- Migration is **V069** (V068 was already taken by `AI_Content_and_Linkable_Assets`). V066 (the five tables) is not edited.
- Plan gate is `FeatureCodes.OffPageSeo` (unmetered, like DG-OFF-003/005/007). No new feature code or plan seed: no product limit exists for CRM records yet.
- The SPA folder is `SpocOrbit-web` (the root CLAUDE.md still says `devgrowth-web`).

## V069 (forward-only, idempotent)
- Replaces `CK_offpage_prospects_status` with the single status model below (V066 draft values are mapped; nothing wrote to the table before).
- Contacts: `contact_source_type`, `last_verified_at`, `verification_method`; unique active email per prospect.
- Suppression: `revoked_at`, `revoked_by`, `revoke_reason`; one active row per (organization, type, hash, scope, website).
- Prospects: one non-archived prospect per (organization, website, normalized domain).
- Unique indexes are created only when no duplicates exist (the script never fails on data).

## Status model
new, qualified, in_outreach, follow_up, replied, positive, not_interested, converted, do_not_contact, unsubscribed, invalid, archived. Transitions: `ProspectStatuses.CanTransition`.
- `converted` is reserved for a verified DG-OFF-003 backlink (not settable through the API).
- `do_not_contact` / `unsubscribed` come only from suppressing a contact (never from the status route). From those, `invalid` and `converted`, only `archived` is reachable.
- Prospect status is not a message delivery status and not a backlink verification status.

## Rules implemented
- Tenant id only from `ICurrentUser.OrganizationId`; website verified for the org first (404); every query filters organization and website. Another tenant's prospect/contact/suppression is 404.
- Prospect dedupe: normalized domain per website (409). Contact dedupe: normalized email across the website's active contacts (409).
- Normalization (`OutreachNormalizer`): email trimmed and lower-cased as a whole (over-matching is the safe direction for suppression); domain = host without `www.`; SHA-256 of the normalized value is the lookup hash.
- Contacts: source types manual / public_website / import only; a public source needs its page URL; source date is stored; a contact is never marked verified (no verification provider exists); changing the email resets verification.
- One active primary contact per prospect (unique index + transactional swap); a suppressed contact cannot be primary.
- Suppression: org-wide rows apply to every website and override website rows; expiry only for manual/other reasons; revoke = owner, reason required, row kept with actor/time/reason.
  **unsubscribe, opt_out, complaint and legal are not revocable through the API (403)**: they need documented permission and policy approval outside the API. Conservative default pending policy sign-off.
- Compliance gate (`IOutreachComplianceService`): blocks on outreach-blocking prospect status, inactive/do-not-contact/opted-out/invalid contact, missing address, or any active unexpired suppression
  (email or domain, org-wide or this website). Read-only; every future send path (approval, schedule, queue, final pre-provider check, retry) must call it.
- Activities are append-only (no update/delete). Audit events (`off_page_audit_events`) carry the event type only; activity summaries and logs never contain email addresses.

## Endpoints (`/api/v1/websites/{websiteId}/off-page/...`; reads OrgMember, writes OrgAdmin, revoke OrgOwner)
`GET/POST prospects`, `GET/PUT prospects/{id}`, `PATCH prospects/{id}/status|priority|assignment`, `POST prospects/{id}/archive`, `GET/POST prospects/{id}/contacts`,
`PUT prospects/{id}/contacts/{cid}`, `PATCH .../contacts/{cid}/primary`, `POST .../contacts/{cid}/suppress`, `GET prospects/{id}/activities`, `POST prospects/{id}/notes`,
`GET/POST suppression-list`, `POST suppression-list/{id}/revoke`.
Not exposed: contact `verify` (no verification provider is configured), `PUT suppression-list/{id}` (no permitted field change defined).

## Breaking-change check
Additive only: new routes, new tables' columns/indexes, new `IServiceContainer` members (only `ServiceContainer` implements it). No existing contract changed. The status CHECK replacement is the only change to V066 behaviour.

## Open decisions (carried from the plan)
1. Per-tenant sender: only the platform-level Postmark `IEmailSender` exists (fixed From). Sending needs a decision (Reply-To via Postmark vs a sender-identity port) and a `List-Unsubscribe` capability.
2. DG-OFF-007 has no Dapper repository / DI registration yet, so opportunity import was not built.
3. Follow-ups: DECIDED (product owner) - one new table `off_page_follow_ups` (V079). Scheduling only; automated sending of a due follow-up still needs the sender decision (1) and a compliant pre-approved automation policy.
4. Revocation policy for protected reasons (above), data retention/anonymization, encryption at rest for contact data.

## Verification not performed in this session
Build, tests and migration execution were deliberately not run (per instruction). The Dapper SQL and V069 have no automated tests (no SQL Server harness in the repo); run V069 twice against a scratch database to prove idempotency.

## Follow-ups (added after the first delivery)
- Table `off_page_follow_ups` (V079): composite FKs to prospects/contacts (tenant integrity), story status set, one **planned** follow-up per prospect (filtered unique index). The prospect's `next_follow_up_at` is refreshed in the same transaction as every change.
- Endpoints (`/api/v1/websites/{websiteId}/off-page/...`; reads OrgMember, writes OrgAdmin): `GET follow-ups` (search, status, due, paging), `POST prospects/{id}/follow-ups`, `PUT follow-ups/{id}`, `POST follow-ups/{id}/cancel`, `POST follow-ups/{id}/complete`.
- API status vocabulary (SPA contract): `pending`, `overdue` (planned and past due), `completed`, `cancelled`, `blocked`. A planned follow-up past due is never reported as sent.
- Creating or rescheduling is refused (409, reason codes only) when the prospect is in an outreach-blocking status or the contact fails `IOutreachComplianceService`; a contact of another prospect/website/tenant is 404. Whatever later sends a follow-up must evaluate the gate again at send time.
- Dashboard `followUpsDue` = planned follow-ups due before the end of today (UTC), `followUpsOverdue` = planned and already past due.
- Not built: reminder time distinct from due time, automatic sending, the "queued/sent/skipped/failed" lifecycle (the CHECK allows them for later).

## Website activity feed and settings (added after follow-ups)
- `GET /api/v1/websites/{id}/off-page/activities` (OrgMember): the append-only activity timeline across the website's prospects (search, type, from, paging). Read-only. `subject` is null until outreach messages exist.
- Settings: table `off_page_outreach_settings` (V080; one row per website, created with defaults on first read, `row_version` is the ETag - same pattern as `off_page_roi_settings`).
  `GET /api/v1/websites/{id}/off-page/outreach/settings` (OrgMember) and `PUT` (OrgAdmin). PUT needs the current ETag in `If-Match` (428 without it, 412 when stale).
  Fields: default from email, daily send limit (1-1000; the cap is `OutreachSettingsService.MaxDailySendLimit` and a CHECK constraint), AI drafts, auto schedule follow-ups, track replies.
  **These are stored preferences only**: none of them is applied yet. The default from email is not used by any provider (the platform sender has a fixed From address), the daily limit is not enforced
  until sending exists, and "auto schedule follow-ups" never sends. Audit events record the changed field names only.
- This is a second new table beyond the five V066 tables and `off_page_follow_ups`; it was added to give the Settings screen a store, following the existing ROI-settings precedent.
