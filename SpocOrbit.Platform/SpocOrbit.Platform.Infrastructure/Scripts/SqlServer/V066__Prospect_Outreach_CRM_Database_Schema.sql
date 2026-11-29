/*
 DG-OFF-008 — AI Outreach and Prospect CRM
 SpocOrbit | SQL Server | existing MVC monolith | dbo schema

 Scope: exactly five tables:
  dbo.off_page_prospects
  dbo.off_page_prospect_contacts
  dbo.off_page_outreach_messages
  dbo.off_page_prospect_activities
  dbo.off_page_suppression_list

 Review assumptions before deployment:
 - dbo.websites(id) is UNIQUEIDENTIFIER (confirmed from prior schema context).
 - Existing organization, user, credential, AI, worker, scheduler, audit and
   campaign tables are not recreated. References to their IDs are logical
   until deployed names/types/FKs have been inspected.
 - DG-OFF-007 opportunities are linked by ID; FK is added only if that table
   exists with the expected primary key. No backlink is assumed acquired.
 - SQL Server 2016+ (ISJSON), SQL Server 2012+ (DATETIMEOFFSET).
 - This is a migration draft, not an executed migration.
 - Outreach is approval-gated; creating a message never sends it.
*/
SET XACT_ABORT ON;
GO
BEGIN TRY
 BEGIN TRANSACTION;

 IF OBJECT_ID(N'dbo.off_page_prospects',N'U') IS NULL
 BEGIN
  CREATE TABLE dbo.off_page_prospects (
   id UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_offpage_prospects_id DEFAULT NEWSEQUENTIALID(),
   organization_id UNIQUEIDENTIFIER NOT NULL,
   website_id UNIQUEIDENTIFIER NOT NULL,
   opportunity_id UNIQUEIDENTIFIER NULL,
   display_name NVARCHAR(250) NOT NULL,
   organization_name NVARCHAR(250) NULL,
   domain NVARCHAR(253) NULL,
   normalized_domain NVARCHAR(253) NULL,
   website_url NVARCHAR(2048) NULL,
   industry NVARCHAR(150) NULL,
   country_code CHAR(2) NULL,
   language_code NVARCHAR(20) NULL,
   prospect_type NVARCHAR(40) NOT NULL CONSTRAINT DF_offpage_prospects_type DEFAULT N'publisher',
   source_type NVARCHAR(40) NOT NULL,
   source_reference NVARCHAR(250) NULL,
   source_url NVARCHAR(2048) NULL,
   suggested_target_url NVARCHAR(2048) NULL,
   suggested_approach NVARCHAR(3000) NULL,
   status NVARCHAR(30) NOT NULL CONSTRAINT DF_offpage_prospects_status DEFAULT N'new',
   priority NVARCHAR(20) NOT NULL CONSTRAINT DF_offpage_prospects_priority DEFAULT N'medium',
   owner_user_id UNIQUEIDENTIFIER NULL,
   last_contacted_at DATETIMEOFFSET(7) NULL,
   next_follow_up_at DATETIMEOFFSET(7) NULL,
   last_replied_at DATETIMEOFFSET(7) NULL,
   notes NVARCHAR(3000) NULL,
   tags_json NVARCHAR(MAX) NULL,
   created_by UNIQUEIDENTIFIER NULL,
   updated_by UNIQUEIDENTIFIER NULL,
   created_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_offpage_prospects_created DEFAULT SYSDATETIMEOFFSET(),
   updated_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_offpage_prospects_updated DEFAULT SYSDATETIMEOFFSET(),
   row_version ROWVERSION NOT NULL,
   CONSTRAINT PK_off_page_prospects PRIMARY KEY CLUSTERED(id),
   CONSTRAINT UQ_offpage_prospects_scope UNIQUE(id,organization_id,website_id),
   CONSTRAINT FK_offpage_prospects_website FOREIGN KEY(website_id) REFERENCES dbo.websites(id),
   CONSTRAINT CK_offpage_prospects_type CHECK(prospect_type IN (N'publisher',N'editor',N'organization',N'partner',N'directory',N'other')),
   CONSTRAINT CK_offpage_prospects_source CHECK(source_type IN (N'opportunity',N'internal_discovery',N'competitor',N'manual',N'import',N'other')),
   CONSTRAINT CK_offpage_prospects_status CHECK(status IN (N'new',N'researching',N'qualified',N'outreach_ready',N'contacted',N'replied',N'negotiating',N'won',N'not_interested',N'closed',N'blocked')),
   CONSTRAINT CK_offpage_prospects_priority CHECK(priority IN(N'low',N'medium',N'high',N'critical')),
   CONSTRAINT CK_offpage_prospects_tags CHECK(tags_json IS NULL OR ISJSON(tags_json)=1)
  );
 END;

 IF OBJECT_ID(N'dbo.off_page_prospect_contacts',N'U') IS NULL
 BEGIN
  CREATE TABLE dbo.off_page_prospect_contacts (
   id UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_offpage_contacts_id DEFAULT NEWSEQUENTIALID(),
   organization_id UNIQUEIDENTIFIER NOT NULL,
   website_id UNIQUEIDENTIFIER NOT NULL,
   prospect_id UNIQUEIDENTIFIER NOT NULL,
   full_name NVARCHAR(200) NULL,
   job_title NVARCHAR(200) NULL,
   email NVARCHAR(320) NULL,
   normalized_email NVARCHAR(320) NULL,
   email_hash VARBINARY(32) NULL,
   phone NVARCHAR(50) NULL,
   profile_url NVARCHAR(2048) NULL,
   contact_source_url NVARCHAR(2048) NULL,
   source_observed_at DATETIMEOFFSET(7) NULL,
   verification_status NVARCHAR(25) NOT NULL CONSTRAINT DF_offpage_contacts_verification DEFAULT N'unverified',
   lawful_basis NVARCHAR(40) NULL,
   lawful_basis_note NVARCHAR(1000) NULL,
   consent_status NVARCHAR(25) NOT NULL CONSTRAINT DF_offpage_contacts_consent DEFAULT N'unknown',
   consent_recorded_at DATETIMEOFFSET(7) NULL,
   consent_source NVARCHAR(500) NULL,
   do_not_contact BIT NOT NULL CONSTRAINT DF_offpage_contacts_dnc DEFAULT(0),
   is_primary BIT NOT NULL CONSTRAINT DF_offpage_contacts_primary DEFAULT(0),
   is_active BIT NOT NULL CONSTRAINT DF_offpage_contacts_active DEFAULT(1),
   notes NVARCHAR(2000) NULL,
   created_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_offpage_contacts_created DEFAULT SYSDATETIMEOFFSET(),
   updated_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_offpage_contacts_updated DEFAULT SYSDATETIMEOFFSET(),
   row_version ROWVERSION NOT NULL,
   CONSTRAINT PK_off_page_prospect_contacts PRIMARY KEY CLUSTERED(id),
   CONSTRAINT UQ_offpage_contacts_scope UNIQUE(id,organization_id,website_id),
   CONSTRAINT FK_offpage_contacts_prospect FOREIGN KEY(prospect_id,organization_id,website_id)
    REFERENCES dbo.off_page_prospects(id,organization_id,website_id),
   CONSTRAINT CK_offpage_contacts_verification CHECK(verification_status IN(N'unverified',N'verified',N'invalid',N'unknown')),
   CONSTRAINT CK_offpage_contacts_consent CHECK(consent_status IN(N'unknown',N'opted_in',N'opted_out',N'withdrawn')),
   CONSTRAINT CK_offpage_contacts_basis CHECK(lawful_basis IS NULL OR lawful_basis IN(N'consent',N'legitimate_interest',N'contract',N'other')),
   CONSTRAINT CK_offpage_contacts_hash CHECK(email_hash IS NULL OR DATALENGTH(email_hash)=32),
   CONSTRAINT CK_offpage_contacts_email CHECK(email IS NULL OR LEN(LTRIM(RTRIM(email)))>0)
  );
 END;

 IF OBJECT_ID(N'dbo.off_page_outreach_messages',N'U') IS NULL
 BEGIN
  CREATE TABLE dbo.off_page_outreach_messages (
   id UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_offpage_messages_id DEFAULT NEWSEQUENTIALID(),
   organization_id UNIQUEIDENTIFIER NOT NULL,
   website_id UNIQUEIDENTIFIER NOT NULL,
   prospect_id UNIQUEIDENTIFIER NOT NULL,
   contact_id UNIQUEIDENTIFIER NULL,
   campaign_id UNIQUEIDENTIFIER NULL,
   parent_message_id UNIQUEIDENTIFIER NULL,
   thread_key NVARCHAR(200) NULL,
   direction NVARCHAR(12) NOT NULL CONSTRAINT DF_offpage_messages_direction DEFAULT N'outbound',
   channel NVARCHAR(20) NOT NULL CONSTRAINT DF_offpage_messages_channel DEFAULT N'email',
   subject NVARCHAR(500) NULL,
   body_text NVARCHAR(MAX) NULL,
   body_html NVARCHAR(MAX) NULL,
   message_purpose NVARCHAR(30) NOT NULL CONSTRAINT DF_offpage_messages_purpose DEFAULT N'initial',
   ai_generated BIT NOT NULL CONSTRAINT DF_offpage_messages_ai DEFAULT(0),
   ai_model_reference NVARCHAR(200) NULL,
   prompt_version NVARCHAR(100) NULL,
   ai_run_reference NVARCHAR(200) NULL,
   status NVARCHAR(25) NOT NULL CONSTRAINT DF_offpage_messages_status DEFAULT N'draft',
   approval_status NVARCHAR(25) NOT NULL CONSTRAINT DF_offpage_messages_approval DEFAULT N'not_requested',
   approval_requested_by UNIQUEIDENTIFIER NULL,
   approval_requested_at DATETIMEOFFSET(7) NULL,
   approved_by UNIQUEIDENTIFIER NULL,
   approved_at DATETIMEOFFSET(7) NULL,
   rejected_by UNIQUEIDENTIFIER NULL,
   rejected_at DATETIMEOFFSET(7) NULL,
   rejection_reason NVARCHAR(1000) NULL,
   sender_identity_reference NVARCHAR(250) NULL,
   provider_message_id NVARCHAR(250) NULL,
   idempotency_key NVARCHAR(150) NULL,
   scheduled_at DATETIMEOFFSET(7) NULL,
   sent_at DATETIMEOFFSET(7) NULL,
   delivered_at DATETIMEOFFSET(7) NULL,
   replied_at DATETIMEOFFSET(7) NULL,
   failed_at DATETIMEOFFSET(7) NULL,
   failure_code NVARCHAR(100) NULL,
   failure_detail NVARCHAR(2000) NULL,
   received_at DATETIMEOFFSET(7) NULL,
   created_by UNIQUEIDENTIFIER NULL,
   updated_by UNIQUEIDENTIFIER NULL,
   created_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_offpage_messages_created DEFAULT SYSDATETIMEOFFSET(),
   updated_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_offpage_messages_updated DEFAULT SYSDATETIMEOFFSET(),
   row_version ROWVERSION NOT NULL,
   CONSTRAINT PK_off_page_outreach_messages PRIMARY KEY CLUSTERED(id),
   CONSTRAINT UQ_offpage_messages_scope UNIQUE(id,organization_id,website_id),
   CONSTRAINT FK_offpage_messages_prospect FOREIGN KEY(prospect_id,organization_id,website_id)
    REFERENCES dbo.off_page_prospects(id,organization_id,website_id),
   CONSTRAINT FK_offpage_messages_contact FOREIGN KEY(contact_id,organization_id,website_id)
    REFERENCES dbo.off_page_prospect_contacts(id,organization_id,website_id),
   CONSTRAINT FK_offpage_messages_parent FOREIGN KEY(parent_message_id,organization_id,website_id)
    REFERENCES dbo.off_page_outreach_messages(id,organization_id,website_id),
   CONSTRAINT CK_offpage_messages_direction CHECK(direction IN(N'outbound',N'inbound')),
   CONSTRAINT CK_offpage_messages_channel CHECK(channel IN(N'email',N'other')),
   CONSTRAINT CK_offpage_messages_purpose CHECK(message_purpose IN(N'initial',N'follow_up',N'reply',N'other')),
   CONSTRAINT CK_offpage_messages_status CHECK(status IN(N'draft',N'pending_approval',N'approved',N'scheduled',N'sending',N'sent',N'delivered',N'replied',N'failed',N'cancelled',N'received')),
   CONSTRAINT CK_offpage_messages_approval CHECK(approval_status IN(N'not_requested',N'pending',N'approved',N'rejected')),
   CONSTRAINT CK_offpage_messages_send_approval CHECK(direction<>N'outbound' OR status NOT IN(N'approved',N'scheduled',N'sending',N'sent',N'delivered',N'replied') OR (approval_status=N'approved' AND approved_by IS NOT NULL AND approved_at IS NOT NULL)),
   CONSTRAINT CK_offpage_messages_sent_time CHECK(direction<>N'outbound' OR status NOT IN(N'sent',N'delivered',N'replied') OR sent_at IS NOT NULL),
   CONSTRAINT CK_offpage_messages_received_time CHECK(direction<>N'inbound' OR status<>N'received' OR received_at IS NOT NULL)
  );
 END;

 IF OBJECT_ID(N'dbo.off_page_prospect_activities',N'U') IS NULL
 BEGIN
  CREATE TABLE dbo.off_page_prospect_activities (
   id UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_offpage_activities_id DEFAULT NEWSEQUENTIALID(),
   organization_id UNIQUEIDENTIFIER NOT NULL,
   website_id UNIQUEIDENTIFIER NOT NULL,
   prospect_id UNIQUEIDENTIFIER NOT NULL,
   contact_id UNIQUEIDENTIFIER NULL,
   message_id UNIQUEIDENTIFIER NULL,
   activity_type NVARCHAR(40) NOT NULL,
   activity_summary NVARCHAR(1000) NOT NULL,
   activity_details_json NVARCHAR(MAX) NULL,
   previous_status NVARCHAR(30) NULL,
   new_status NVARCHAR(30) NULL,
   actor_user_id UNIQUEIDENTIFIER NULL,
   actor_type NVARCHAR(20) NOT NULL CONSTRAINT DF_offpage_activities_actor DEFAULT N'user',
   source_reference NVARCHAR(250) NULL,
   occurred_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_offpage_activities_occurred DEFAULT SYSDATETIMEOFFSET(),
   created_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_offpage_activities_created DEFAULT SYSDATETIMEOFFSET(),
   CONSTRAINT PK_off_page_prospect_activities PRIMARY KEY CLUSTERED(id),
   CONSTRAINT FK_offpage_activities_prospect FOREIGN KEY(prospect_id,organization_id,website_id)
    REFERENCES dbo.off_page_prospects(id,organization_id,website_id),
   CONSTRAINT FK_offpage_activities_contact FOREIGN KEY(contact_id,organization_id,website_id)
    REFERENCES dbo.off_page_prospect_contacts(id,organization_id,website_id),
   CONSTRAINT FK_offpage_activities_message FOREIGN KEY(message_id,organization_id,website_id)
    REFERENCES dbo.off_page_outreach_messages(id,organization_id,website_id),
   CONSTRAINT CK_offpage_activities_type CHECK(activity_type IN(N'created',N'updated',N'assigned',N'qualified',N'note',N'contact_added',N'contact_updated',N'draft_created',N'approval_requested',N'approved',N'rejected',N'scheduled',N'message_sent',N'message_received',N'message_failed',N'reply_classified',N'follow_up_due',N'follow_up_completed',N'status_changed',N'suppressed',N'unsuppressed',N'closed',N'other')),
   CONSTRAINT CK_offpage_activities_actor CHECK(actor_type IN(N'user',N'system',N'worker',N'ai')),
   CONSTRAINT CK_offpage_activities_json CHECK(activity_details_json IS NULL OR ISJSON(activity_details_json)=1)
  );
 END;

 IF OBJECT_ID(N'dbo.off_page_suppression_list',N'U') IS NULL
 BEGIN
  CREATE TABLE dbo.off_page_suppression_list (
   id UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_offpage_suppression_id DEFAULT NEWSEQUENTIALID(),
   organization_id UNIQUEIDENTIFIER NOT NULL,
   website_id UNIQUEIDENTIFIER NULL,
   scope NVARCHAR(20) NOT NULL CONSTRAINT DF_offpage_suppression_scope DEFAULT N'organization',
   suppression_type NVARCHAR(20) NOT NULL,
   normalized_value NVARCHAR(320) NOT NULL,
   value_hash VARBINARY(32) NOT NULL,
   reason NVARCHAR(40) NOT NULL,
   reason_note NVARCHAR(1000) NULL,
   source_message_id UNIQUEIDENTIFIER NULL,
   source_reference NVARCHAR(250) NULL,
   effective_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_offpage_suppression_effective DEFAULT SYSDATETIMEOFFSET(),
   expires_at DATETIMEOFFSET(7) NULL,
   is_active BIT NOT NULL CONSTRAINT DF_offpage_suppression_active DEFAULT(1),
   created_by UNIQUEIDENTIFIER NULL,
   created_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_offpage_suppression_created DEFAULT SYSDATETIMEOFFSET(),
   updated_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_offpage_suppression_updated DEFAULT SYSDATETIMEOFFSET(),
   CONSTRAINT PK_off_page_suppression_list PRIMARY KEY CLUSTERED(id),
   CONSTRAINT FK_offpage_suppression_website FOREIGN KEY(website_id) REFERENCES dbo.websites(id),
   CONSTRAINT CK_offpage_suppression_scope CHECK((scope=N'organization' AND website_id IS NULL) OR (scope=N'website' AND website_id IS NOT NULL)),
   CONSTRAINT CK_offpage_suppression_type CHECK(suppression_type IN(N'email',N'domain')),
   CONSTRAINT CK_offpage_suppression_reason CHECK(reason IN(N'opt_out',N'unsubscribe',N'complaint',N'bounce',N'legal',N'manual',N'other')),
   CONSTRAINT CK_offpage_suppression_hash CHECK(DATALENGTH(value_hash)=32),
   CONSTRAINT CK_offpage_suppression_expiry CHECK(expires_at IS NULL OR expires_at>effective_at)
  );
 END;

 /* Optional FK to DG-OFF-007: only add if its exact deployed key is confirmed. */
 IF OBJECT_ID(N'dbo.off_page_opportunities',N'U') IS NOT NULL
    AND COL_LENGTH(N'dbo.off_page_opportunities',N'id') IS NOT NULL
    AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name=N'FK_offpage_prospects_opportunity')
 BEGIN
  /* Intentionally deferred: FK creation must first verify tenant/site composite
     key, deployed schema and orphan data. Implement in integration migration. */
  PRINT N'Opportunity FK deferred until deployed DG-OFF-007 schema and tenant key are verified.';
 END;

 /* Indexes — rerunnable when tables already exist */
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.off_page_prospects') AND name=N'IX_offpage_prospects_scope_status')
  CREATE INDEX IX_offpage_prospects_scope_status ON dbo.off_page_prospects(organization_id,website_id,status,priority,created_at DESC) INCLUDE(display_name,normalized_domain,owner_user_id,opportunity_id);
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.off_page_prospects') AND name=N'IX_offpage_prospects_domain')
  CREATE INDEX IX_offpage_prospects_domain ON dbo.off_page_prospects(organization_id,website_id,normalized_domain) INCLUDE(status,opportunity_id);
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.off_page_prospects') AND name=N'IX_offpage_prospects_followup')
  CREATE INDEX IX_offpage_prospects_followup ON dbo.off_page_prospects(organization_id,website_id,next_follow_up_at) INCLUDE(status,owner_user_id) WHERE next_follow_up_at IS NOT NULL;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.off_page_prospect_contacts') AND name=N'IX_offpage_contacts_prospect')
  CREATE INDEX IX_offpage_contacts_prospect ON dbo.off_page_prospect_contacts(prospect_id,is_active,is_primary) INCLUDE(full_name,normalized_email,consent_status,do_not_contact);
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.off_page_prospect_contacts') AND name=N'UX_offpage_contacts_primary')
  CREATE UNIQUE INDEX UX_offpage_contacts_primary ON dbo.off_page_prospect_contacts(prospect_id) WHERE is_primary=1 AND is_active=1;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.off_page_prospect_contacts') AND name=N'IX_offpage_contacts_email_hash')
  CREATE INDEX IX_offpage_contacts_email_hash ON dbo.off_page_prospect_contacts(organization_id,email_hash) WHERE email_hash IS NOT NULL;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.off_page_outreach_messages') AND name=N'IX_offpage_messages_prospect')
  CREATE INDEX IX_offpage_messages_prospect ON dbo.off_page_outreach_messages(prospect_id,created_at DESC) INCLUDE(status,direction,approval_status,contact_id);
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.off_page_outreach_messages') AND name=N'IX_offpage_messages_approval')
  CREATE INDEX IX_offpage_messages_approval ON dbo.off_page_outreach_messages(organization_id,website_id,approval_status,status,created_at DESC);
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.off_page_outreach_messages') AND name=N'IX_offpage_messages_schedule')
  CREATE INDEX IX_offpage_messages_schedule ON dbo.off_page_outreach_messages(scheduled_at,status) INCLUDE(organization_id,website_id,prospect_id,contact_id) WHERE scheduled_at IS NOT NULL;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.off_page_outreach_messages') AND name=N'UX_offpage_messages_idempotency')
  CREATE UNIQUE INDEX UX_offpage_messages_idempotency ON dbo.off_page_outreach_messages(organization_id,idempotency_key) WHERE idempotency_key IS NOT NULL;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.off_page_prospect_activities') AND name=N'IX_offpage_activities_prospect')
  CREATE INDEX IX_offpage_activities_prospect ON dbo.off_page_prospect_activities(prospect_id,occurred_at DESC) INCLUDE(activity_type,actor_type,message_id);
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.off_page_suppression_list') AND name=N'IX_offpage_suppression_lookup')
  CREATE INDEX IX_offpage_suppression_lookup ON dbo.off_page_suppression_list(organization_id,suppression_type,value_hash,is_active,scope,website_id) INCLUDE(effective_at,expires_at,reason);

 COMMIT TRANSACTION;
