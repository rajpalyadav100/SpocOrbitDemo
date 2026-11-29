/*
 GAP-08 - hreflang and HTTPS in the Technical module (SQL Server, dbo schema).
 Forward-only, additive and idempotent. One batch (no GO, no transaction control: the migrator wraps each script).

 1. SEO_PageFacts.insecure_resources_json: http:// URLs of resources a page actively loads (extractor 1.3.0), read by TECH-013.
    NULL for pages extracted before this change; TECH-013 then falls back to the http:// image URLs in images_json.
 2. Seeds TECH-011 (hreflang), TECH-012 (HTTPS) and TECH-013 (mixed content) at version 1.0, enabled. TECH-012 / TECH-013 own the
    crawl-time SEO_NOT_HTTPS / SEO_MIXED_CONTENT checks (SeoRuleOwnership); their severities match the crawl-time ones so the shared
    seo_findings row never flips. Re-running never overwrites an existing row.
*/

SET NOCOUNT ON;

IF COL_LENGTH(N'dbo.SEO_PageFacts', N'insecure_resources_json') IS NULL
    ALTER TABLE dbo.SEO_PageFacts ADD insecure_resources_json nvarchar(max) NULL
        CONSTRAINT CK_SEO_PageFacts_insecure_resources_json CHECK (insecure_resources_json IS NULL OR ISJSON(insecure_resources_json) = 1);

MERGE dbo.seo_technical_rules WITH (HOLDLOCK) AS t
USING (VALUES
    (N'TECH-011', N'Hreflang Issues',              N'Indexability', 1, N'Hreflang annotations use an invalid language/region code, miss the self-reference or a return link, or point to a page that fails, redirects or is noindex.', N'Use valid ISO 639-1 language (and ISO 3166-1 region) codes, include a self-referencing entry and make every alternate link back to this page'),
    (N'TECH-012', N'Page Not Served over HTTPS',   N'Security',     2, N'Page is served over plain HTTP.',                                                    N'Serve the page over HTTPS and redirect HTTP to HTTPS with a permanent redirect'),
    (N'TECH-013', N'Mixed Content',                N'Security',     1, N'HTTPS page loads images, scripts, stylesheets or frames over http://.',              N'Load all images, scripts, stylesheets and frames over HTTPS')
) AS s (rule_code, rule_name, category, default_severity, description, recommendation_template)
    ON t.rule_code = s.rule_code AND t.rule_version = N'1.0'
WHEN NOT MATCHED THEN
    INSERT (rule_code, rule_name, category, description, default_severity, rule_version, is_enabled, configuration_json, recommendation_template)
    VALUES (s.rule_code, s.rule_name, s.category, s.description, s.default_severity, N'1.0', 1, NULL, s.recommendation_template);
