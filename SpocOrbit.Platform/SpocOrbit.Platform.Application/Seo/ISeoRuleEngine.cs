using SpocOrbit.Platform.Application.Models.Seo;

namespace SpocOrbit.Platform.Application.Seo;

/// <summary>Runs every registered <see cref="IRule"/> over a page and normalizes the results.</summary>
public interface ISeoRuleEngine
{
    IReadOnlyList<RuleFinding> Evaluate(SeoPageContext page);

    /// <summary>Deterministic fingerprint for a finding (stable across runs → reproducible + dedup).</summary>
    string Fingerprint(RuleFinding finding);
}
