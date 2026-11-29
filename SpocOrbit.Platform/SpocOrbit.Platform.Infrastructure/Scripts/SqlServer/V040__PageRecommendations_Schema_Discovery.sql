/* DG-ON-011 — Page Recommendations
   Logical schema mapped to the existing dbo.fix_recommendations table.
   Do not create a duplicate table.
*/

SET NOCOUNT ON;
GO

IF OBJECT_ID(N'dbo.fix_recommendations', N'U') IS NULL
BEGIN
    THROW 50011,
        'Required table dbo.fix_recommendations does not exist. Verify the database schema before applying this script.',
        1;
END;
GO

/* Required indexes */

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.fix_recommendations')
      AND name = N'IX_fix_recommendations_website_status'
)
AND COL_LENGTH(N'dbo.fix_recommendations', N'website_id') IS NOT NULL
AND COL_LENGTH(N'dbo.fix_recommendations', N'status') IS NOT NULL
BEGIN
    CREATE NONCLUSTERED INDEX IX_fix_recommendations_website_status
    ON dbo.fix_recommendations (website_id, status);
END;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.fix_recommendations')
      AND name = N'IX_fix_recommendations_crawl_job_id'
)
AND COL_LENGTH(N'dbo.fix_recommendations', N'crawl_job_id') IS NOT NULL
BEGIN
    CREATE NONCLUSTERED INDEX IX_fix_recommendations_crawl_job_id
    ON dbo.fix_recommendations (crawl_job_id);
END;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.fix_recommendations')
      AND name = N'IX_fix_recommendations_crawl_page_id'
)
AND COL_LENGTH(N'dbo.fix_recommendations', N'crawl_page_id') IS NOT NULL
BEGIN
    CREATE NONCLUSTERED INDEX IX_fix_recommendations_crawl_page_id
    ON dbo.fix_recommendations (crawl_page_id);
END;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.fix_recommendations')
      AND name = N'IX_fix_recommendations_seo_finding_id'
)
AND COL_LENGTH(N'dbo.fix_recommendations', N'seo_finding_id') IS NOT NULL
BEGIN
    CREATE NONCLUSTERED INDEX IX_fix_recommendations_seo_finding_id
    ON dbo.fix_recommendations (seo_finding_id);
END;
GO