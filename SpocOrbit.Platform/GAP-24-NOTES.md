# GAP-24: Issue status for Metadata, Technical SEO and Sitemaps (BE + FE)

Built on the assumption that decision D7 is "yes, in Phase 1".

## Change
- **Three new endpoints.** Each uses the `OrgMember` policy and returns `ApiResponse<OnPageIssueStatusUpdateDto>` (`issueId`, `ruleCode`, `status`, `updatedFindings`):
  - `PATCH websites/{websiteId}/audits/{auditId}/metadata-analysis/issues/{issueId}/status`
  - `PATCH websites/{websiteId}/audits/{auditId}/technical-seo/findings/{findingId}/status`
  - `PATCH websites/{websiteId}/audits/{crawlJobId}/sitemaps/issues/{issueId}/status`
- **Statuses.** The GAP-18 set (Open, InReview, Accepted, Ignored, Fixed) applies to the rule across the website, through `IIssueStatusService.SetIssueStatusAsync(ForRule)`. `IgnoredThisRun` is the GAP-10 overlay for this audit only (`seo_audit_issue_run_status`).
  - Resolved and unknown values return 422.
  - Another tenant's website or audit, or an unknown issue, returns 404.
  - A rule with nothing affected in the audit returns 409.
  - Ignore This Run on a rule that is ignored for the whole website returns 409.
  - Setting a website-wide status deletes this audit's overlay.
- **One shared flow.** `Application/Services/OnPageRuleStatus.cs` holds the steps (normalize, apply, load) and `RuleStatusView` (what the tab shows). The rules are the same as in Structured Data.
- **The tabs show the status.**
  - The status comes from `IssueStatuses.ForRule`, in this order: ignored for the website, then this audit's overlay, then InReview, Accepted or Fixed, then Open. It is Resolved when the audit has nothing affected.
  - Each module repository has a new `ListRuleStatusesAsync` query, built from `OnPageRuleStatusSql`. It filters by organization, website and the module's rule-code prefix: `META-`/`HEAD-`, `TECH-` or `SM-`.
  - The status is applied to the lists, the detail pages, the Metadata and Technical SEO CSV exports, and a new last `Status` column in the Sitemap issues CSV.
- **Filters.** The Metadata and Technical SEO list and export validators accept `IssueStatuses.TabStatuses`.
- **Frontend.**
  - The Metadata and Sitemap issue detail pages now use the shared Links & Images Quick Actions card and `useIssueStatus`. `useIssueStatus` now takes the module's status API.
  - The Technical SEO rule-results table has the shared row menu (`IssueRowActions`).
  - The actions come from `statusActions` / `nextIssueStatuses`.

## Contracts
- **Migration `V095__gap24_issue_run_status_modules.sql`** (forward-only, safe to run again): widens `CK_seo_audit_issue_run_status_module` to allow `Metadata`, `TechnicalSeo` and `Sitemaps`.
- **API changes.**
  - The routes are new.
  - Response values: Metadata and Technical SEO `status` can now be InReview, Accepted, Ignored, Fixed or IgnoredThisRun, not only Open or Resolved.
  - `SitemapIssueDto` gains `status` as its last positional member.
  - The frontend copies these contracts by hand (`types/issueStatus.ts`, `metadataAnalysis.ts`, `technicalSeo.ts`, `sitemap.ts`, the three `*Api.ts` files) and must ship with this change. `TechnicalFinding` now carries the `id` the backend already sent.
- **Ports.**
  - `IMetadataAnalysisService.UpdateIssueStatusAsync`, `ITechnicalSeoService.UpdateFindingStatusAsync` and `ISitemapAuditService.UpdateIssueStatusAsync` are new.
  - Each of the three module repositories gains `ListRuleStatusesAsync`.
  - The three service constructors now also take `IAuditIssueRunStatusRepository` and `IIssueStatusService`. Both are already registered; there is no DI cycle.
  - `AuditIssueModules` gains `Metadata`, `TechnicalSeo` and `Sitemaps`. These strings are persisted.

## Known limits
- **Issue Lifecycle coverage (risk R1, not changed here).** The audit snapshot is taken when the crawl completes, before the post-crawl Metadata and Sitemap analyses run. Rules whose findings were not yet persisted at snapshot time may have no `seo_issue_lifecycle_state` rows, so they only appear in Issue Lifecycle after a later audit. Confirm against data; a lifecycle refresh after an analysis completes is a follow-up.
- **Technical SEO ids are per evaluation.** A finding id from a replaced evaluation returns 404, and the page reloads with the new id.
- **Guidance rules.** Guidance-only Metadata rules are not refused, because they persist findings like any other rule. The plan's 409 for them was dropped for that reason.
- **Rule ownership.** The status follows the rule code as reported; superseded alias codes are not mapped to their owner.
- **Content Analysis** had no Ignore This Run here (out of scope). GAP-34 adds it (see `GAP-34-NOTES.md`).

## Tests
- `UpdateIssueStatusRequestValidatorTests`: the three new validators accept the unified set and IgnoredThisRun, and reject Resolved.
- `MetadataAnalysisServiceTests`, `TechnicalSeoServiceTests`, `SitemapAuditServiceTests`:
  - the workflow is called for the rule with the actor;
  - the tab shows the status;
  - the overlay is per audit, and a website-wide status replaces it;
  - Resolved returns 422;
  - an unknown issue or another tenant returns 404;
  - Ignore This Run on a website-ignored rule returns 409 (Metadata).
- Frontend: `MetadataIssueDetailPage.test.tsx`, `SitemapIssueDetailPage.test.tsx`, `TechnicalSeoPage.test.tsx`. The actions are enabled, the status API is called with the right body, and the data reloads.
