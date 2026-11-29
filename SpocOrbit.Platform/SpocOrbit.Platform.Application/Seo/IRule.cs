using SpocOrbit.Platform.Application.Models.Seo;

namespace SpocOrbit.Platform.Application.Seo;

/// <summary>
/// A single SEO check. Rules are pure: given a page context they return zero or more findings and
/// perform no I/O, which makes them fully unit-testable against HTML fixtures.
/// </summary>
public interface IRule
{
    /// <summary>Stable identifier prefix for the rule (used in rule codes / logs).</summary>
    string RuleId { get; }

    IEnumerable<RuleFinding> Evaluate(SeoPageContext page);
}
