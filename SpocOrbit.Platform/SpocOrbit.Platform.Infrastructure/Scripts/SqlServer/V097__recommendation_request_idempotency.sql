/*
 GAP-31 - Idempotency-Key for recommendation writes (create, bulk-actions, version restore, generate-rules) (SQL Server, dbo schema).
 Forward-only, additive and idempotent. One batch (no GO, no transaction control: the migrator wraps each script).

 REUSE:  seo_ai_usage_logs is NOT reused: it is the AI credit ledger (credits, generation_type check constraint).
 BUILD:  dbo.seo_recommendation_requests - one row per (organization, operation, key). The row is claimed BEFORE the write runs, so two concurrent
         requests with one key can never both write; the stored response is replayed for a retry with the same key and the same payload.
 No foreign key cascades. Nothing is dropped, deleted or updated.
*/

SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.seo_recommendation_requests', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.seo_recommendation_requests
    (
        id                UNIQUEIDENTIFIER  NOT NULL CONSTRAINT PK_seo_recommendation_requests PRIMARY KEY,
        organization_id   UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_recommendation_requests_org REFERENCES dbo.organizations (id),
        website_id        UNIQUEIDENTIFIER  NOT NULL CONSTRAINT FK_seo_recommendation_requests_website REFERENCES dbo.websites (id),
        operation         NVARCHAR(30)      NOT NULL,
        idempotency_key   NVARCHAR(100)     NOT NULL,
        request_hash      BINARY(32)        NOT NULL,
        recommendation_id UNIQUEIDENTIFIER  NULL,
        response_json     NVARCHAR(MAX)     NULL,
        created_by        UNIQUEIDENTIFIER  NULL,
        created_at        DATETIMEOFFSET(7) NOT NULL,
        completed_at      DATETIMEOFFSET(7) NULL,
        CONSTRAINT CK_seo_recommendation_requests_operation CHECK (operation IN (N'Create', N'Bulk', N'Restore', N'GenerateRules')),
        CONSTRAINT CK_seo_recommendation_requests_json CHECK (response_json IS NULL OR ISJSON(response_json) = 1)
    );
END;

-- One claim per organization, operation and key: the loser of a concurrent race gets a duplicate-key error and replays (or waits for) the winner.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_seo_recommendation_requests_key' AND object_id = OBJECT_ID(N'dbo.seo_recommendation_requests'))
    CREATE UNIQUE INDEX UX_seo_recommendation_requests_key ON dbo.seo_recommendation_requests (organization_id, operation, idempotency_key);
