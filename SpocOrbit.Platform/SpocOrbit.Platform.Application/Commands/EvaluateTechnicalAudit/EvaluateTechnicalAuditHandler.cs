using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Technical;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.EvaluateTechnicalAudit;

public class EvaluateTechnicalAuditHandler : IRequestHandler<EvaluateTechnicalAuditRequest, ApiResponse<TechnicalEvaluationResultDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public EvaluateTechnicalAuditHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<TechnicalEvaluationResultDto>> Handle(EvaluateTechnicalAuditRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.TechnicalSeoService
            .EvaluateAsync(_currentUser.OrganizationId, request.WebsiteId, request.CrawlJobId, request.RuleCodes, request.ForceReevaluation, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<TechnicalEvaluationResultDto>.Ok(result);
    }
}
