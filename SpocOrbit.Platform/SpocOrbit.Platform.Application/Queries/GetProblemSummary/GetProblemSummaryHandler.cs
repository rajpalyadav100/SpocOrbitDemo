using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Problems;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetProblemSummary;

public class GetProblemSummaryHandler : IRequestHandler<GetProblemSummaryRequest, ApiResponse<ProblemOverviewDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetProblemSummaryHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<ProblemOverviewDto>> Handle(GetProblemSummaryRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.ProblemService
            .GetOverviewAsync(_currentUser.OrganizationId, request.ToFilters(), cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<ProblemOverviewDto>.Ok(result);
    }
}
