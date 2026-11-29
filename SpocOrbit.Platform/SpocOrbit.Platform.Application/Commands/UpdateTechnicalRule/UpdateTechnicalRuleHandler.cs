using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Technical;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.UpdateTechnicalRule;

public class UpdateTechnicalRuleHandler : IRequestHandler<UpdateTechnicalRuleRequest, ApiResponse<TechnicalRuleDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public UpdateTechnicalRuleHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<TechnicalRuleDto>> Handle(UpdateTechnicalRuleRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.TechnicalSeoService
            .UpdateRuleAsync(_currentUser.OrganizationId, request.WebsiteId, request.RuleCode, request.Enabled, request.Severity, request.Configuration, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<TechnicalRuleDto>.Ok(result);
    }
}
