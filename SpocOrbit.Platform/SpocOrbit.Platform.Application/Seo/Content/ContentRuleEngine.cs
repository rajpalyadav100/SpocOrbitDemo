using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;

namespace SpocOrbit.Platform.Application.Seo.Content;

/// <summary>
/// DG-ON-006: runs <see cref="IContentRule"/>s over one audit. Pure and deterministic: one rule's exception is logged and marks only that rule
/// Failed, findings are ordered by URL so repeated runs produce identical output.
/// </summary>
public sealed class ContentRuleEngine
{
    private readonly IReadOnlyDictionary<string, IContentRule> _rules;
    private readonly ILogger<ContentRuleEngine> _logger;

    public ContentRuleEngine(IEnumerable<IContentRule> rules, ILogger<ContentRuleEngine> logger)
    {
        _rules = rules.ToDictionary(r => r.RuleCode, StringComparer.Ordinal);
        _logger = logger;
    }

    public IEnumerable<ContentRuleOutcome> Evaluate(ContentAuditContext audit, IReadOnlyList<ContentRuleDefinition> definitions)
    {
        foreach (var def in definitions)
        {
            if (!_rules.TryGetValue(def.RuleCode, out var rule)) continue;

            ContentRuleOutcome outcome;
            try
            {
                var findings = rule.Evaluate(audit)
                    .OrderBy(f => f.Url, StringComparer.Ordinal).ThenBy(f => f.CrawlPageId).ToList();
                outcome = new ContentRuleOutcome(def, findings, false);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Content rule {RuleCode} failed; other rules continue", def.RuleCode);
                outcome = new ContentRuleOutcome(def, Array.Empty<ContentFinding>(), true);
            }
            yield return outcome;
        }
    }

    /// <summary>Stable across runs and rule versions: same rule + URL gives the same fingerprint, so a recurring issue never creates a second finding.</summary>
    public static string Fingerprint(string ruleCode, string url) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{ruleCode}|{url}")));
}
