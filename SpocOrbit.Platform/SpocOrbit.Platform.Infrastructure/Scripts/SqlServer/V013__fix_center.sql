-- DG-FIX-001: Fix Center & Remediation Guidance. (SQL Server port of V013)
-- One cached recommendation per finding (regenerable, upserted — same cache semantics as the
-- Findings tables), plus an append-only audit log of every fix-related user action.
-- Cascade note: organization_id carries no referential action (website_id / fix_id already cascade).

IF OBJECT_ID(N'dbo.fix_recommendations', N'U') IS NULL
CREATE TABLE dbo.fix_recommendations (
    id                     UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY,
    organization_id        UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.organizations (id),
    website_id             UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.websites (id) ON DELETE CASCADE,
    source                 NVARCHAR(30)      NOT NULL,   -- "Seo" | "Accessibility" (matches ProblemSource)
    finding_id             UNIQUEIDENTIFIER  NOT NULL,   -- seo_findings.id or a11y_findings.id
    rule_code              NVARCHAR(100)     NOT NULL,   -- platform rule code, denormalized for audit/history
    fix_kind               INT               NOT NULL,   -- FixKind: CodeSnippet=0, ContentSuggestion=1, ManualGuidance=2
    confidence             INT               NOT NULL,   -- FixConfidence: Low=0, Medium=1, High=2
    requires_manual_review BIT               NOT NULL,   -- derived from confidence at generation time; low
                                                         -- confidence is never presented as automatic
    guidance               NVARCHAR(MAX)     NOT NULL,   -- what to do, in plain language
    code_before            NVARCHAR(MAX)     NULL,       -- current content/markup, if known (for before/after)
    code_after             NVARCHAR(MAX)     NULL,       -- copy-ready suggested code/content; NULL for
                                                         -- ManualGuidance-kind or Low-confidence fixes —
                                                         -- never offer a snippet we don't trust
    generated_by           NVARCHAR(200)     NOT NULL,   -- "system" (deterministic template) or the AI
                                                         -- model id that generated code_after, e.g. "ai:llama-3.3-70b-versatile"
    status                 INT               NOT NULL DEFAULT 0,   -- FixReviewStatus: Suggested=0, MarkedForReview=1, Dismissed=2
    generated_at           DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET(),
    updated_at             DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET()
);

-- One recommendation per finding; regenerating (e.g. after a re-crawl changes the page) upserts in place.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_fix_recommendations_finding' AND object_id = OBJECT_ID(N'dbo.fix_recommendations'))
CREATE UNIQUE INDEX ux_fix_recommendations_finding ON dbo.fix_recommendations (website_id, source, finding_id);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_fix_recommendations_org' AND object_id = OBJECT_ID(N'dbo.fix_recommendations'))
CREATE INDEX ix_fix_recommendations_org ON dbo.fix_recommendations (organization_id);

IF OBJECT_ID(N'dbo.fix_audit_log', N'U') IS NULL
CREATE TABLE dbo.fix_audit_log (
    id               UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY,
    organization_id  UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.organizations (id),
    user_id          UNIQUEIDENTIFIER  NULL REFERENCES dbo.users (id) ON DELETE SET NULL, -- NULL for system-generated events
    fix_id           UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.fix_recommendations (id) ON DELETE CASCADE,
    action           INT               NOT NULL,   -- FixAuditAction: Generated=0, Viewed=1, Copied=2, MarkedForReview=3, Dismissed=4
    metadata         NVARCHAR(MAX)     NULL,       -- optional free-form context (e.g. which field was copied)
    created_at       DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET()
);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_fix_audit_log_fix' AND object_id = OBJECT_ID(N'dbo.fix_audit_log'))
CREATE INDEX ix_fix_audit_log_fix ON dbo.fix_audit_log (fix_id, created_at DESC);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_fix_audit_log_org' AND object_id = OBJECT_ID(N'dbo.fix_audit_log'))
CREATE INDEX ix_fix_audit_log_org ON dbo.fix_audit_log (organization_id, created_at DESC);
