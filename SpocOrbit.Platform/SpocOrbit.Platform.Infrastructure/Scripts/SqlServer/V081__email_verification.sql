/*
 AUTH-002 V081 - account email verification.
 Forward-only, additive and idempotent.
 - users.email_verified_at: when the address was proven (NULL for accounts created before AUTH-002, which stay Active and are treated as verified).
 - email_verification_tokens: single-use, hashed verification links (same shape as password_reset_tokens, kept separate so a
   verification token can never be used to reset a password).
*/
SET XACT_ABORT ON;

IF COL_LENGTH(N'dbo.users', N'email_verified_at') IS NULL
    ALTER TABLE dbo.users ADD email_verified_at DATETIMEOFFSET(7) NULL;

IF OBJECT_ID(N'dbo.email_verification_tokens', N'U') IS NULL
CREATE TABLE dbo.email_verification_tokens (
    id          UNIQUEIDENTIFIER  NOT NULL PRIMARY KEY,
    user_id     UNIQUEIDENTIFIER  NOT NULL REFERENCES dbo.users (id) ON DELETE CASCADE,
    token_hash  NVARCHAR(128)     NOT NULL,
    expires_at  DATETIMEOFFSET(7) NOT NULL,
    created_at  DATETIMEOFFSET(7) NOT NULL DEFAULT SYSDATETIMEOFFSET(),
    used_at     DATETIMEOFFSET(7) NULL
);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_email_verification_hash' AND object_id = OBJECT_ID(N'dbo.email_verification_tokens'))
CREATE UNIQUE INDEX ux_email_verification_hash ON dbo.email_verification_tokens (token_hash);

-- Per-account cooldown / rolling-window counts and "invalidate previous tokens" all filter by user and creation time.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_email_verification_user_created' AND object_id = OBJECT_ID(N'dbo.email_verification_tokens'))
CREATE INDEX ix_email_verification_user_created ON dbo.email_verification_tokens (user_id, created_at);
