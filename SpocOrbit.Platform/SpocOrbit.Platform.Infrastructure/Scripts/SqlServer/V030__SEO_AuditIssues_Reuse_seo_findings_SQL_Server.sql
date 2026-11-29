/*
 DG-ON-004 — Technical SEO Issues / Rule Engine Persistence
 SQL Server | Existing unified SpocOrbit database | dbo schema

 REUSE-FIRST:
 - Reuse dbo.seo_findings as the shared SEO/Problems finding store.
 - Do not create dbo.SEO_AuditIssues if dbo.seo_findings is compatible.
 - Add rule_version only when missing.
 - Review DG-PROB-001 and the live schema before deployment.
*/

SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.seo_findings', N'U') IS NULL
        THROW 51001, 'dbo.seo_findings was not found. Review DG-PROB-001 before creating a new issue table.', 1;

    IF COL_LENGTH(N'dbo.seo_findings', N'id') IS NULL
       OR COL_LENGTH(N'dbo.seo_findings', N'organization_id') IS NULL
       OR COL_LENGTH(N'dbo.seo_findings', N'website_id') IS NULL
       OR COL_LENGTH(N'dbo.seo_findings', N'rule_code') IS NULL
       OR COL_LENGTH(N'dbo.seo_findings', N'severity') IS NULL
       OR COL_LENGTH(N'dbo.seo_findings', N'evidence') IS NULL
       OR COL_LENGTH(N'dbo.seo_findings', N'status') IS NULL
       OR COL_LENGTH(N'dbo.seo_findings', N'fingerprint') IS NULL
       OR COL_LENGTH(N'dbo.seo_findings', N'created_at') IS NULL
        THROW 51002, 'dbo.seo_findings is missing one or more expected core columns. Compare with DG-PROB-001 before proceeding.', 1;

    IF COL_LENGTH(N'dbo.seo_findings', N'rule_version') IS NULL
    BEGIN
        ALTER TABLE dbo.seo_findings
        ADD rule_version nvarchar(40) NOT NULL
            CONSTRAINT DF_seo_findings_rule_version
            DEFAULT (N'1.0') WITH VALUES;
    END;

    IF NOT EXISTS
    (
        SELECT 1 FROM sys.indexes
        WHERE object_id = OBJECT_ID(N'dbo.seo_findings')
          AND name = N'IX_seo_findings_rule_version_current'
    )
    BEGIN
        CREATE NONCLUSTERED INDEX IX_seo_findings_rule_version_current
            ON dbo.seo_findings
            (organization_id, website_id, rule_code, rule_version, is_current)
            INCLUDE
            (crawl_job_id, severity, status, url, severity_rank, first_seen_at, last_seen_at);
    END;

    COMMIT TRANSACTION;
    PRINT 'DG-ON-004 reuse/extension script completed.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO

SELECT
    c.column_id,
    c.name AS column_name,
    TYPE_NAME(c.user_type_id) AS data_type,
    c.max_length,
    c.is_nullable
FROM sys.columns c
WHERE c.object_id = OBJECT_ID(N'dbo.seo_findings')
ORDER BY c.column_id;
GO

SELECT i.name AS index_name, i.is_unique, i.type_desc
FROM sys.indexes i
WHERE i.object_id = OBJECT_ID(N'dbo.seo_findings')
  AND i.name IS NOT NULL
ORDER BY i.name;
GO
