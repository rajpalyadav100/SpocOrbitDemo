using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Technical;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListTechnicalRuns;

public class ListTechnicalRunsHandler : IRequestHandler<ListTechnicalRunsRequest, ApiResponse<IReadOnlyList<TechnicalRunDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListTechnicalRunsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<IReadOnlyList<TechnicalRunDto>>> Handle(ListTechnicalRunsRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.TechnicalSeoService
            .ListRunsAsync(_currentUser.OrganizationId, request.WebsiteId, request.Limit, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<IReadOnlyList<TechnicalRunDto>>.Ok(result);
    }
}
