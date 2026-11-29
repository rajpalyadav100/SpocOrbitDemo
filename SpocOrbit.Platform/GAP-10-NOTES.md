# GAP-10: "Mark as Fixed" and per-run Ignore for Links & Images and Structured Data (BE + FE)

## Decision D3 (2026-11-26)
- **Ignore** comes in two scopes:
  - Ignore Rule (`Ignored`) stays website-wide, including later audits.
  - Ignore This Run (`IgnoredThisRun`) applies to one audit only.
- **Fixed** (`Fixed`) is a user's unverified claim for one audit. It never sets `seo_findings.status = Resolved`, which stays reserved for a passed verification. The next audit settles the claim:
  - The rule has no findings → computed Resolved (Links & Images).
  - Findings remain → Open again.

## Change
- `PATCH /api/v1/websites/{websiteId}/audits/{auditId}/links-images/issues/{issueId}/status` and `.../structured-data/issues/{issueId}/status` accept `Open | Ignored | IgnoredThisRun | Fixed`, case-insensitive.
  - `Resolved` and any other value return 422 from the validator (and again from the service).
- **Write path**, in `LinksImagesService` / `StructuredDataService.UpdateIssueStatusAsync`:
  - `Ignored`: unchanged (`SetRuleStatusAsync(…, 2)`).
  - `Open`: `SetRuleStatusAsync(…, 0)`, and also deletes the per-audit row. Returns 409 only when neither changed anything.
  - `IgnoredThisRun` / `Fixed`: upsert into `seo_audit_issue_run_status`; `findingsUpdated` / `updatedFindings` = 0.
    - 409 while the rule is ignored for the website (reopen it first).
    - Links & Images also returns 409 when the rule has no findings in the audit.
- **Read path:** status priority is:
  1. computed Resolved (Links & Images, 0 findings)
  2. website-wide Ignored
  3. the per-audit status
  4. Open

  It applies to list, detail and history. Structured Data history now shows each audit's per-audit status instead of always Open.
- **New shared port** `IAuditIssueRunStatusRepository` (+ `AuditIssueModules`, `AuditIssueRunStatuses`, `AuditIssueRunStatusRow`).
  - Dapper `AuditIssueRunStatusRepository`, registered in Infrastructure `BuilderExtensions`.
  - Injected as the last constructor argument of both services.
  - Every statement filters `organization_id` and `website_id`.
- **Migration `V089__audit_issue_run_status.sql`:** additive and idempotent.
  - Table `seo_audit_issue_run_status`, with CHECKs on `module` and `status`.
  - Unique index `(organization_id, audit_id, module, rule_code)`.
  - Lookup index `(organization_id, website_id, audit_id)`.
- The list and export filter allow-lists accept the two new statuses.

## Contracts (Breaking Change Check)
- Routes and the envelope are unchanged. The status value sets are widened (additive). The frontend types were updated in the same story, so ship both together.
- `ILinksImagesService` / `IStructuredDataService` signatures are unchanged (doc only). The service constructors gained a parameter, which DI resolves.
- No change to `FindingStatus`, `seo_findings`, verification, ProblemService or the regression logic.

## Assumptions
- Structured Data per-audit status is keyed by rule code, like its website-wide status. Marking one schema-type row also marks the other rows of that rule in the audit.
- Repeating the same per-audit status is an idempotent 200.
- Fixed does not start a verification and does not feed the DG-ON-013 lifecycle.
- The actor is not stored. The structured log line is the audit trail, as before.

## Tests
- `Tests/Application/LinksImagesServiceTests.cs`:
  - Open/Ignored test updated (Resolved/InReview rejected).
  - New per-audit test: Fixed and IgnoredThisRun shown for this audit only, findings untouched, another audit's row ignored, Open clears the row, Fixed blocked while ignored for the website.
- `Tests/Application/StructuredDataServiceTests.cs`: new per-audit test (Fixed, IgnoredThisRun in history, Open clears).
- `Tests/Application/UpdateIssueStatusRequestValidatorTests.cs`: settable vs rejected statuses for both validators.
- `TestSupport/AuditIssueRunStatusFakes.cs`: in-memory fake.

## Not done
- Builds and tests were not run.
- V089 was not applied to a database.
- Content Quality (DG-ON-006) still accepts only Open/Ignored (out of scope).
