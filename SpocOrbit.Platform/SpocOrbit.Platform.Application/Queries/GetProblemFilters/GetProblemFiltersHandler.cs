using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Problems;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetProblemFilters;

public class GetProblemFiltersHandler : IRequestHandler<GetProblemFiltersRequest, ApiResponse<ProblemFilterOptionsDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetProblemFiltersHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<ProblemFilterOptionsDto>> Handle(GetProblemFiltersRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.ProblemService
            .GetFilterOptionsAsync(_currentUser.OrganizationId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<ProblemFilterOptionsDto>.Ok(result);
    }
}
