using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.LinksImages;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetLinksImagesSummary;

public class GetLinksImagesSummaryHandler : IRequestHandler<GetLinksImagesSummaryRequest, ApiResponse<LinksImagesSummaryDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetLinksImagesSummaryHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<LinksImagesSummaryDto>> Handle(GetLinksImagesSummaryRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.LinksImagesService
            .GetSummaryAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<LinksImagesSummaryDto>.Ok(result);
    }
}
