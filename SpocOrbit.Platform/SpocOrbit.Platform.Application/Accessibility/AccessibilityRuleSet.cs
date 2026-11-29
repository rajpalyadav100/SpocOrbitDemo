using System.Text.Json;
using SpocOrbit.Platform.Application.Models.Accessibility;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Accessibility;

/// <summary>Immutable lookup over the <c>accessibility_rules</c> mapping (axe rule id → platform rule).</summary>
public sealed class AccessibilityRuleSet
{
    public static readonly AccessibilityRuleSet Empty = new(Array.Empty<AccessibilityRuleInfo>());

    private readonly Dictionary<string, AccessibilityRuleInfo> _byAxeId;

    public AccessibilityRuleSet(IReadOnlyList<AccessibilityRuleInfo> rules)
    {
        All = rules;
        _byAxeId = rules.ToDictionary(r => r.AxeRuleId, StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyList<AccessibilityRuleInfo> All { get; }
    public int Count => All.Count;

    public AccessibilityRuleInfo? FindByAxeRuleId(string axeRuleId) =>
        _byAxeId.TryGetValue(axeRuleId, out var rule) ? rule : null;

    /// <summary>Axe rule ids that must be passed to axe as <c>enabled: false</c>.</summary>
    public IReadOnlyList<string> DisabledAxeRuleIds =>
        All.Where(r => !r.IsEnabled).Select(r => r.AxeRuleId).ToList();

    public static AccessibilityRuleInfo ToInfo(AccessibilityRuleRow r) => new(
        r.AxeRuleId, r.PlatformRuleCode, r.Title, r.Description,
        System.Enum.TryParse<A11ySeverity>(r.DefaultSeverity, ignoreCase: true, out var sev) ? sev : null,
        ParseCriteria(r.WcagCriteria), r.WcagLevel, r.Principle, r.IsBestPractice, r.AlwaysManualReview,
        r.IsEnabled, r.HelpUrl, r.FixGuidanceKey);

    private static IReadOnlyList<string> ParseCriteria(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return Array.Empty<string>();
        try { return JsonSerializer.Deserialize<List<string>>(json) ?? new List<string>(); }
        catch (JsonException) { return Array.Empty<string>(); }
    }
}

/// <summary>Source of the rule mapping. Rules only change through deployments, so implementations cache.</summary>
public interface IAccessibilityRuleCatalog
{
    Task<AccessibilityRuleSet> GetAsync(CancellationToken ct = default);
}

/// <summary>Loads the mapping from <see cref="IAccessibilityRuleRepository"/> and keeps it for an hour
/// (shared across scopes — it is global reference data, not tenant data).</summary>
public sealed class AccessibilityRuleCatalog : IAccessibilityRuleCatalog
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(1);
    private static readonly object Gate = new();
    private static AccessibilityRuleSet? _cached;
    private static DateTimeOffset _expiresAt;

    private readonly IAccessibilityRuleRepository _rules;

    public AccessibilityRuleCatalog(IAccessibilityRuleRepository rules) => _rules = rules;

    public async Task<AccessibilityRuleSet> GetAsync(CancellationToken ct = default)
    {
        lock (Gate)
        {
            if (_cached is not null && DateTimeOffset.UtcNow < _expiresAt) return _cached;
        }

        var rows = await _rules.ListAsync(ct).ConfigureAwait(false);
        var set = new AccessibilityRuleSet(rows.Select(AccessibilityRuleSet.ToInfo).ToList());

        lock (Gate)
        {
            _cached = set;
            _expiresAt = DateTimeOffset.UtcNow + Lifetime;
        }

        return set;
    }
}
