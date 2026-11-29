using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Seo;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.ListSeoFindings;

public class ListSeoFindingsHandler : IRequestHandler<ListSeoFindingsRequest, ApiResponse<SeoFindingsResponse>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListSeoFindingsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<SeoFindingsResponse>> Handle(ListSeoFindingsRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.SeoService
            .ListFindingsAsync(_currentUser.OrganizationId, request.WebsiteId,
                request.Category, request.Severity, request.Status, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<SeoFindingsResponse>.Ok(result);
    }
}
