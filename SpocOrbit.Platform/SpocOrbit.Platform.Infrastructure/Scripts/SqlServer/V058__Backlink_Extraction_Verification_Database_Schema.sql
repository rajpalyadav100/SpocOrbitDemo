/*
 DG-OFF-003 — Backlink Extraction, Indexing and Verification
 SQL Server / existing SpocOrbit MVC monolith / dbo schema.

 Reuses dbo.websites and DG-OFF-002 discovery tables:
 dbo.off_page_discovered_domains, dbo.off_page_discovered_pages,
 dbo.off_page_discovery_runs.

 Reconcile referenced objects and types with the live database before deployment.
 Tenant and cross-record ownership consistency must be validated by the application.
*/
SET XACT_ABORT ON;
GO
BEGIN TRY
 BEGIN TRANSACTION;

 IF OBJECT_ID(N'dbo.off_page_backlinks', N'U') IS NULL
 BEGIN
  CREATE TABLE dbo.off_page_backlinks
  (
   id UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_off_page_backlinks_id DEFAULT NEWSEQUENTIALID(),
   organization_id UNIQUEIDENTIFIER NOT NULL,
   website_id UNIQUEIDENTIFIER NOT NULL,
   discovered_domain_id UNIQUEIDENTIFIER NULL,
   discovered_page_id UNIQUEIDENTIFIER NULL,
   discovery_run_id UNIQUEIDENTIFIER NULL,

   source_domain NVARCHAR(253) NOT NULL,
   source_url NVARCHAR(2048) NOT NULL,
   normalized_source_url NVARCHAR(2048) NOT NULL,
   source_url_hash BINARY(32) NOT NULL,
   target_url NVARCHAR(2048) NOT NULL,
   normalized_target_url NVARCHAR(2048) NOT NULL,
   target_url_hash BINARY(32) NOT NULL,

   anchor_text NVARCHAR(2000) NULL,
   link_rel NVARCHAR(500) NULL,
   link_type NVARCHAR(30) NOT NULL CONSTRAINT DF_off_page_backlinks_link_type DEFAULT(N'unknown'),
   placement_type NVARCHAR(40) NULL,
   is_image_link BIT NOT NULL CONSTRAINT DF_off_page_backlinks_is_image_link DEFAULT(0),
   image_alt_text NVARCHAR(1000) NULL,
   source_http_status SMALLINT NULL,
   target_http_status SMALLINT NULL,
   source_canonical_url NVARCHAR(2048) NULL,

   status NVARCHAR(30) NOT NULL CONSTRAINT DF_off_page_backlinks_status DEFAULT(N'discovered'),
   first_seen_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_backlinks_first_seen DEFAULT(SYSDATETIMEOFFSET()),
   last_seen_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_backlinks_last_seen DEFAULT(SYSDATETIMEOFFSET()),
   last_checked_at DATETIMEOFFSET(7) NULL,
   lost_at DATETIMEOFFSET(7) NULL,
   created_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_backlinks_created_at DEFAULT(SYSDATETIMEOFFSET()),
   updated_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_backlinks_updated_at DEFAULT(SYSDATETIMEOFFSET()),

   CONSTRAINT PK_off_page_backlinks PRIMARY KEY CLUSTERED(id),
   CONSTRAINT FK_off_page_backlinks_websites FOREIGN KEY(website_id) REFERENCES dbo.websites(id),
   CONSTRAINT FK_off_page_backlinks_domains FOREIGN KEY(discovered_domain_id) REFERENCES dbo.off_page_discovered_domains(id),
   CONSTRAINT FK_off_page_backlinks_pages FOREIGN KEY(discovered_page_id) REFERENCES dbo.off_page_discovered_pages(id),
   CONSTRAINT FK_off_page_backlinks_runs FOREIGN KEY(discovery_run_id) REFERENCES dbo.off_page_discovery_runs(id),
   CONSTRAINT UQ_off_page_backlinks_website_source_target UNIQUE(website_id, source_url_hash, target_url_hash),
   CONSTRAINT CK_off_page_backlinks_link_type CHECK(link_type IN(N'dofollow',N'nofollow',N'sponsored',N'ugc',N'mixed',N'unknown')),
   CONSTRAINT CK_off_page_backlinks_status CHECK(status IN(N'discovered',N'active',N'lost',N'broken',N'redirected',N'blocked',N'not_verified',N'excluded')),
   CONSTRAINT CK_off_page_backlinks_placement CHECK(placement_type IS NULL OR placement_type IN(N'content',N'author_bio',N'navigation',N'footer',N'sidebar',N'comment',N'directory',N'image',N'other')),
   CONSTRAINT CK_off_page_backlinks_source_http CHECK(source_http_status IS NULL OR source_http_status BETWEEN 100 AND 599),
   CONSTRAINT CK_off_page_backlinks_target_http CHECK(target_http_status IS NULL OR target_http_status BETWEEN 100 AND 599),
   CONSTRAINT CK_off_page_backlinks_seen_dates CHECK(last_seen_at >= first_seen_at)
  );
 END;

 IF OBJECT_ID(N'dbo.off_page_backlink_checks', N'U') IS NULL
 BEGIN
  CREATE TABLE dbo.off_page_backlink_checks
  (
   id UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_off_page_backlink_checks_id DEFAULT NEWSEQUENTIALID(),
   organization_id UNIQUEIDENTIFIER NOT NULL,
   website_id UNIQUEIDENTIFIER NOT NULL,
   backlink_id UNIQUEIDENTIFIER NOT NULL,
   check_type NVARCHAR(30) NOT NULL CONSTRAINT DF_off_page_backlink_checks_type DEFAULT(N'link_presence'),
   status NVARCHAR(30) NOT NULL CONSTRAINT DF_off_page_backlink_checks_status DEFAULT(N'queued'),
   checked_at DATETIMEOFFSET(7) NULL,
   next_check_at DATETIMEOFFSET(7) NULL,
   source_http_status SMALLINT NULL,
   target_http_status SMALLINT NULL,
   final_source_url NVARCHAR(2048) NULL,
   final_target_url NVARCHAR(2048) NULL,
   link_found BIT NULL,
   anchor_text_found NVARCHAR(2000) NULL,
   observed_rel NVARCHAR(500) NULL,
   observed_canonical_url NVARCHAR(2048) NULL,
   failure_code NVARCHAR(100) NULL,
   failure_message NVARCHAR(2000) NULL,
   response_metadata_json NVARCHAR(MAX) NULL,
   created_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_backlink_checks_created_at DEFAULT(SYSDATETIMEOFFSET()),

   CONSTRAINT PK_off_page_backlink_checks PRIMARY KEY CLUSTERED(id),
   CONSTRAINT FK_off_page_backlink_checks_websites FOREIGN KEY(website_id) REFERENCES dbo.websites(id),
   CONSTRAINT FK_off_page_backlink_checks_backlinks FOREIGN KEY(backlink_id) REFERENCES dbo.off_page_backlinks(id),
   CONSTRAINT CK_off_page_backlink_checks_type CHECK(check_type IN(N'link_presence',N'link_attributes',N'target_status',N'full_verification')),
   CONSTRAINT CK_off_page_backlink_checks_status CHECK(status IN(N'queued',N'running',N'passed',N'failed',N'not_found',N'blocked',N'error',N'cancelled')),
   CONSTRAINT CK_off_page_backlink_checks_source_http CHECK(source_http_status IS NULL OR source_http_status BETWEEN 100 AND 599),
   CONSTRAINT CK_off_page_backlink_checks_target_http CHECK(target_http_status IS NULL OR target_http_status BETWEEN 100 AND 599),
   CONSTRAINT CK_off_page_backlink_checks_json CHECK(response_metadata_json IS NULL OR ISJSON(response_metadata_json)=1)
  );
 END;

 IF OBJECT_ID(N'dbo.off_page_backlink_history', N'U') IS NULL
 BEGIN
  CREATE TABLE dbo.off_page_backlink_history
  (
   id UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_off_page_backlink_history_id DEFAULT NEWSEQUENTIALID(),
   organization_id UNIQUEIDENTIFIER NOT NULL,
   website_id UNIQUEIDENTIFIER NOT NULL,
   backlink_id UNIQUEIDENTIFIER NOT NULL,
   backlink_check_id UNIQUEIDENTIFIER NULL,
   event_type NVARCHAR(40) NOT NULL,
   previous_status NVARCHAR(30) NULL,
   current_status NVARCHAR(30) NULL,
   previous_source_url NVARCHAR(2048) NULL,
   current_source_url NVARCHAR(2048) NULL,
   previous_target_url NVARCHAR(2048) NULL,
   current_target_url NVARCHAR(2048) NULL,
   previous_anchor_text NVARCHAR(2000) NULL,
   current_anchor_text NVARCHAR(2000) NULL,
   previous_link_rel NVARCHAR(500) NULL,
   current_link_rel NVARCHAR(500) NULL,
   previous_link_type NVARCHAR(30) NULL,
   current_link_type NVARCHAR(30) NULL,
   details_json NVARCHAR(MAX) NULL,
   observed_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_backlink_history_observed DEFAULT(SYSDATETIMEOFFSET()),
   created_at DATETIMEOFFSET(7) NOT NULL CONSTRAINT DF_off_page_backlink_history_created DEFAULT(SYSDATETIMEOFFSET()),

   CONSTRAINT PK_off_page_backlink_history PRIMARY KEY CLUSTERED(id),
   CONSTRAINT FK_off_page_backlink_history_websites FOREIGN KEY(website_id) REFERENCES dbo.websites(id),
   CONSTRAINT FK_off_page_backlink_history_backlinks FOREIGN KEY(backlink_id) REFERENCES dbo.off_page_backlinks(id),
   CONSTRAINT FK_off_page_backlink_history_checks FOREIGN KEY(backlink_check_id) REFERENCES dbo.off_page_backlink_checks(id),
   CONSTRAINT CK_off_page_backlink_history_event CHECK(event_type IN(N'discovered',N'verified',N'lost',N'restored',N'attributes_changed',N'target_changed',N'source_redirected',N'status_changed',N'manual_update')),
   CONSTRAINT CK_off_page_backlink_history_previous_status CHECK(previous_status IS NULL OR previous_status IN(N'discovered',N'active',N'lost',N'broken',N'redirected',N'blocked',N'not_verified',N'excluded')),
   CONSTRAINT CK_off_page_backlink_history_current_status CHECK(current_status IS NULL OR current_status IN(N'discovered',N'active',N'lost',N'broken',N'redirected',N'blocked',N'not_verified',N'excluded')),
   CONSTRAINT CK_off_page_backlink_history_previous_type CHECK(previous_link_type IS NULL OR previous_link_type IN(N'dofollow',N'nofollow',N'sponsored',N'ugc',N'mixed',N'unknown')),
   CONSTRAINT CK_off_page_backlink_history_current_type CHECK(current_link_type IS NULL OR current_link_type IN(N'dofollow',N'nofollow',N'sponsored',N'ugc',N'mixed',N'unknown')),
   CONSTRAINT CK_off_page_backlink_history_json CHECK(details_json IS NULL OR ISJSON(details_json)=1)
  );
 END;

 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_off_page_backlinks_org_website_status' AND object_id=OBJECT_ID(N'dbo.off_page_backlinks'))
  CREATE INDEX IX_off_page_backlinks_org_website_status ON dbo.off_page_backlinks(organization_id,website_id,status) INCLUDE(source_domain,link_type,first_seen_at,last_seen_at,last_checked_at);

 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_off_page_backlinks_website_last_seen' AND object_id=OBJECT_ID(N'dbo.off_page_backlinks'))
  CREATE INDEX IX_off_page_backlinks_website_last_seen ON dbo.off_page_backlinks(website_id,last_seen_at DESC) INCLUDE(status,link_type,source_domain);

 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_off_page_backlinks_discovered_domain' AND object_id=OBJECT_ID(N'dbo.off_page_backlinks'))
  CREATE INDEX IX_off_page_backlinks_discovered_domain ON dbo.off_page_backlinks(discovered_domain_id) WHERE discovered_domain_id IS NOT NULL;

 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_off_page_backlink_checks_backlink_checked' AND object_id=OBJECT_ID(N'dbo.off_page_backlink_checks'))
  CREATE INDEX IX_off_page_backlink_checks_backlink_checked ON dbo.off_page_backlink_checks(backlink_id,created_at DESC) INCLUDE(status,check_type,checked_at,link_found);

 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_off_page_backlink_checks_org_status' AND object_id=OBJECT_ID(N'dbo.off_page_backlink_checks'))
  CREATE INDEX IX_off_page_backlink_checks_org_status ON dbo.off_page_backlink_checks(organization_id,website_id,status,created_at);

 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_off_page_backlink_history_backlink_observed' AND object_id=OBJECT_ID(N'dbo.off_page_backlink_history'))
  CREATE INDEX IX_off_page_backlink_history_backlink_observed ON dbo.off_page_backlink_history(backlink_id,observed_at DESC);

 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name=N'IX_off_page_backlink_history_org_website' AND object_id=OBJECT_ID(N'dbo.off_page_backlink_history'))
  CREATE INDEX IX_off_page_backlink_history_org_website ON dbo.off_page_backlink_history(organization_id,website_id,observed_at DESC) INCLUDE(backlink_id,event_type,current_status);

 COMMIT TRANSACTION;
END TRY
BEGIN CATCH
 IF @@TRANCOUNT>0 ROLLBACK TRANSACTION;
 THROW;
END CATCH;
GO

/*
 Application implementation requirements:
 1. Validate organization_id against dbo.websites.organization_id on every operation.
 2. Validate optional discovery domain/page/run references belong to the same website and organization.
 3. Validate check and history records belong to the same backlink, website and organization.
 4. Populate source_url_hash and target_url_hash using SHA-256 of canonical normalized URLs.
    On hash match, compare full normalized URLs before treating them as duplicates.
 5. A discovered link is not an acquired/active backlink until an accessible source page
    is checked and the link to the intended target is observed.
 6. Persist each verification attempt in off_page_backlink_checks; append state or
    attribute changes to off_page_backlink_history.
 7. Update backlink status and last_checked_at transactionally from verification results.
 8. Do not declare a link lost solely because a source page is temporarily unreachable;
    apply retry/grace-period policy.
 9. Respect robots.txt, rate limits and access restrictions during verification.
 10. Do not store full HTML response bodies in these tables.
*/
