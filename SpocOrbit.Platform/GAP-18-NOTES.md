# GAP-18: One issue status workflow (BE)

The story was filed as "GAP-07". That ID already belongs to the Structured Data CSV export, so this work uses GAP-18.

## Change
- **One status set:** `Open`, `InReview`, `Accepted`, `Ignored` and `Fixed` (unverified).
  - `Resolved` still comes only from a passed verification.
  - The old lifecycle value `None` is read and accepted as `Open`.
  - The constants are in `Application/Models/AuditHistory/IssueStatusModels.cs` (`IssueStatuses`).
- **One write path:** `IIssueStatusService.SetIssueStatusAsync`, implemented by `AuditHistoryService`. `IAuditHistoryService` extends `IIssueStatusService`, and DI resolves the narrow port to the same scoped instance.
  - The target is one finding (`IssueStatusTarget.ForFinding`) or every finding of a rule on the website (`ForRule`).
  - The master copy is `seo_issue_lifecycle_state.review_status`. Each real change writes one `seo_issue_lifecycle_events` row, with the actor in `changed_by`. The classification does not change.
  - The value is copied to `seo_findings.status` so reports, dashboards and Problems agree: Ignored = 2, every other status = 0. Findings in status 1 (Resolved) are never changed.
  - The update runs in one transaction with set-based SQL (`IssueStatusRepository.ApplyAsync`). Repeating a status changes nothing and adds no event.
  - Errors:
    - 422 for a value outside the set.
    - 404 when the finding is not in this organization or website.
    - 409 when a rule has no findings or lifecycle issues.
    - 409 for Fixed on an issue ignored website-wide (the GAP-10 rule, now in one place).
- **The five endpoints are thin wrappers.** Routes and response shapes are unchanged.
  - SEO (`PATCH seo/findings/{id}/status`): the body `status` is now a string.
    - Resolved still records the attempt and returns 409 (BE-FIX-002).
    - The finding row is updated first through its existing statement, which still reopens Resolved findings, and then the unified workflow runs.
  - Content, Links & Images, Structured Data: the status applies to the rule across the website.
    - GAP-10 `IgnoredThisRun` stays a per-audit overlay in `seo_audit_issue_run_status`, accepted only by Links & Images and Structured Data.
    - Setting a unified status deletes this audit's overlay.
  - Issue Lifecycle (`PATCH issue-lifecycle/{findingId}/review-status`): validates the status, checks for a repeat, then calls the unified workflow.
- **The tabs show the same status.**
  - The module `ListRuleStatusesAsync` queries return the status shared by the rule's lifecycle issues.
  - `IssueStatuses.ForRule` decides what a tab shows, in this order: Ignored website-wide, then the per-audit overlay, then InReview/Accepted/Fixed, then Open.
  - Old per-audit `Fixed` rows still show until a status is set again.
- **New lifecycle issues** start from their finding's status (`IssueLifecycleEngine`; ignored before the first snapshot = Ignored), not `None`.
- **Filters:** the lifecycle filter `reviewStatus=None` is read as Open. The list and export filters of Content, Links & Images and Structured Data accept the new values.

## Contracts
- **Migration `V093__unified_issue_status.sql`** (forward-only, safe to run again):
  - Widens both review-status CHECK constraints to allow Open and Fixed (None is still allowed).
  - Sets lifecycle issues to Ignored where the finding is ignored, but only where no user decision was recorded.
  - Changes `None` to `Open`.
  - The column default stays `None`. The application always writes the status explicitly.
- **API:**
  - Request values: every endpoint accepts more values than before. Old clients that send Open or Ignored keep working.
  - Response values (breaking for old clients): the lifecycle `reviewStatus` returns `Open` instead of `None`, and module statuses can now be `InReview`, `Accepted` or `Fixed` across the website.
  - The frontend copies these contracts by hand and must ship with this change.
- **Ports:** `UpdateIssueStatusAsync` (Content, Links & Images, Structured Data) and `ISeoService.UpdateFindingStatusAsync` now take `userId`, and SEO takes a string status. There are new `IIssueStatusService` and `IIssueStatusRepository` ports. The `IssueReviewStatus` enum gains `Open = 4` and `Fixed = 5`; existing values keep their numbers.
- **Unused methods:** the module `SetRuleStatusAsync` repository methods are no longer called by the services. They are kept because the test fakes use them.

## Known limits
- **Rule-wide scope:** Content, Links & Images and Structured Data still set status for the rule across the website (user decision).
- **Reports and the SEO findings list** read `seo_findings.status`, which has only three states. InReview, Accepted and Fixed show there as Open. Showing them needs a join to `seo_issue_lifecycle_state`.
- **Re-crawls:** this change does not check whether a re-crawl resets `seo_findings.status` for a re-detected finding.
- **Accessibility:** `UpdateA11yFindingStatus` is out of scope.

## Tests
- `Tests/Application/AuditHistoryServiceTests.cs`: the unified workflow.
  - Covered: rule-wide Ignored sets the finding to 2, other statuses keep it at 0, Resolved and IgnoredThisRun and unknown values are rejected, another tenant's or website's finding returns 404, Fixed on an ignored issue returns 409, a repeat or legacy None is a no-op, and the review status goes through the workflow with the actor.
- `Tests/Application/IssueLifecycleEngineTests.cs`: a new issue starts as Open, or as Ignored when its finding is ignored.
- `Tests/Application/UpdateIssueStatusRequestValidatorTests.cs`: one status set on all five endpoints, IgnoredThisRun only on the GAP-10 endpoints, and Resolved rejected except on SEO (409 in the handler).
- Module service tests (Content, Links & Images, Structured Data) now delegate to `TestSupport/FakeIssueStatusService.cs` and check that the tab shows the shared status.
