# GAP-34: Ignore This Run for Content Quality issues (BE + FE)

## Change
- **Endpoint (existing):** `PATCH|PUT websites/{websiteId}/audits/{auditId}/content-analysis/issues/{issueId}/status` now also accepts `IgnoredThisRun`, the GAP-10 overlay for this audit only (`seo_audit_issue_run_status`, module `ContentAnalysis`).
- **Same flow as GAP-24:** `ContentAnalysisService.UpdateIssueStatusAsync` uses `OnPageRuleStatus` (Normalize, ApplyAsync, LoadAsync).
  - Resolved and unknown values return 422.
  - Another tenant's website or audit, or an unknown issue, returns 404.
  - A rule with nothing affected in the audit returns 409 (new for Content, as in GAP-24).
  - Ignore This Run on a rule ignored for the whole website returns 409.
  - Setting a website-wide status deletes this audit's overlay.
- **The tab shows the status:** the issue list, issue detail, summary `issuesByStatus` and the issues CSV use `RuleStatusView.For`. A rule ignored this run shows `IgnoredThisRun` in this audit only.
- **Filters:** the issue list and export validators accept `IssueStatuses.TabStatuses`, which includes `IgnoredThisRun`.
- **Frontend:**
  - `statusActions` and `ACTION_LABEL` moved from `linksImages/lib.ts` into `features/onpage/issueStatus.ts`. `linksImages/lib.ts` re-exports them, so the existing imports keep working.
  - The Content Quality Quick Actions now use them, so all six issue tabs offer the same actions.
  - `nextIssueStatuses` is unchanged and still has no overlay, because it has no audit context.

## Contracts
- **Migration `V099__gap34_issue_run_status_content.sql`** (forward-only, safe to run again): widens `CK_seo_audit_issue_run_status_module` to also allow `ContentAnalysis`. V089 and V095 are not edited.
- **API changes:**
  - Request: one more accepted value, `IgnoredThisRun`.
  - Response `status` values (issues, detail, summary keys, CSV) can now be `IgnoredThisRun`.
  - `ContentStatusUpdateDto` is unchanged (`findingsUpdated` keeps its name; it is 0 for the overlay).
  - The frontend copies these by hand (`types/contentQuality.ts`) and must ship with this change.
- **Ports:**
  - `IContentAnalysisRepository.ListRuleStatusesAsync` now returns `OnPageRuleStatusRow`, built from `OnPageRuleStatusSql` with `CONTENT-%`. `ContentRuleStatusRow` was removed.
  - `ContentAnalysisService` also takes `IAuditIssueRunStatusRepository`, which is already registered.
  - `AuditIssueModules.ContentAnalysis` is new. The string is persisted.

## Known limits
- The per-audit issue history panel still shows only Open or Resolved; it does not show past overlays.
- Content issues table rows have no status menu (unchanged). The actions are on the issue detail page, as for Metadata and Sitemaps.
- GAP-24 R1 (lifecycle snapshot taken before post-crawl analyses) applies to Content too.

## Tests
- `ContentAnalysisServiceTests`:
  - the overlay is stored per audit, changes no finding and does not call the unified workflow;
  - the list, detail and summary show it;
  - a website-wide status replaces it;
  - a website-ignored rule refuses it (409).
- `UpdateIssueStatusRequestValidatorTests`: Content now accepts `IgnoredThisRun`.
- `Gap34MigrationTests`: V099 is embedded, idempotent, and allows every `AuditIssueModules` value.
- Frontend `ContentQualityIssueDetailPage.test.tsx`: Ignore This Run sends `{ status: 'IgnoredThisRun' }` and reloads; an issue ignored this run offers only Reopen.
