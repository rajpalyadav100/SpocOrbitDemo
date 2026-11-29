-- DG-PROB-001: Problem Dashboard reuses seo_findings/a11y_findings directly (no new findings table). (SQL Server port of V012)
-- Adds the one bit of state needed to distinguish "reopened after being fixed" (Regressed) from a
-- plain still-open finding, plus organization-scoped indexes for the cross-website dashboard query
-- (existing indexes on these tables are all website_id-first, which don't serve an org-wide scan).

IF COL_LENGTH(N'dbo.seo_findings', N'regressed_at') IS NULL
ALTER TABLE dbo.seo_findings  ADD regressed_at DATETIMEOFFSET(7) NULL;
IF COL_LENGTH(N'dbo.a11y_findings', N'regressed_at') IS NULL
ALTER TABLE dbo.a11y_findings ADD regressed_at DATETIMEOFFSET(7) NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_seo_findings_org_status_severity' AND object_id = OBJECT_ID(N'dbo.seo_findings'))
CREATE INDEX ix_seo_findings_org_status_severity
    ON dbo.seo_findings (organization_id, status, severity);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_a11y_findings_org_status_severity' AND object_id = OBJECT_ID(N'dbo.a11y_findings'))
CREATE INDEX ix_a11y_findings_org_status_severity
    ON dbo.a11y_findings (organization_id, status, severity);

-- Default dashboard sort (most recently seen first) within an organization.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_seo_findings_org_last_seen' AND object_id = OBJECT_ID(N'dbo.seo_findings'))
CREATE INDEX ix_seo_findings_org_last_seen
    ON dbo.seo_findings (organization_id, last_seen_at DESC);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_a11y_findings_org_last_seen' AND object_id = OBJECT_ID(N'dbo.a11y_findings'))
CREATE INDEX ix_a11y_findings_org_last_seen
    ON dbo.a11y_findings (organization_id, last_seen_at DESC);
