using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Technical;

namespace SpocOrbit.Platform.Application.Queries.ListTechnicalRules;

/// <summary>DG-ON-004: the effective Technical SEO rules (global definition + the organization's override). The website must belong to the caller.</summary>
public class ListTechnicalRulesRequest : IRequest<ApiResponse<IReadOnlyList<TechnicalRuleDto>>>
{
    public Guid WebsiteId { get; set; }
}
