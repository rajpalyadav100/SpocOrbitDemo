using SpocOrbit.Platform.Application.Models.Accessibility;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>BE-A11Y-001: read access to the global axe → platform rule mapping (<c>accessibility_rules</c>).
/// Not tenant data, so no organization filter; rows change only through migrations.</summary>
public interface IAccessibilityRuleRepository
{
    Task<IReadOnlyList<AccessibilityRuleRow>> ListAsync(CancellationToken ct = default);
}
