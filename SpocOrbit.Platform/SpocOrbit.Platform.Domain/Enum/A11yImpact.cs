namespace SpocOrbit.Platform.Domain.Enum;

/// <summary>Mirrors axe-core's "impact" rating on a violation node. Findings needing manual review
/// (axe "incomplete" results — axe couldn't determine pass/fail automatically) have no impact.</summary>
public enum A11yImpact
{
    Minor = 0,
    Moderate = 1,
    Serious = 2,
    Critical = 3
}
