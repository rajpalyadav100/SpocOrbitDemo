-- GAP-10 (decision D3): per-audit status of a Links & Images (DG-ON-007) or Structured Data (BE-ON-009) issue.
-- 'IgnoredThisRun' hides the issue for one audit only; 'Fixed' is the user's unverified claim for one audit (it never sets seo_findings.status = Resolved,
-- which stays reserved for a passed verification). The website-wide Ignore keeps living on seo_findings.status. Additive, idempotent, forward-only.

IF OBJECT_ID(N'dbo.seo_audit_issue_run_status', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_audit_issue_run_status
    (
        id UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT PK_seo_audit_issue_run_status PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
        organization_id UNIQUEIDENTIFIER NOT NULL,
        website_id UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_seo_audit_issue_run_status_website REFERENCES dbo.websites(id),
        audit_id UNIQUEIDENTIFIER NOT NULL,
        module NVARCHAR(32) NOT NULL,
        rule_code NVARCHAR(200) NOT NULL,
        status NVARCHAR(20) NOT NULL,
        created_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_seo_audit_issue_run_status_created DEFAULT SYSDATETIMEOFFSET(),
        updated_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_seo_audit_issue_run_status_updated DEFAULT SYSDATETIMEOFFSET(),
        CONSTRAINT CK_seo_audit_issue_run_status_module CHECK (module IN (N'LinksImages', N'StructuredData')),
        CONSTRAINT CK_seo_audit_issue_run_status_status CHECK (status IN (N'IgnoredThisRun', N'Fixed'))
    );
END;

IF OBJECT_ID(N'dbo.seo_audit_issue_run_status', N'U') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_seo_audit_issue_run_status_issue' AND object_id = OBJECT_ID(N'dbo.seo_audit_issue_run_status'))
    CREATE UNIQUE NONCLUSTERED INDEX UX_seo_audit_issue_run_status_issue
        ON dbo.seo_audit_issue_run_status(organization_id, audit_id, module, rule_code);

IF OBJECT_ID(N'dbo.seo_audit_issue_run_status', N'U') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_seo_audit_issue_run_status_website' AND object_id = OBJECT_ID(N'dbo.seo_audit_issue_run_status'))
    CREATE NONCLUSTERED INDEX IX_seo_audit_issue_run_status_website
        ON dbo.seo_audit_issue_run_status(organization_id, website_id, audit_id);
