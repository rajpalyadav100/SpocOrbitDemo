using SpocOrbit.Platform.Application.Models.Accessibility;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.ListA11yRules;

/// <summary>BE-A11Y-001 API 4: the global rule catalogue (not tenant data) used for filters and help text.</summary>
public class ListA11yRulesRequest : IRequest<ApiResponse<IReadOnlyList<AccessibilityRuleDto>>>
{
    public bool IncludeDisabled { get; set; }
}
