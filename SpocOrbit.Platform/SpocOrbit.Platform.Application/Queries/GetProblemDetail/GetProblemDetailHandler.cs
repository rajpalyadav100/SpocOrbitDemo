using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Problems;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetProblemDetail;

public class GetProblemDetailHandler : IRequestHandler<GetProblemDetailRequest, ApiResponse<ProblemDetailDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetProblemDetailHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<ProblemDetailDto>> Handle(GetProblemDetailRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.ProblemService
            .GetDetailAsync(_currentUser.OrganizationId, request.Source, request.FindingId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<ProblemDetailDto>.Ok(result);
    }
}