END TRY
BEGIN CATCH
 IF @@TRANCOUNT>0 ROLLBACK TRANSACTION;
 THROW;
END CATCH;
GO

/*
 REQUIRED APPLICATION-SERVICE GUARANTEES (not enforced by SQL CHECK alone)

 1. Verify website belongs to organization on every write/read and in jobs.
 2. A prospect's opportunity_id must belong to same organization/website.
    A link to DG-OFF-007 opportunity is optional, never a verified backlink.
 3. A contact_id on a message must belong to the SAME prospect, not just tenant;
    similarly activity contact/message references must match activity prospect.
 4. Normalize email using a documented policy, hash with SHA-256 and apply
    consistent normalization for suppression matching. Preserve audit records.
 5. Check suppression at draft approval AND immediately before each send,
    including org-wide and website-level email/domain suppressions, expiration,
    contact do_not_contact, consent status, applicable lawful basis, local law,
    opt-out and channel restrictions. Never send to opted-out contacts.
 6. No outreach is sent automatically when a prospect/opportunity is created.
    Outbound sending requires authorized human approval; enforce approval
    policy in the sender, not just the message UI. Never bypass suppression.
 7. Respect applicable anti-spam/privacy law, sender identity, opt-out,
    unsubscribe and complaint handling. Do not scrape private contacts.
 8. Integrate existing email/credential, background worker, scheduling,
    notifications, AI gateway and usage-metering infrastructure.
 9. Draft, approved, scheduled, sending, sent, delivered, replied, failed,
    cancelled and inbound-received transitions must be validated in service.
    Do not infer delivery from provider acceptance or infer reply from opens.
 10. Persist message status/provider IDs idempotently; classify replies using
     existing AI gateway only when configured and permitted; preserve original.
 11. Maintain immutable activity records for decisions, sends, replies,
     suppression changes and prospect status transitions; use existing audit.
 12. Suppression must be checked by hashed normalized value, including domain
     matching; avoid duplicates and handle concurrent opt-outs atomically.
 13. Suppression records may need longer retention than contact records for
     compliance. Define retention and privacy policy with product owner.
 14. No campaign table, sender credentials, approval policy, job queue, user,
     organization or backlink table is recreated here.
 15. This migration creates missing tables but does not reconcile existing
     partial tables. Inspect production schema and generate ALTER migrations
     if any table already exists with different columns/constraints.
*/
