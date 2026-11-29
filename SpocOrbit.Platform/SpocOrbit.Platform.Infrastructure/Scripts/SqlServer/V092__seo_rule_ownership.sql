/*
 GAP-05 - One owner per SEO check (SQL Server, dbo schema).
 Forward-only, additive and idempotent. One batch (no GO, no transaction control: the migrator wraps each script).

 Duplicate Technical rules are disabled by a new rule version (1.1, is_enabled = 0), never deleted: the 1.0 rows stay as history and
 ListRuleDefinitionsAsync reads the latest version per rule_code. The owner of each check (SeoRuleOwnership in code):
   TECH-001 -> META-001   TECH-002 -> META-002   TECH-003 -> META-003   TECH-008 -> HEAD-001   TECH-009 -> HEAD-002
   TECH-010 -> IMG-001    TECH-007 -> LINK-001   TECH-006 -> LINK-005
 Technical keeps TECH-004 (noindex) and TECH-005 (canonical). Existing findings are not modified: reads exclude superseded codes.
*/

SET NOCOUNT ON;

MERGE dbo.seo_technical_rules WITH (HOLDLOCK) AS t
USING (
    SELECT r.rule_code, r.rule_name, r.category, r.default_severity, r.configuration_json,
           r.description + N' Disabled by GAP-05: this check is reported by ' + o.owner_code + N'.' AS description,
           r.recommendation_template
    FROM dbo.seo_technical_rules r
    JOIN (VALUES
        (N'TECH-001', N'META-001'), (N'TECH-002', N'META-002'), (N'TECH-003', N'META-003'), (N'TECH-006', N'LINK-005'),
        (N'TECH-007', N'LINK-001'), (N'TECH-008', N'HEAD-001'), (N'TECH-009', N'HEAD-002'), (N'TECH-010', N'IMG-001')
    ) AS o (rule_code, owner_code) ON o.rule_code = r.rule_code
    WHERE r.rule_version = N'1.0'
) AS s
    ON t.rule_code = s.rule_code AND t.rule_version = N'1.1'
WHEN NOT MATCHED THEN
    INSERT (rule_code, rule_name, category, description, default_severity, rule_version, is_enabled, configuration_json, recommendation_template)
    VALUES (s.rule_code, s.rule_name, s.category, s.description, s.default_severity, N'1.1', 0, s.configuration_json, s.recommendation_template);
