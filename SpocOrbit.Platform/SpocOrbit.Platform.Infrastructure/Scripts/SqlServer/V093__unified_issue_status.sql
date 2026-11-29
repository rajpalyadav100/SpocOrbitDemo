/*
 GAP-18 - One issue status workflow (SQL Server, dbo schema).
 Forward-only, additive and idempotent. No transaction control: the migrator wraps the script (batches split on GO).

 The unified issue status (Open, InReview, Accepted, Ignored, Fixed) lives on seo_issue_lifecycle_state.review_status and is mirrored into
 seo_findings.status (Ignored = 2, others = 0). V047 is not edited:
   1. Widen the review-status CHECK constraints of the lifecycle state and events to allow Open and Fixed. The legacy None stays allowed
      (old events keep it; the application reads None as Open).
   2. Backfill: issues whose finding is ignored in a module tab become Ignored (only when no user decision was recorded), then None becomes Open.
      Both updates only touch rows that still differ, so a re-run changes nothing.
*/

IF OBJECT_ID(N'dbo.seo_issue_lifecycle_state', N'U') IS NOT NULL
AND EXISTS (SELECT 1 FROM sys.check_constraints
            WHERE name = N'CK_seo_issue_lifecycle_state_review' AND parent_object_id = OBJECT_ID(N'dbo.seo_issue_lifecycle_state')
              AND definition NOT LIKE N'%Fixed%')
    ALTER TABLE dbo.seo_issue_lifecycle_state DROP CONSTRAINT CK_seo_issue_lifecycle_state_review;
GO

IF OBJECT_ID(N'dbo.seo_issue_lifecycle_state', N'U') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM sys.check_constraints
                WHERE name = N'CK_seo_issue_lifecycle_state_review' AND parent_object_id = OBJECT_ID(N'dbo.seo_issue_lifecycle_state'))
    ALTER TABLE dbo.seo_issue_lifecycle_state WITH CHECK ADD CONSTRAINT CK_seo_issue_lifecycle_state_review
        CHECK (review_status IN (N'None', N'Open', N'InReview', N'Accepted', N'Ignored', N'Fixed'));
GO

IF OBJECT_ID(N'dbo.seo_issue_lifecycle_events', N'U') IS NOT NULL
AND EXISTS (SELECT 1 FROM sys.check_constraints
            WHERE name = N'CK_seo_issue_lifecycle_events_review' AND parent_object_id = OBJECT_ID(N'dbo.seo_issue_lifecycle_events')
              AND definition NOT LIKE N'%Fixed%')
    ALTER TABLE dbo.seo_issue_lifecycle_events DROP CONSTRAINT CK_seo_issue_lifecycle_events_review;
GO

IF OBJECT_ID(N'dbo.seo_issue_lifecycle_events', N'U') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM sys.check_constraints
                WHERE name = N'CK_seo_issue_lifecycle_events_review' AND parent_object_id = OBJECT_ID(N'dbo.seo_issue_lifecycle_events'))
    ALTER TABLE dbo.seo_issue_lifecycle_events WITH CHECK ADD CONSTRAINT CK_seo_issue_lifecycle_events_review
        CHECK (new_review_status IN (N'None', N'Open', N'InReview', N'Accepted', N'Ignored', N'Fixed'));
GO

/* Backfill 1: a finding ignored in a module tab shows as Ignored in Issue Lifecycle (a recorded user decision is never overwritten). */
IF OBJECT_ID(N'dbo.seo_issue_lifecycle_state', N'U') IS NOT NULL
    UPDATE s
    SET s.review_status = N'Ignored', s.updated_at = SYSDATETIMEOFFSET()
    FROM dbo.seo_issue_lifecycle_state s
    INNER JOIN dbo.seo_findings f
        ON f.id = s.finding_id AND f.organization_id = s.organization_id AND f.website_id = s.website_id
    WHERE f.status = 2 AND s.review_status IN (N'None', N'Open');
GO

/* Backfill 2: the legacy None becomes Open. */
IF OBJECT_ID(N'dbo.seo_issue_lifecycle_state', N'U') IS NOT NULL
    UPDATE dbo.seo_issue_lifecycle_state
    SET review_status = N'Open', updated_at = SYSDATETIMEOFFSET()
    WHERE review_status = N'None';
GO
