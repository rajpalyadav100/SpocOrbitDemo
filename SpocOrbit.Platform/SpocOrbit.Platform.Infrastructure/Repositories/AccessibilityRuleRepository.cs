using SpocOrbit.Platform.Application.Models.Accessibility;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>BE-A11Y-001: global axe → platform rule mapping. Reference data, so deliberately not filtered by
/// organization; rows change only through migrations.</summary>
public sealed class AccessibilityRuleRepository : IAccessibilityRuleRepository
{
    private readonly DapperDataAccess _db;
    public AccessibilityRuleRepository(DapperDataAccess db) => _db = db;

    public Task<IReadOnlyList<AccessibilityRuleRow>> ListAsync(CancellationToken ct = default) =>
        _db.QueryAsync<AccessibilityRuleRow>(
            """
            SELECT axe_rule_id AS AxeRuleId, platform_rule_code AS PlatformRuleCode, title AS Title,
                   description AS Description, default_severity AS DefaultSeverity, wcag_criteria AS WcagCriteria,
                   wcag_level AS WcagLevel, principle AS Principle, is_best_practice AS IsBestPractice,
                   always_manual_review AS AlwaysManualReview, is_enabled AS IsEnabled, help_url AS HelpUrl,
                   fix_guidance_key AS FixGuidanceKey
            FROM accessibility_rules
            ORDER BY platform_rule_code, axe_rule_id
            """, new { }, ct);
}
