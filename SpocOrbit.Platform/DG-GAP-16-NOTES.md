# GAP-16 — Top issues in the crawl report email (backend notes)

Closes the DG-ON-018 follow-up "Top issues are not included".

## Decisions
- **Source:** `seo_audit_snapshot_issues` of the job's own snapshot (latest `seo_audit_snapshots` row for org + website + job). Each row is one finding (rule + page). Nothing is borrowed from another job. A failed crawl or a job without a snapshot has no section.
- **Grouping and ranking:** grouped by `rule_code`, then sorted by:
  1. worst severity (`MAX(severity)`);
  2. affected pages (`COUNT(DISTINCT page_url)`);
  3. occurrences;
  4. `rule_code` (keeps the order stable).

  The top 5 are shown (`AuditNotificationService.TopIssueLimit`).
- **Labels:**
  - Severity uses the snapshot's own buckets (2+ High, 1 Medium, 0 Low), so it matches the severity chips. Critical is never produced.
  - Titles come from `FixRuleTitles.Title` (On-Page catalog names, otherwise a humanized SEO code).
- **Pages:** "N pages" or "1 page". Findings without a page URL (site-level) show "Site-wide".
- **Aggregates only:** finding descriptions and page URLs are not put in the email.
- **Scope:** crawl-time findings only. Post-crawl module issues (Metadata, Content, Links…) are not part of the snapshot and are not listed.

## How it works
- `IAuditNotificationRepository.GetJobTopIssuesAsync` runs the query. Both tables filter `organization_id`.
- `AuditNotificationService.BuildReportAsync` fills `CrawlReportModel.TopIssues` (optional, additive), so the report, the consolidated email and the retry worker all include it.
- `CrawlReportEmailTemplate` renders a "Top issues" section after the SEO summary, in HTML and plain text.

## Contracts
No API, frontend, migration or dedupe change. `IAuditNotificationRepository` gains one method (internal port).
