using System.Text.Json;
using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Technical;

namespace SpocOrbit.Platform.Application.Commands.UpdateTechnicalRule;

/// <summary>DG-ON-004: writes the caller's organization override of a rule (enabled state, severity, supported settings).
/// The global rule definition is never modified.</summary>
public class UpdateTechnicalRuleRequest : IRequest<ApiResponse<TechnicalRuleDto>>
{
    public Guid WebsiteId { get; set; }
    public string RuleCode { get; set; } = string.Empty;
    public bool Enabled { get; set; } = true;
    /// <summary>Error, Warning or Info; null keeps the rule's default severity.</summary>
    public string? Severity { get; set; }
    /// <summary>Rule-specific settings object (for example <c>{"maxHops":2}</c> for TECH-006, GAP-35: <c>{"maxDepth":4}</c> for TECH-014); null clears the override.</summary>
    public JsonElement? Configuration { get; set; }
}
