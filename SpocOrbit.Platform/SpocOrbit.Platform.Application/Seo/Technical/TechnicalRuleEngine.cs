using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;

namespace SpocOrbit.Platform.Application.Seo.Technical;

/// <summary>
/// DG-ON-004: runs the enabled rule definitions against an audit. Rule behaviour lives in <see cref="ITechnicalRule"/> classes;
/// name, category, severity, version, enabled state and config come from the (organization-merged) definition, so evaluation is
/// repeatable against stored facts. A rule that throws is logged with its code and audit id and reported as Failed; the rest still run (AC11).
/// </summary>
public sealed class TechnicalRuleEngine
{
    private readonly IReadOnlyDictionary<string, ITechnicalRule> _rules;
    private readonly ILogger<TechnicalRuleEngine> _logger;

    public TechnicalRuleEngine(IEnumerable<ITechnicalRule> rules, ILogger<TechnicalRuleEngine> logger)
    {
        _rules = rules.ToDictionary(r => r.RuleCode, StringComparer.Ordinal);
        _logger = logger;
    }

    /// <summary>True when a rule class exists for the code (definitions without an implementation are skipped, not failed).</summary>
    public bool IsImplemented(string ruleCode) => _rules.ContainsKey(ruleCode);

    public IReadOnlyList<TechnicalRuleOutcome> Evaluate(TechnicalAuditContext audit, IEnumerable<TechnicalRuleDefinition> definitions, Guid crawlJobId)
    {
        var outcomes = new List<TechnicalRuleOutcome>();
        foreach (var def in definitions.Where(d => d.IsEnabled).OrderBy(d => d.RuleCode, StringComparer.Ordinal))
        {
            if (!_rules.TryGetValue(def.RuleCode, out var rule))
            {
                _logger.LogWarning("Technical rule {RuleCode} v{RuleVersion} has a definition but no implementation; skipped for crawl job {CrawlJobId}",
                    def.RuleCode, def.RuleVersion, crawlJobId);
                continue;
            }

            var started = System.Diagnostics.Stopwatch.GetTimestamp();
            try
            {
                // Materialise inside the try so a lazy rule fails here, not later.
                var findings = rule.Evaluate(audit, new TechnicalRuleConfig(def.Configuration)).ToList();
                outcomes.Add(new TechnicalRuleOutcome(def, findings, Failed: false));
                _logger.LogInformation("Technical rule {RuleCode} v{RuleVersion}: {Count} finding(s) in {Elapsed}ms for crawl job {CrawlJobId}",
                    def.RuleCode, def.RuleVersion, findings.Count, (long)System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds, crawlJobId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Technical rule {RuleCode} v{RuleVersion} failed for crawl job {CrawlJobId} over {PageCount} page(s)",
                    def.RuleCode, def.RuleVersion, crawlJobId, audit.Pages.Count);
                outcomes.Add(new TechnicalRuleOutcome(def, Array.Empty<TechnicalFinding>(), Failed: true));
            }
        }
        return outcomes;
    }

    /// <summary>Stable across runs and rule versions: same rule + URL gives the same fingerprint, so a recurring issue never
    /// creates a second active finding. Same formula as the crawl-time engine; the TECH code space does not collide with SEO_*.</summary>
    public static string Fingerprint(string ruleCode, string url) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{ruleCode}|{url}")));
}
