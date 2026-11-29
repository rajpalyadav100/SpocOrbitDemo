using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using SpocOrbit.Platform.Application.Configuration;

namespace SpocOrbit.Platform.Application.Seo.Metadata;

/// <summary>
/// DG-ON-005: runs <see cref="IMetadataRule"/>s over one audit. Pure and deterministic: one rule's exception is logged and marks only that
/// rule Failed, findings are ordered by URL so repeated runs produce identical output.
/// </summary>
public sealed class MetadataRuleEngine
{
    private readonly IReadOnlyDictionary<string, IMetadataRule> _rules;
    private readonly ILogger<MetadataRuleEngine> _logger;

    public MetadataRuleEngine(IEnumerable<IMetadataRule> rules, ILogger<MetadataRuleEngine> logger)
    {
        _rules = rules.ToDictionary(r => r.RuleCode, StringComparer.Ordinal);
        _logger = logger;
    }

    public IEnumerable<MetadataRuleOutcome> Evaluate(MetadataAuditContext audit, MetadataAnalysisOptions options,
        IReadOnlyList<MetadataRuleDefinition> definitions)
    {
        foreach (var def in definitions)
        {
            if (!_rules.TryGetValue(def.RuleCode, out var rule)) continue;

            MetadataRuleOutcome outcome;
            try
            {
                var findings = rule.Evaluate(audit, options)
                    .OrderBy(f => f.Url, StringComparer.Ordinal).ThenBy(f => f.CrawlPageId).ToList();
                outcome = new MetadataRuleOutcome(def, findings, false);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Metadata rule {RuleCode} failed; other rules continue", def.RuleCode);
                outcome = new MetadataRuleOutcome(def, Array.Empty<MetadataFinding>(), true);
            }
            yield return outcome;
        }
    }

    /// <summary>Stable across runs and rule versions: same rule + URL gives the same fingerprint, so a recurring issue never creates a second finding.</summary>
    public static string Fingerprint(string ruleCode, string url) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{ruleCode}|{url}")));
}
