-- =====================================================================
-- Auth: refresh tokens, password-reset tokens, external (OAuth) logins. (SQL Server port of V003)
-- =====================================================================

-- Refresh tokens (opaque, stored hashed; rotated on use).
IF OBJECT_ID(N'dbo.refresh_tokens', N'U') IS NULL
CREATE TABLE dbo.refresh_tokens (
    id           UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY,
    user_id      UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.users (id) ON DELETE CASCADE,
    token_hash   NVARCHAR(128)     NOT NULL,
    expires_at   DATETIMEOFFSET(7) NOT NULL,
    created_at   DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET(),
    revoked_at   DATETIMEOFFSET(7) NULL,
    replaced_by  UNIQUEIDENTIFIER  NULL,
    created_ip   NVARCHAR(64)      NULL
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_refresh_tokens_hash' AND object_id = OBJECT_ID(N'dbo.refresh_tokens'))
CREATE UNIQUE INDEX ux_refresh_tokens_hash ON dbo.refresh_tokens (token_hash);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_refresh_tokens_user' AND object_id = OBJECT_ID(N'dbo.refresh_tokens'))
CREATE INDEX ix_refresh_tokens_user ON dbo.refresh_tokens (user_id);

-- Password reset tokens (stored hashed, single-use).
IF OBJECT_ID(N'dbo.password_reset_tokens', N'U') IS NULL
CREATE TABLE dbo.password_reset_tokens (
    id          UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY,
    user_id     UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.users (id) ON DELETE CASCADE,
    token_hash  NVARCHAR(128)     NOT NULL,
    expires_at  DATETIMEOFFSET(7) NOT NULL,
    created_at  DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET(),
    used_at     DATETIMEOFFSET(7) NULL
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_password_reset_hash' AND object_id = OBJECT_ID(N'dbo.password_reset_tokens'))
CREATE UNIQUE INDEX ux_password_reset_hash ON dbo.password_reset_tokens (token_hash);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_password_reset_user' AND object_id = OBJECT_ID(N'dbo.password_reset_tokens'))
CREATE INDEX ix_password_reset_user ON dbo.password_reset_tokens (user_id);

-- External identities (Google / GitHub / Microsoft) linked to a user.
IF OBJECT_ID(N'dbo.external_logins', N'U') IS NULL
CREATE TABLE dbo.external_logins (
    id           UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY,
    user_id      UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.users (id) ON DELETE CASCADE,
    provider     INT               NOT NULL,   -- AuthProvider enum
    provider_key NVARCHAR(256)     NOT NULL,   -- stable id from the provider
    created_at   DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET()
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_external_logins_provider_key' AND object_id = OBJECT_ID(N'dbo.external_logins'))
CREATE UNIQUE INDEX ux_external_logins_provider_key ON dbo.external_logins (provider, provider_key);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_external_logins_user' AND object_id = OBJECT_ID(N'dbo.external_logins'))
CREATE INDEX ix_external_logins_user ON dbo.external_logins (user_id);

-- Local accounts created via OAuth may have no password.
IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.users') AND name = N'password_hash' AND is_nullable = 0)
ALTER TABLE dbo.users ALTER COLUMN password_hash NVARCHAR(500) NULL;
