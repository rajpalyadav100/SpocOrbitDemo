namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>
/// GAP-24: per-rule finding counts and the GAP-18 unified status shared by the rule's lifecycle issues, for one module's rule codes. Filters organization and
/// website; <c>rulePredicate</c> is a constant rule-code filter written by the caller (never user input). Maps to <c>OnPageRuleStatusRow</c>.
/// </summary>
internal static class OnPageRuleStatusSql
{
    public static string ListRuleStatuses(string rulePredicate) =>
        $"""
         SELECT f.rule_code AS RuleCode,
                SUM(CASE WHEN f.status = 0 THEN 1 ELSE 0 END) AS OpenCount,
                SUM(CASE WHEN f.status = 1 THEN 1 ELSE 0 END) AS ResolvedCount,
                SUM(CASE WHEN f.status = 2 THEN 1 ELSE 0 END) AS IgnoredCount,
                (SELECT CASE WHEN MIN(s.review_status) = MAX(s.review_status) THEN MIN(s.review_status) END
                 FROM seo_issue_lifecycle_state s
                 WHERE s.organization_id = @organizationId AND s.website_id = @websiteId AND s.rule_code = f.rule_code) AS ReviewStatus
         FROM seo_findings f
         WHERE f.organization_id = @organizationId AND f.website_id = @websiteId AND ({rulePredicate})
         GROUP BY f.rule_code
         ORDER BY f.rule_code
         """;
}
