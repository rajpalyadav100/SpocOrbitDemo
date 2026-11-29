using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;

namespace SpocOrbit.Platform.Application.Seo.Links;

/// <summary>
/// DG-ON-007: runs <see cref="ILinkImageRule"/>s over one audit. Pure and deterministic: one rule's exception is logged and marks only that rule Failed,
/// findings are ordered by page URL then key so repeated runs produce identical output. Same shape as the DG-ON-006 content engine.
/// </summary>
public sealed class LinkImageRuleEngine
{
    private readonly IReadOnlyDictionary<string, ILinkImageRule> _rules;
    private readonly ILogger<LinkImageRuleEngine> _logger;

    public LinkImageRuleEngine(IEnumerable<ILinkImageRule> rules, ILogger<LinkImageRuleEngine> logger)
    {
        _rules = rules.ToDictionary(r => r.RuleCode, StringComparer.Ordinal);
        _logger = logger;
    }

    public IEnumerable<LinkImageRuleOutcome> Evaluate(LinkImageAuditContext audit, IReadOnlyList<LinkImageRuleDefinition> definitions)
    {
        foreach (var def in definitions)
        {
            if (!_rules.TryGetValue(def.RuleCode, out var rule)) continue;

            LinkImageRuleOutcome outcome;
            try
            {
                var findings = rule.Evaluate(audit)
                    .OrderBy(f => f.Url, StringComparer.Ordinal).ThenBy(f => f.Key, StringComparer.Ordinal).ThenBy(f => f.CrawlPageId).ToList();
                outcome = new LinkImageRuleOutcome(def, findings, false);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Link/image rule {RuleCode} failed; other rules continue", def.RuleCode);
                outcome = new LinkImageRuleOutcome(def, Array.Empty<LinkImageFinding>(), true);
            }
            yield return outcome;
        }
    }

    /// <summary>Stable across runs and rule versions: the same rule, page and target/image gives the same fingerprint, so a recurring issue never
    /// creates a second finding.</summary>
    public static string Fingerprint(string ruleCode, string pageUrl, string key) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{ruleCode}|{pageUrl}|{key}")));
}
