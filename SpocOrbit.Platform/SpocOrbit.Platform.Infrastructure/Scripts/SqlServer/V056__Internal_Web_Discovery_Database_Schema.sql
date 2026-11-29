/*
    DG-OFF-002 — Internal Web Discovery and Crawling Engine
    Database schema:
      dbo.off_page_crawl_sources
      dbo.off_page_discovery_runs
      dbo.off_page_discovered_domains
      dbo.off_page_discovered_pages

    SQL Server | Existing SpocOrbit MVC monolith | Existing dbo schema

    Design notes:
      - Reuses dbo.websites and dbo.crawl_jobs.
      - Does not create a separate crawler, scheduler, organization or website table.
      - organization_id and website_id are retained on records for tenant-scoped
        filtering. The application must validate organization_id against
        dbo.websites.organization_id for every write and read.
      - A discovery run is associated with one configured crawl source.
        Create separate runs for separate sources, or extend the model after
        reviewing the actual discovery orchestration requirements.
      - Review existing table definitions and naming conventions before
        applying to production.
*/

SET XACT_ABORT ON;
GO

BEGIN TRY
    BEGIN TRANSACTION;

    /* ---------------------------------------------------------------
       1. Discovery sources
       --------------------------------------------------------------- */
    IF OBJECT_ID(N'dbo.off_page_crawl_sources', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.off_page_crawl_sources
        (
            id                  UNIQUEIDENTIFIER NOT NULL
                CONSTRAINT DF_off_page_crawl_sources_id
                DEFAULT NEWSEQUENTIALID(),

            organization_id     UNIQUEIDENTIFIER NOT NULL,
            website_id          UNIQUEIDENTIFIER NOT NULL,

            source_name         NVARCHAR(200) NOT NULL,
            source_type         NVARCHAR(40) NOT NULL,
            source_url          NVARCHAR(2048) NULL,
            configuration_json NVARCHAR(MAX) NULL,

            enabled             BIT NOT NULL
                CONSTRAINT DF_off_page_crawl_sources_enabled
                DEFAULT (1),

            created_at          DATETIMEOFFSET(7) NOT NULL
                CONSTRAINT DF_off_page_crawl_sources_created_at
                DEFAULT (SYSDATETIMEOFFSET()),

            updated_at          DATETIMEOFFSET(7) NOT NULL
                CONSTRAINT DF_off_page_crawl_sources_updated_at
                DEFAULT (SYSDATETIMEOFFSET()),

            CONSTRAINT PK_off_page_crawl_sources
                PRIMARY KEY CLUSTERED (id),

            CONSTRAINT FK_off_page_crawl_sources_websites
                FOREIGN KEY (website_id)
                REFERENCES dbo.websites (id),

            CONSTRAINT CK_off_page_crawl_sources_source_type
                CHECK (source_type IN
                    (N'seed_url', N'sitemap', N'competitor', N'existing_crawl',
                     N'discovered_link', N'manual', N'other')),

            CONSTRAINT CK_off_page_crawl_sources_configuration_json
                CHECK (configuration_json IS NULL OR ISJSON(configuration_json) = 1)
        );
    END;

    /* ---------------------------------------------------------------
       2. Discovery runs
       --------------------------------------------------------------- */
    IF OBJECT_ID(N'dbo.off_page_discovery_runs', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.off_page_discovery_runs
        (
            id                  UNIQUEIDENTIFIER NOT NULL
                CONSTRAINT DF_off_page_discovery_runs_id
                DEFAULT NEWSEQUENTIALID(),

            organization_id     UNIQUEIDENTIFIER NOT NULL,
            website_id          UNIQUEIDENTIFIER NOT NULL,
            crawl_source_id     UNIQUEIDENTIFIER NOT NULL,
            crawl_job_id        UNIQUEIDENTIFIER NULL,

            status              NVARCHAR(30) NOT NULL
                CONSTRAINT DF_off_page_discovery_runs_status
                DEFAULT (N'queued'),

            started_at          DATETIMEOFFSET(7) NULL,
            completed_at        DATETIMEOFFSET(7) NULL,

            domains_discovered  INT NOT NULL
                CONSTRAINT DF_off_page_discovery_runs_domains
                DEFAULT (0),

            pages_discovered    INT NOT NULL
                CONSTRAINT DF_off_page_discovery_runs_pages
                DEFAULT (0),

            error_message       NVARCHAR(2000) NULL,
            metadata_json       NVARCHAR(MAX) NULL,

            created_at          DATETIMEOFFSET(7) NOT NULL
                CONSTRAINT DF_off_page_discovery_runs_created_at
                DEFAULT (SYSDATETIMEOFFSET()),

            updated_at          DATETIMEOFFSET(7) NOT NULL
                CONSTRAINT DF_off_page_discovery_runs_updated_at
                DEFAULT (SYSDATETIMEOFFSET()),

            CONSTRAINT PK_off_page_discovery_runs
                PRIMARY KEY CLUSTERED (id),

            CONSTRAINT FK_off_page_discovery_runs_websites
                FOREIGN KEY (website_id)
                REFERENCES dbo.websites (id),

            CONSTRAINT FK_off_page_discovery_runs_sources
                FOREIGN KEY (crawl_source_id)
                REFERENCES dbo.off_page_crawl_sources (id),

            CONSTRAINT FK_off_page_discovery_runs_crawl_jobs
                FOREIGN KEY (crawl_job_id)
                REFERENCES dbo.crawl_jobs (id),

            CONSTRAINT CK_off_page_discovery_runs_status
                CHECK (status IN
                    (N'queued', N'running', N'completed', N'failed',
                     N'cancelled', N'partially_completed')),

            CONSTRAINT CK_off_page_discovery_runs_counts
                CHECK (domains_discovered >= 0 AND pages_discovered >= 0),

            CONSTRAINT CK_off_page_discovery_runs_dates
                CHECK (completed_at IS NULL OR started_at IS NULL OR completed_at >= started_at),

            CONSTRAINT CK_off_page_discovery_runs_metadata_json
                CHECK (metadata_json IS NULL OR ISJSON(metadata_json) = 1)
        );
    END;

    /* ---------------------------------------------------------------
       3. Discovered domains
       --------------------------------------------------------------- */
    IF OBJECT_ID(N'dbo.off_page_discovered_domains', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.off_page_discovered_domains
        (
            id                  UNIQUEIDENTIFIER NOT NULL
                CONSTRAINT DF_off_page_discovered_domains_id
                DEFAULT NEWSEQUENTIALID(),

            organization_id     UNIQUEIDENTIFIER NOT NULL,
            website_id          UNIQUEIDENTIFIER NOT NULL,
            discovery_run_id    UNIQUEIDENTIFIER NOT NULL,

            domain              NVARCHAR(253) NOT NULL,
            normalized_domain   NVARCHAR(253) NOT NULL,
            discovery_url       NVARCHAR(2048) NULL,

            discovery_method    NVARCHAR(40) NOT NULL,
            relevance_score     DECIMAL(5,2) NULL,
            status              NVARCHAR(30) NOT NULL
                CONSTRAINT DF_off_page_discovered_domains_status
                DEFAULT (N'discovered'),

            first_discovered_at DATETIMEOFFSET(7) NOT NULL
                CONSTRAINT DF_off_page_discovered_domains_first_seen
                DEFAULT (SYSDATETIMEOFFSET()),

            last_seen_at        DATETIMEOFFSET(7) NOT NULL
                CONSTRAINT DF_off_page_discovered_domains_last_seen
                DEFAULT (SYSDATETIMEOFFSET()),

            metadata_json       NVARCHAR(MAX) NULL,

            created_at          DATETIMEOFFSET(7) NOT NULL
                CONSTRAINT DF_off_page_discovered_domains_created_at
                DEFAULT (SYSDATETIMEOFFSET()),

            updated_at          DATETIMEOFFSET(7) NOT NULL
                CONSTRAINT DF_off_page_discovered_domains_updated_at
                DEFAULT (SYSDATETIMEOFFSET()),

            CONSTRAINT PK_off_page_discovered_domains
                PRIMARY KEY CLUSTERED (id),

            CONSTRAINT FK_off_page_discovered_domains_websites
                FOREIGN KEY (website_id)
                REFERENCES dbo.websites (id),

            CONSTRAINT FK_off_page_discovered_domains_runs
                FOREIGN KEY (discovery_run_id)
                REFERENCES dbo.off_page_discovery_runs (id),

            CONSTRAINT UQ_off_page_discovered_domains_run_domain
                UNIQUE (discovery_run_id, normalized_domain),

            CONSTRAINT CK_off_page_discovered_domains_method
                CHECK (discovery_method IN
                    (N'seed_url', N'sitemap', N'competitor', N'existing_crawl',
                     N'discovered_link', N'manual', N'other')),

            CONSTRAINT CK_off_page_discovered_domains_status
                CHECK (status IN
                    (N'discovered', N'queued', N'crawling', N'crawled',
                     N'failed', N'excluded')),

            CONSTRAINT CK_off_page_discovered_domains_score
                CHECK (relevance_score IS NULL OR relevance_score BETWEEN 0 AND 100),

            CONSTRAINT CK_off_page_discovered_domains_metadata_json
                CHECK (metadata_json IS NULL OR ISJSON(metadata_json) = 1)
        );
    END;

    /* ---------------------------------------------------------------
       4. Discovered pages
       --------------------------------------------------------------- */
    IF OBJECT_ID(N'dbo.off_page_discovered_pages', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.off_page_discovered_pages
        (
            id                  UNIQUEIDENTIFIER NOT NULL
                CONSTRAINT DF_off_page_discovered_pages_id
                DEFAULT NEWSEQUENTIALID(),

            organization_id     UNIQUEIDENTIFIER NOT NULL,
            website_id          UNIQUEIDENTIFIER NOT NULL,
            discovery_run_id    UNIQUEIDENTIFIER NOT NULL,
            discovered_domain_id UNIQUEIDENTIFIER NOT NULL,

            url                 NVARCHAR(2048) NOT NULL,
            normalized_url      NVARCHAR(2048) NOT NULL,
            normalized_url_hash BINARY(32) NOT NULL,
            canonical_url       NVARCHAR(2048) NULL,

            page_title          NVARCHAR(1000) NULL,
            meta_description    NVARCHAR(2000) NULL,
            http_status_code    SMALLINT NULL,
            content_type        NVARCHAR(200) NULL,

            depth               INT NOT NULL
                CONSTRAINT DF_off_page_discovered_pages_depth
                DEFAULT (0),

            discovered_from_url NVARCHAR(2048) NULL,
            discovery_method    NVARCHAR(40) NOT NULL,

            status              NVARCHAR(30) NOT NULL
                CONSTRAINT DF_off_page_discovered_pages_status
                DEFAULT (N'discovered'),

            last_crawled_at     DATETIMEOFFSET(7) NULL,
            error_message       NVARCHAR(2000) NULL,
            metadata_json       NVARCHAR(MAX) NULL,

            created_at          DATETIMEOFFSET(7) NOT NULL
                CONSTRAINT DF_off_page_discovered_pages_created_at
                DEFAULT (SYSDATETIMEOFFSET()),

            updated_at          DATETIMEOFFSET(7) NOT NULL
                CONSTRAINT DF_off_page_discovered_pages_updated_at
                DEFAULT (SYSDATETIMEOFFSET()),

            CONSTRAINT PK_off_page_discovered_pages
                PRIMARY KEY CLUSTERED (id),

            CONSTRAINT FK_off_page_discovered_pages_websites
                FOREIGN KEY (website_id)
                REFERENCES dbo.websites (id),

            CONSTRAINT FK_off_page_discovered_pages_runs
                FOREIGN KEY (discovery_run_id)
                REFERENCES dbo.off_page_discovery_runs (id),

            CONSTRAINT FK_off_page_discovered_pages_domains
                FOREIGN KEY (discovered_domain_id)
                REFERENCES dbo.off_page_discovered_domains (id),

            -- SHA-256 hash keeps the unique index within SQL Server's
            -- maximum index key size; compare normalized_url on hash matches.
            CONSTRAINT UQ_off_page_discovered_pages_run_url_hash
                UNIQUE (discovery_run_id, normalized_url_hash),

            CONSTRAINT CK_off_page_discovered_pages_http_status
                CHECK (http_status_code IS NULL OR http_status_code BETWEEN 100 AND 599),

            CONSTRAINT CK_off_page_discovered_pages_depth
                CHECK (depth >= 0),

            CONSTRAINT CK_off_page_discovered_pages_method
                CHECK (discovery_method IN
                    (N'seed_url', N'sitemap', N'competitor', N'existing_crawl',
                     N'discovered_link', N'manual', N'other')),

            CONSTRAINT CK_off_page_discovered_pages_status
                CHECK (status IN
                    (N'discovered', N'queued', N'crawling', N'crawled',
                     N'failed', N'excluded')),

            CONSTRAINT CK_off_page_discovered_pages_metadata_json
                CHECK (metadata_json IS NULL OR ISJSON(metadata_json) = 1)
        );
    END;

    /* ---------------------------------------------------------------
       5. Indexes
       --------------------------------------------------------------- */

    IF NOT EXISTS (SELECT 1 FROM sys.indexes
        WHERE name = N'IX_off_page_crawl_sources_org_website_enabled'
          AND object_id = OBJECT_ID(N'dbo.off_page_crawl_sources'))
    BEGIN
        CREATE NONCLUSTERED INDEX IX_off_page_crawl_sources_org_website_enabled
            ON dbo.off_page_crawl_sources (organization_id, website_id, enabled);
    END;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes
        WHERE name = N'IX_off_page_discovery_runs_org_website_created'
          AND object_id = OBJECT_ID(N'dbo.off_page_discovery_runs'))
    BEGIN
        CREATE NONCLUSTERED INDEX IX_off_page_discovery_runs_org_website_created
            ON dbo.off_page_discovery_runs (organization_id, website_id, created_at DESC)
            INCLUDE (status, crawl_source_id, crawl_job_id, completed_at);
    END;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes
        WHERE name = N'IX_off_page_discovery_runs_status'
          AND object_id = OBJECT_ID(N'dbo.off_page_discovery_runs'))
    BEGIN
        CREATE NONCLUSTERED INDEX IX_off_page_discovery_runs_status
            ON dbo.off_page_discovery_runs (status, created_at);
    END;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes
        WHERE name = N'IX_off_page_discovered_domains_org_website'
          AND object_id = OBJECT_ID(N'dbo.off_page_discovered_domains'))
    BEGIN
        CREATE NONCLUSTERED INDEX IX_off_page_discovered_domains_org_website
            ON dbo.off_page_discovered_domains (organization_id, website_id, first_discovered_at DESC)
            INCLUDE (discovery_run_id, normalized_domain, status, relevance_score);
    END;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes
        WHERE name = N'IX_off_page_discovered_domains_run_status'
          AND object_id = OBJECT_ID(N'dbo.off_page_discovered_domains'))
    BEGIN
        CREATE NONCLUSTERED INDEX IX_off_page_discovered_domains_run_status
            ON dbo.off_page_discovered_domains (discovery_run_id, status);
    END;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes
        WHERE name = N'IX_off_page_discovered_pages_org_website'
          AND object_id = OBJECT_ID(N'dbo.off_page_discovered_pages'))
    BEGIN
        CREATE NONCLUSTERED INDEX IX_off_page_discovered_pages_org_website
            ON dbo.off_page_discovered_pages (organization_id, website_id, created_at DESC)
            INCLUDE (discovery_run_id, discovered_domain_id, status, http_status_code);
    END;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes
        WHERE name = N'IX_off_page_discovered_pages_domain_status'
          AND object_id = OBJECT_ID(N'dbo.off_page_discovered_pages'))
    BEGIN
        CREATE NONCLUSTERED INDEX IX_off_page_discovered_pages_domain_status
            ON dbo.off_page_discovered_pages (discovered_domain_id, status);
    END;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;

    THROW;
END CATCH;
GO

/*
    Application / EF Core implementation notes:

    1. Validate that organization_id matches dbo.websites.organization_id
       for every website_id before insert/update.
    2. Validate that a crawl source and discovery run belong to the same
       organization_id and website_id as the referenced website.
    3. Validate that discovered_domain_id belongs to the same discovery_run_id,
       organization_id and website_id as the discovered page.
    4. Keep normalized_domain and normalized_url canonicalization in one
       shared application service. Populate normalized_url_hash with SHA-256
       of the canonical normalized_url. On a hash match, compare the full URL
       before treating it as a duplicate.
    5. Update run counters and updated_at in the same transaction as result
       persistence, or derive counts from child rows if that better matches
       the existing job architecture.
    6. Do not store full page HTML in these tables. Reuse existing crawl page
       storage or a separately approved content-storage design.
    7. Respect robots.txt, crawl delays, rate limits and access restrictions.
    8. This schema records discovery results; it does not itself implement
       crawler execution, queue processing or scheduling.
*/
