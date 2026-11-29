using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Technical;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListTechnicalRules;

public class ListTechnicalRulesHandler : IRequestHandler<ListTechnicalRulesRequest, ApiResponse<IReadOnlyList<TechnicalRuleDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListTechnicalRulesHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<IReadOnlyList<TechnicalRuleDto>>> Handle(ListTechnicalRulesRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.TechnicalSeoService.ListRulesAsync(_currentUser.OrganizationId, request.WebsiteId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<IReadOnlyList<TechnicalRuleDto>>.Ok(result);
    }
}
