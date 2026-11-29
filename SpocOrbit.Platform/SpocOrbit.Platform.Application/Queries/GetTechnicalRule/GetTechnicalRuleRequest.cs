using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Technical;

namespace SpocOrbit.Platform.Application.Queries.GetTechnicalRule;

/// <summary>DG-ON-004: one Technical SEO rule by its stable code (TECH-001..); 404 for an unknown code.</summary>
public class GetTechnicalRuleRequest : IRequest<ApiResponse<TechnicalRuleDto>>
{
    public Guid WebsiteId { get; set; }
    public string RuleCode { get; set; } = string.Empty;
}
