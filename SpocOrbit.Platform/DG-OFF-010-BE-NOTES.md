# DG-OFF-010 / BE-OFF-010 — Campaign Management and Human Approval (backend notes)

## What was built
- **Tables**: the four V070 tables are used as deployed (V072 is a byte-identical duplicate; neither is edited). `V073__campaign_reconcile.sql` adds only: one active item per source per campaign (3 filtered unique indexes), one open approval per campaign / item and unique approval rounds, and a trigger that makes the reviewed snapshot (`approved_snapshot_json`) immutable and approvals undeletable.
- **Layers**: `Domain/OffPage/CampaignValues.cs`; `Application/Models/OffPage/CampaignModels.cs`; `Ports/In/ICampaignServices.cs`; `Ports/Out/ICampaignRepositories.cs`; `Campaigns/CampaignMapping.cs` + `CampaignSupport.cs`; `Services/Campaign{,Item,Approval}Service.cs`; 12 command and 11 query folders; `Infrastructure/Repositories/CampaignRepositories.cs`; `OffPageCampaignsController` and `OffPageCampaignApprovalsController`.
- **Routes** (all `/api/v1/websites/{websiteId}/off-page/...`): `campaigns` (dashboard, summary, performance, CRUD, submit-approval, start/pause/resume/cancel/complete/archive, goals/budget/limits, items incl. bulk-add/status/assignment/remove, activities, performance, report) and `campaign-approvals` (list, get, approve, reject, request-changes, withdraw). `summary` is an alias of `dashboard`. No export route: no off-page export infrastructure exists.

## Rules enforced
- Tenant: website verified for the JWT organization first (404); every query filters organization and website. Upstream opportunity / prospect / content-asset ids are looked up with the same organization and website (404 otherwise) and only referenced, never copied.
- Updates need `If-Match` (428 missing, 412 stale). Status transitions are conditional on status and row version (409).
- **Approval**: single reviewer (sequential/parallel approval is not representable in the schema). Reviewer must be an Admin/Owner and not the submitter; only the assigned reviewer decides; only the submitter withdraws; a decision is final. Submit stores a snapshot plus a SHA-256 of the reviewed state; approval is applied only if the live state still hashes to it.
- **Re-approval**: a material edit (type, dates, timezone, goals, budget proposal/currency, limits, items added/removed, item cost/target) of an Approved/Scheduled campaign returns it to Draft and cancels the approved round (snapshot kept). A campaign awaiting approval cannot be edited; a running campaign's scope cannot be edited.
- **Budget**: kept in `settings_json` as exact `decimal`s with an ISO currency. The approved cap is set only by an approved campaign decision (= the reviewed proposal). Committed amounts need an approved cap and cannot exceed it; approving a costed item reserves its estimate inside the decision transaction guarded by the campaign row version (two approvals cannot share headroom). Committed / actual are manual records. Remaining = cap − max(committed, actual); variance = actual − committed.
- **Paid / partnership**: partnership items, placements in a paid campaign and any item with a cost estimate cannot be started or completed without an approved item request.
- **No inference**: adding an item never marks anything sent, published or acquired. A content-asset item completes only when DG-OFF-009 reports the asset `published`. Backlinks count only when an item result of type `VerifiedBacklink` references an `active` DG-OFF-003 backlink.
- **Audit**: sensitive changes write `off_page_audit_events` (event type + campaign id only) and every change appends `off_page_campaign_activities`.

## Performance metrics (read-only, `CampaignMetricsRepository`)
Each metric names its source and denominator; a metric without authoritative data is `available:false` with a reason, never zero. Outreach counts come from DG-OFF-008 messages whose `campaign_id` is this campaign (sent = outbound sent/delivered/replied, delivered, failed, replies = inbound). The date range limits message creation and publication time. ROI / referral leads are always unavailable (no analytics or CRM integration). Cost per result needs a recorded actual amount and at least one confirmed publication.

## Limitations / decisions for review
1. No worker: Scheduled → Active is a manual `start`. Upstream events are read at query time, so there is no ingestion to make idempotent.
2. No notifications: no generic notification service exists; approval state never depends on one.
3. Sending limits (`maxOutreach`, window) are stored and checked at submit; DG-OFF-008 has no send-time limit engine. The compliance gate needs a contact, so it is not called at campaign approval; it still runs on every send.
4. "Changes requested" has no campaign status in V070: the approval gets `ChangesRequested` and the campaign returns to Draft.
5. Writes are Admin/Owner policies. Item status/assignment are Admin-level too (assignee-level access would need a new rule).
6. Money JSON numbers round-trip through `decimal`; the story's "decimal string" was relaxed because System.Text.Json is exact for `decimal`.
7. `maxItems` is checked before insert without a lock; concurrent adds can exceed it by a small margin (budget has the stronger guarantee).
8. Tests use hand-written fakes (no SQL harness): the SQL itself, V073 and the real concurrency guards were not executed.
