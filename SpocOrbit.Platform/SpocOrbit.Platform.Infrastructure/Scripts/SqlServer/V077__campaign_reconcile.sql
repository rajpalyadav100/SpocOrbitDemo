/*
DG-OFF-010 (BE-OFF-010) — campaign reconcile. Forward-only, additive and idempotent; V070/V072 are not edited.
 1. Items: one active item per source per campaign (opportunity / prospect / content asset). A removed (Cancelled) item frees its slot.
 2. Approvals: one open (Pending / InReview) approval per campaign-level request and per item; approval rounds are unique per campaign + item.
 3. Approvals: the reviewed snapshot (approved_snapshot_json) is immutable once written and approvals are never deleted.
 Money, goals and limits live inside settings_json / goals_json (already ISJSON-checked), so no column is added.
 Rollback (manual, not run by the forward-only migrator): drop TR_off_page_campaign_approvals_snapshot_immutable and the three UX_off_page_campaign_* indexes.
*/
SET XACT_ABORT ON;
SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.off_page_campaigns', N'U') IS NULL OR OBJECT_ID(N'dbo.off_page_campaign_items', N'U') IS NULL OR OBJECT_ID(N'dbo.off_page_campaign_approvals', N'U') IS NULL
    THROW 51073, 'V070 campaign tables are missing; apply V070 first.', 1;

/* ---- 1. no duplicate active source per campaign ---- */
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.off_page_campaign_items') AND name = N'UX_off_page_campaign_items_opportunity')
   AND NOT EXISTS (SELECT 1 FROM dbo.off_page_campaign_items WHERE opportunity_id IS NOT NULL AND status <> N'Cancelled' GROUP BY campaign_id, opportunity_id HAVING COUNT(*) > 1)
    EXEC (N'CREATE UNIQUE INDEX UX_off_page_campaign_items_opportunity ON dbo.off_page_campaign_items (campaign_id, opportunity_id) WHERE opportunity_id IS NOT NULL AND status <> N''Cancelled''');

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.off_page_campaign_items') AND name = N'UX_off_page_campaign_items_prospect')
   AND NOT EXISTS (SELECT 1 FROM dbo.off_page_campaign_items WHERE prospect_id IS NOT NULL AND status <> N'Cancelled' GROUP BY campaign_id, prospect_id HAVING COUNT(*) > 1)
    EXEC (N'CREATE UNIQUE INDEX UX_off_page_campaign_items_prospect ON dbo.off_page_campaign_items (campaign_id, prospect_id) WHERE prospect_id IS NOT NULL AND status <> N''Cancelled''');

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.off_page_campaign_items') AND name = N'UX_off_page_campaign_items_content_asset')
   AND NOT EXISTS (SELECT 1 FROM dbo.off_page_campaign_items WHERE content_asset_id IS NOT NULL AND status <> N'Cancelled' GROUP BY campaign_id, content_asset_id HAVING COUNT(*) > 1)
    EXEC (N'CREATE UNIQUE INDEX UX_off_page_campaign_items_content_asset ON dbo.off_page_campaign_items (campaign_id, content_asset_id) WHERE content_asset_id IS NOT NULL AND status <> N''Cancelled''');

/* ---- 2. approvals: one open request per scope, unique rounds ---- */
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.off_page_campaign_approvals') AND name = N'UX_off_page_campaign_approvals_open_campaign')
   AND NOT EXISTS (SELECT 1 FROM dbo.off_page_campaign_approvals WHERE campaign_item_id IS NULL AND status IN (N'Pending', N'InReview') GROUP BY campaign_id HAVING COUNT(*) > 1)
    EXEC (N'CREATE UNIQUE INDEX UX_off_page_campaign_approvals_open_campaign ON dbo.off_page_campaign_approvals (campaign_id) WHERE campaign_item_id IS NULL AND status IN (N''Pending'', N''InReview'')');

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.off_page_campaign_approvals') AND name = N'UX_off_page_campaign_approvals_open_item')
   AND NOT EXISTS (SELECT 1 FROM dbo.off_page_campaign_approvals WHERE campaign_item_id IS NOT NULL AND status IN (N'Pending', N'InReview') GROUP BY campaign_item_id HAVING COUNT(*) > 1)
    EXEC (N'CREATE UNIQUE INDEX UX_off_page_campaign_approvals_open_item ON dbo.off_page_campaign_approvals (campaign_item_id) WHERE campaign_item_id IS NOT NULL AND status IN (N''Pending'', N''InReview'')');

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.off_page_campaign_approvals') AND name = N'UX_off_page_campaign_approvals_round')
   AND NOT EXISTS (SELECT 1 FROM dbo.off_page_campaign_approvals GROUP BY campaign_id, campaign_item_id, approval_sequence HAVING COUNT(*) > 1)
    EXEC (N'CREATE UNIQUE INDEX UX_off_page_campaign_approvals_round ON dbo.off_page_campaign_approvals (campaign_id, campaign_item_id, approval_sequence)');

/* ---- 3. immutable reviewed snapshot ---- */
IF OBJECT_ID(N'dbo.TR_off_page_campaign_approvals_snapshot_immutable', N'TR') IS NULL
    EXEC (N'CREATE TRIGGER dbo.TR_off_page_campaign_approvals_snapshot_immutable ON dbo.off_page_campaign_approvals AFTER UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM inserted)
    BEGIN
        THROW 51074, ''Campaign approvals are never deleted.'', 1;
    END;
    IF EXISTS (SELECT 1 FROM deleted d JOIN inserted i ON i.id = d.id
               WHERE ISNULL(i.approved_snapshot_json, N'''') <> ISNULL(d.approved_snapshot_json, N'''')
                  OR i.approval_sequence <> d.approval_sequence OR i.campaign_id <> d.campaign_id OR i.submitted_by_user_id <> d.submitted_by_user_id)
    BEGIN
        THROW 51075, ''The reviewed campaign snapshot is immutable; submit a new approval round instead.'', 1;
    END;
END');
