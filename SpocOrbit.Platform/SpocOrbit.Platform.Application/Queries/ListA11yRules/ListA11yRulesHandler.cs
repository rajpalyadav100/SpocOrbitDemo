using SpocOrbit.Platform.Application.Models.Accessibility;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.ListA11yRules;

public class ListA11yRulesHandler : IRequestHandler<ListA11yRulesRequest, ApiResponse<IReadOnlyList<AccessibilityRuleDto>>>
{
    private readonly IServiceContainer _serviceContainer;

    public ListA11yRulesHandler(IServiceContainer serviceContainer) => _serviceContainer = serviceContainer;

    public async Task<ApiResponse<IReadOnlyList<AccessibilityRuleDto>>> Handle(ListA11yRulesRequest request, CancellationToken cancellationToken)
    {
        // Global reference data: no organization scope applies, the caller only has to be authenticated.
        var result = await _serviceContainer.AccessibilityService
            .ListRulesAsync(request.IncludeDisabled, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<IReadOnlyList<AccessibilityRuleDto>>.Ok(result);
    }
}
