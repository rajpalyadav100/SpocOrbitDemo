/*
DG-OFF-012 - ROI reconcile (forward-only, additive, idempotent). V074 stays untouched.

Adds only what V074 deliberately left open, using object types verified in V070 (off_page_campaigns.id and
off_page_campaign_items.id are UNIQUEIDENTIFIER primary keys):
  1. Verified foreign keys from costs / attribution events / snapshots to campaigns and campaign items.
  2. One live cost record per invoice/reference number per website (cancelled and rejected costs free the reference).
  3. Rules that must hold even if the service layer is bypassed:
       - a Paid cost has a paid_at date;
       - a monetary value always carries a currency;
       - organic-search traffic is never Attributed/Assisted to a campaign (it stays separate from referral).
Optional prospect_id / backlink_id foreign keys are NOT added: their referenced keys were not re-verified for this ticket,
so organization/website consistency for them is enforced in the service layer.
Organization/website consistency of campaign references is enforced in the service layer (no composite keys).
*/

/* 1. Foreign keys (campaign / campaign item) */
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_off_page_campaign_costs_campaign')
    ALTER TABLE dbo.off_page_campaign_costs ADD CONSTRAINT FK_off_page_campaign_costs_campaign
        FOREIGN KEY (campaign_id) REFERENCES dbo.off_page_campaigns(id);

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_off_page_campaign_costs_item')
    ALTER TABLE dbo.off_page_campaign_costs ADD CONSTRAINT FK_off_page_campaign_costs_item
        FOREIGN KEY (campaign_item_id) REFERENCES dbo.off_page_campaign_items(id);

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_off_page_attribution_events_campaign')
    ALTER TABLE dbo.off_page_attribution_events ADD CONSTRAINT FK_off_page_attribution_events_campaign
        FOREIGN KEY (campaign_id) REFERENCES dbo.off_page_campaigns(id);

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_off_page_attribution_events_item')
    ALTER TABLE dbo.off_page_attribution_events ADD CONSTRAINT FK_off_page_attribution_events_item
        FOREIGN KEY (campaign_item_id) REFERENCES dbo.off_page_campaign_items(id);

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_off_page_roi_snapshots_campaign')
    ALTER TABLE dbo.off_page_roi_snapshots ADD CONSTRAINT FK_off_page_roi_snapshots_campaign
        FOREIGN KEY (campaign_id) REFERENCES dbo.off_page_campaigns(id);

/* 2. One live cost record per reference number per website */
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_off_page_campaign_costs_reference' AND object_id = OBJECT_ID(N'dbo.off_page_campaign_costs'))
BEGIN
    IF EXISTS
    (
        SELECT 1 FROM dbo.off_page_campaign_costs
        WHERE reference_number IS NOT NULL AND cost_status NOT IN (N'Cancelled', N'Rejected')
        GROUP BY organization_id, website_id, reference_number
        HAVING COUNT(*) > 1
    )
        THROW 50761, N'V076: duplicate live cost reference numbers exist; resolve them before applying the unique index.', 1;

    CREATE UNIQUE INDEX UX_off_page_campaign_costs_reference
        ON dbo.off_page_campaign_costs (organization_id, website_id, reference_number)
        -- Filtered-index predicates cannot use NOT IN, so the live statuses are listed explicitly (everything except Cancelled and Rejected).
        WHERE reference_number IS NOT NULL
          AND cost_status IN (N'Estimated', N'PendingApproval', N'Approved', N'Committed', N'Invoiced', N'Paid');
END;

/* 3. Integrity rules */
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_off_page_campaign_costs_paid')
    ALTER TABLE dbo.off_page_campaign_costs ADD CONSTRAINT CK_off_page_campaign_costs_paid
        CHECK (cost_status <> N'Paid' OR paid_at IS NOT NULL);

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_off_page_attribution_events_value_currency')
    ALTER TABLE dbo.off_page_attribution_events ADD CONSTRAINT CK_off_page_attribution_events_value_currency
        CHECK (conversion_value IS NULL OR currency_code IS NOT NULL);

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_off_page_attribution_events_organic_unattributed')
    ALTER TABLE dbo.off_page_attribution_events ADD CONSTRAINT CK_off_page_attribution_events_organic_unattributed
        CHECK (source_channel <> N'OrganicSearch' OR attribution_status NOT IN (N'Attributed', N'Assisted'));
