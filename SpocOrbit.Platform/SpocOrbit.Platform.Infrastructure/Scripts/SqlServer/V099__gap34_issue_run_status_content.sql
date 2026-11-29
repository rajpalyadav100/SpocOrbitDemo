/*
 GAP-34 - Ignore This Run for Content Quality issues (SQL Server, dbo schema).
 Forward-only, additive and idempotent. No transaction control: the migrator wraps the script (batches split on GO).

 The GAP-10 per-audit overlay (IgnoredThisRun) is now offered by the Content Quality tab too. V089 and V095 are not edited: the module
 CHECK constraint of seo_audit_issue_run_status is widened to also allow ContentAnalysis. No data changes.
*/

IF OBJECT_ID(N'dbo.seo_audit_issue_run_status', N'U') IS NOT NULL
AND EXISTS (SELECT 1 FROM sys.check_constraints
            WHERE name = N'CK_seo_audit_issue_run_status_module' AND parent_object_id = OBJECT_ID(N'dbo.seo_audit_issue_run_status')
              AND definition NOT LIKE N'%ContentAnalysis%')
    ALTER TABLE dbo.seo_audit_issue_run_status DROP CONSTRAINT CK_seo_audit_issue_run_status_module;
GO

IF OBJECT_ID(N'dbo.seo_audit_issue_run_status', N'U') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM sys.check_constraints
                WHERE name = N'CK_seo_audit_issue_run_status_module' AND parent_object_id = OBJECT_ID(N'dbo.seo_audit_issue_run_status'))
    ALTER TABLE dbo.seo_audit_issue_run_status WITH CHECK ADD CONSTRAINT CK_seo_audit_issue_run_status_module
        CHECK (module IN (N'LinksImages', N'StructuredData', N'Metadata', N'TechnicalSeo', N'Sitemaps', N'ContentAnalysis'));
GO
