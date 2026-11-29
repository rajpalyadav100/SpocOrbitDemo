using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Technical;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetTechnicalRule;

public class GetTechnicalRuleHandler : IRequestHandler<GetTechnicalRuleRequest, ApiResponse<TechnicalRuleDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetTechnicalRuleHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<TechnicalRuleDto>> Handle(GetTechnicalRuleRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.TechnicalSeoService.GetRuleAsync(_currentUser.OrganizationId, request.WebsiteId, request.RuleCode, cancellationToken).ConfigureAwait(false);
        return ApiResponse<TechnicalRuleDto>.Ok(result);
    }
}
