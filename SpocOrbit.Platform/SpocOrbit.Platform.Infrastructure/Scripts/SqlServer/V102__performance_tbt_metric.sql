/*
 DG-ON-012 (INP availability) - allow Total Blocking Time (TBT) as a stored performance metric (SQL Server, dbo schema).
 Forward-only, additive and idempotent. No transaction control: the migrator wraps the script (batches split on GO).

 Lighthouse lab runs (PageSpeed Insights) never interact with the page, so they cannot measure INP. TBT is the lab metric Google recommends as the
 proxy for INP and is stored as metric_code TBT (Lab only). The metric-code CHECK is widened once; every existing code stays allowed and no row is changed.
 Origin-level CrUX field data needs no schema change: those rows are stored with source 'PageSpeed Insights (origin)'.
*/

IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_seo_page_performance_metrics_metric_code' AND parent_object_id = OBJECT_ID(N'dbo.seo_page_performance_metrics')
           AND definition NOT LIKE N'%TBT%')
BEGIN
    ALTER TABLE dbo.seo_page_performance_metrics DROP CONSTRAINT CK_seo_page_performance_metrics_metric_code;
    ALTER TABLE dbo.seo_page_performance_metrics ADD CONSTRAINT CK_seo_page_performance_metrics_metric_code
        CHECK (metric_code IN (N'SCORE', N'LCP', N'INP', N'CLS', N'FCP', N'TTFB', N'SI', N'TBT'));
END;
