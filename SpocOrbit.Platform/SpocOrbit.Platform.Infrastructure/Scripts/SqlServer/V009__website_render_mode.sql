-- DG-CRAWL-004: per-website render mode (HTTP vs JavaScript/Playwright). (SQL Server port of V009)
IF COL_LENGTH(N'dbo.websites', N'render_mode') IS NULL
ALTER TABLE dbo.websites
    ADD render_mode INT NOT NULL CONSTRAINT df_websites_render_mode DEFAULT 0;  -- WebsiteRenderMode: Http=0, JavaScript=1
