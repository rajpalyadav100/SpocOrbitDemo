-- DG-WEB-002: website ownership verification (HTML meta-tag MVP). (SQL Server port of V007)
-- One active challenge per website; the raw token is never stored (only its hash).
-- organization_id FKs carry no ON DELETE CASCADE where the website_id FK already cascades:
-- SQL Server rejects multiple cascade paths (organizations -> websites -> child and organizations -> child).
IF OBJECT_ID(N'dbo.website_verifications', N'U') IS NULL
CREATE TABLE dbo.website_verifications (
    website_id      UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY REFERENCES dbo.websites (id) ON DELETE CASCADE,
    organization_id UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.organizations (id),
    method          INT               NOT NULL DEFAULT 0,   -- WebsiteVerificationMethod: MetaTag=0, Dns=1, File=2
    token_hash      NVARCHAR(128)     NOT NULL,
    status          INT               NOT NULL DEFAULT 0,   -- VerificationChallengeStatus: Pending=0, Verified=1, Failed=2, Expired=3, Revoked=4
    attempts        INT               NOT NULL DEFAULT 0,
    expires_at      DATETIMEOFFSET(7) NOT NULL,
    last_attempt_at DATETIMEOFFSET(7) NULL,
    verified_at     DATETIMEOFFSET(7) NULL,
    created_at      DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET(),
    updated_at      DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET()
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_website_verifications_org' AND object_id = OBJECT_ID(N'dbo.website_verifications'))
CREATE INDEX ix_website_verifications_org ON dbo.website_verifications (organization_id);

-- Append-only audit of every verification attempt.
IF OBJECT_ID(N'dbo.website_verification_attempts', N'U') IS NULL
CREATE TABLE dbo.website_verification_attempts (
    id              UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY,
    website_id      UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.websites (id) ON DELETE CASCADE,
    organization_id UNIQUEIDENTIFIER  NOT NULL,
    outcome         INT               NOT NULL,             -- VerificationOutcome: Success=0, TokenNotFound=1, Expired=2, FetchError=3
    detail          NVARCHAR(MAX)     NULL,
    actor_user_id   UNIQUEIDENTIFIER  NULL REFERENCES dbo.users (id) ON DELETE SET NULL,
    occurred_at     DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET()
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_wva_website_time' AND object_id = OBJECT_ID(N'dbo.website_verification_attempts'))
CREATE INDEX ix_wva_website_time ON dbo.website_verification_attempts (website_id, occurred_at);
