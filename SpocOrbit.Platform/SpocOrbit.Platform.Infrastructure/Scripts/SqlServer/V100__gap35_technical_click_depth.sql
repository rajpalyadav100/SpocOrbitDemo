/*
 GAP-35 - click-depth rule for Technical SEO (SQL Server, dbo schema).
 Forward-only, additive and idempotent. One batch (no GO, no transaction control: the migrator wraps each script). Seed data only, no DDL.

 Seeds TECH-014 (Page Too Deep in Site Structure) at version 1.0, enabled, severity Info, category Links. V031 left TECH-014 unspecified;
 GAP-35 (decision D10) specifies it. configuration_json holds the default threshold (maxDepth 3 = reported when more than 3 clicks from
 the home page); organizations override it through PUT .../technical/rules/TECH-014. Re-running never overwrites an existing row.
*/

SET NOCOUNT ON;

MERGE dbo.seo_technical_rules WITH (HOLDLOCK) AS t
USING (VALUES
    (N'TECH-014', N'Page Too Deep in Site Structure', N'Links', 0, N'{"maxDepth":3}',
     N'Page needs more clicks from the home page than the configured limit (redirects are not counted as clicks; canonicals are not followed).',
     N'Link to this page from the home page, a category or hub page, or the main navigation so it can be reached in fewer clicks')
) AS s (rule_code, rule_name, category, default_severity, configuration_json, description, recommendation_template)
    ON t.rule_code = s.rule_code AND t.rule_version = N'1.0'
WHEN NOT MATCHED THEN
    INSERT (rule_code, rule_name, category, description, default_severity, rule_version, is_enabled, configuration_json, recommendation_template)
    VALUES (s.rule_code, s.rule_name, s.category, s.description, s.default_severity, N'1.0', 1, s.configuration_json, s.recommendation_template);
