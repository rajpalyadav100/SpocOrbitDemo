/*
 BE-OFF-008 (DG-OFF-008) V069 - reconcile the V066 CRM draft with the approved CRM behaviour.
 Forward-only, additive and idempotent. V066 is never edited.

 1. Prospect status model: replace CK_offpage_prospects_status with the single status model
    (new, qualified, in_outreach, follow_up, replied, positive, not_interested, converted,
    do_not_contact, unsubscribed, invalid, archived). Rows written under the V066 draft vocabulary are
    mapped (no CRM code wrote to the table before this migration).
 2. Contacts: source type, last verified date and verification method; unique active email per prospect.
 3. Suppression: revoke audit columns (actor, time, reason); one active row per scope and value.
 4. Prospects: one non-archived prospect per (organization, website, normalized domain).
 Unique indexes are created only when no duplicate rows exist, so the script never fails on data.
*/
SET XACT_ABORT ON;

/* ---- 1. status model ---- */
IF OBJECT_ID(N'dbo.off_page_prospects', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.check_constraints
                   WHERE name = N'CK_offpage_prospects_status' AND parent_object_id = OBJECT_ID(N'dbo.off_page_prospects')
                     AND definition LIKE N'%in_outreach%')
BEGIN
    IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_offpage_prospects_status' AND parent_object_id = OBJECT_ID(N'dbo.off_page_prospects'))
        ALTER TABLE dbo.off_page_prospects DROP CONSTRAINT CK_offpage_prospects_status;

    UPDATE dbo.off_page_prospects
    SET status = CASE status
                    WHEN N'researching'    THEN N'new'
                    WHEN N'outreach_ready' THEN N'qualified'
                    WHEN N'contacted'      THEN N'in_outreach'
                    WHEN N'negotiating'    THEN N'replied'
                    WHEN N'won'            THEN N'replied'
                    WHEN N'closed'         THEN N'archived'
                    WHEN N'blocked'        THEN N'invalid'
                    ELSE status END;

    ALTER TABLE dbo.off_page_prospects ADD CONSTRAINT CK_offpage_prospects_status CHECK (status IN
        (N'new', N'qualified', N'in_outreach', N'follow_up', N'replied', N'positive', N'not_interested',
         N'converted', N'do_not_contact', N'unsubscribed', N'invalid', N'archived'));
END;

/* ---- 2. contact columns ---- */
IF OBJECT_ID(N'dbo.off_page_prospect_contacts', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.off_page_prospect_contacts', N'contact_source_type') IS NULL
        ALTER TABLE dbo.off_page_prospect_contacts ADD contact_source_type NVARCHAR(30) NULL;
    IF COL_LENGTH(N'dbo.off_page_prospect_contacts', N'last_verified_at') IS NULL
        ALTER TABLE dbo.off_page_prospect_contacts ADD last_verified_at DATETIMEOFFSET(7) NULL;
    IF COL_LENGTH(N'dbo.off_page_prospect_contacts', N'verification_method') IS NULL
        ALTER TABLE dbo.off_page_prospect_contacts ADD verification_method NVARCHAR(40) NULL;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.off_page_prospect_contacts') AND name = N'UX_offpage_contacts_prospect_email')
       AND NOT EXISTS (SELECT 1 FROM dbo.off_page_prospect_contacts WHERE normalized_email IS NOT NULL AND is_active = 1
                       GROUP BY prospect_id, normalized_email HAVING COUNT(*) > 1)
        EXEC (N'CREATE UNIQUE INDEX UX_offpage_contacts_prospect_email ON dbo.off_page_prospect_contacts(prospect_id, normalized_email)
                WHERE normalized_email IS NOT NULL AND is_active = 1');
END;

/* ---- 3. suppression revoke audit + one active row per scope and value ---- */
IF OBJECT_ID(N'dbo.off_page_suppression_list', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.off_page_suppression_list', N'revoked_at') IS NULL
        ALTER TABLE dbo.off_page_suppression_list ADD revoked_at DATETIMEOFFSET(7) NULL;
    IF COL_LENGTH(N'dbo.off_page_suppression_list', N'revoked_by') IS NULL
        ALTER TABLE dbo.off_page_suppression_list ADD revoked_by UNIQUEIDENTIFIER NULL;
    IF COL_LENGTH(N'dbo.off_page_suppression_list', N'revoke_reason') IS NULL
        ALTER TABLE dbo.off_page_suppression_list ADD revoke_reason NVARCHAR(1000) NULL;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.off_page_suppression_list') AND name = N'UX_offpage_suppression_active')
       AND NOT EXISTS (SELECT 1 FROM dbo.off_page_suppression_list WHERE is_active = 1
                       GROUP BY organization_id, suppression_type, value_hash, scope, website_id HAVING COUNT(*) > 1)
        EXEC (N'CREATE UNIQUE INDEX UX_offpage_suppression_active ON dbo.off_page_suppression_list(organization_id, suppression_type, value_hash, scope, website_id)
                WHERE is_active = 1');
END;

/* ---- 4. prospect dedupe ---- */
IF OBJECT_ID(N'dbo.off_page_prospects', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.off_page_prospects') AND name = N'UX_offpage_prospects_domain')
   AND NOT EXISTS (SELECT 1 FROM dbo.off_page_prospects WHERE normalized_domain IS NOT NULL AND status <> N'archived'
                   GROUP BY organization_id, website_id, normalized_domain HAVING COUNT(*) > 1)
    EXEC (N'CREATE UNIQUE INDEX UX_offpage_prospects_domain ON dbo.off_page_prospects(organization_id, website_id, normalized_domain)
            WHERE normalized_domain IS NOT NULL AND status <> N''archived''');
