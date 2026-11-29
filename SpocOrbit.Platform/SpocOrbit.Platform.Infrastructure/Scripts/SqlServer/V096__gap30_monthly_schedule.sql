/*
 GAP-30 - Monthly crawl schedule (SQL Server, dbo schema).
 Forward-only, additive and idempotent. No transaction control: the migrator wraps the script (batches split on GO).

 CrawlFrequency gains Monthly = 3. crawl_schedules.frequency is an INT without a CHECK on its values (V008), so no change is needed
 there. Monthly schedules store their day of the month (1-28, so every month has the day) in the new nullable day_of_month column;
 Daily and Weekly rows keep NULL. Applied scripts (V008, V048) are not edited. No data changes.
*/

IF OBJECT_ID(N'dbo.crawl_schedules', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.crawl_schedules', N'day_of_month') IS NULL
    ALTER TABLE dbo.crawl_schedules ADD day_of_month INT NULL;
GO

IF OBJECT_ID(N'dbo.crawl_schedules', N'U') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM sys.check_constraints
                WHERE name = N'CK_crawl_schedules_day_of_month' AND parent_object_id = OBJECT_ID(N'dbo.crawl_schedules'))
    ALTER TABLE dbo.crawl_schedules WITH CHECK ADD CONSTRAINT CK_crawl_schedules_day_of_month
        CHECK (day_of_month IS NULL OR day_of_month BETWEEN 1 AND 28);
GO
