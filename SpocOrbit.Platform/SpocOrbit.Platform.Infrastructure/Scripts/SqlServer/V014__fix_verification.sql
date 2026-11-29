-- DG-FIX-002: Fix Verification. (SQL Server port of V014)
-- Append-only history of every verification attempt — never overwritten, so "how many times did we
-- check, and when did it finally pass" stays answerable.
-- Cascade note: organization_id and fix_id (was SET NULL) carry no referential action because SQL Server
-- rejects multiple cascade paths; website_id keeps ON DELETE CASCADE.
IF OBJECT_ID(N'dbo.fix_verifications', N'U') IS NULL
CREATE TABLE dbo.fix_verifications (
    id               UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY,
    organization_id  UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.organizations (id),
    website_id       UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.websites (id) ON DELETE CASCADE,
    source           NVARCHAR(30)      NOT NULL,   -- "Seo" | "Accessibility"
    finding_id       UNIQUEIDENTIFIER  NOT NULL,   -- seo_findings.id or a11y_findings.id
    fix_id           UNIQUEIDENTIFIER  NULL REFERENCES dbo.fix_recommendations (id),
    rule_code        NVARCHAR(100)     NOT NULL,
    passed           BIT               NOT NULL,
    before_status    INT               NOT NULL,   -- FindingStatus immediately before this attempt
    after_status     INT               NOT NULL,   -- FindingStatus after: Resolved if passed, unchanged if not
    details          NVARCHAR(MAX)     NOT NULL,   -- human-readable outcome, e.g. "Still detected: ..."
    triggered_by     UNIQUEIDENTIFIER  NULL REFERENCES dbo.users (id) ON DELETE SET NULL,
    duration_ms      INT               NOT NULL,
    ran_at           DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET()
);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_fix_verifications_finding' AND object_id = OBJECT_ID(N'dbo.fix_verifications'))
CREATE INDEX ix_fix_verifications_finding ON dbo.fix_verifications (website_id, source, finding_id, ran_at DESC);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_fix_verifications_org' AND object_id = OBJECT_ID(N'dbo.fix_verifications'))
CREATE INDEX ix_fix_verifications_org ON dbo.fix_verifications (organization_id, ran_at DESC);
