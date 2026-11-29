using System.Security.Cryptography;
using System.Text;
using SpocOrbit.Platform.Application.Models.Seo;

namespace SpocOrbit.Platform.Application.Seo;

public sealed class SeoRuleEngine : ISeoRuleEngine
{
    private readonly IReadOnlyList<IRule> _rules;

    public SeoRuleEngine(IEnumerable<IRule> rules) => _rules = rules.ToList();

    public IReadOnlyList<RuleFinding> Evaluate(SeoPageContext page)
    {
        var findings = new List<RuleFinding>();
        foreach (var rule in _rules)
        {
            // A single misbehaving rule must not sink the whole scan.
            try
            {
                findings.AddRange(rule.Evaluate(page));
            }
            catch
            {
                // swallow — rule robustness; engine keeps going
            }
        }
        return findings;
    }

    /// <summary>Stable across runs: same rule + URL → same fingerprint (reproducible, dedups on re-crawl).</summary>
    public string Fingerprint(RuleFinding finding)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{finding.RuleCode}|{finding.Url}"));
        return Convert.ToHexString(bytes);
    }
}
