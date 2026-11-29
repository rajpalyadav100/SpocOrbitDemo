namespace SpocOrbit.Platform.Domain.Enum;

/// <summary>How much a fix recommendation can be trusted. Low confidence is never paired with a
/// code_after snippet (see FixRuleMap) — acceptance criteria: low-confidence fixes are never
/// presented as automatic.</summary>
public enum FixConfidence
{
    Low = 0,
    Medium = 1,
    High = 2
}
