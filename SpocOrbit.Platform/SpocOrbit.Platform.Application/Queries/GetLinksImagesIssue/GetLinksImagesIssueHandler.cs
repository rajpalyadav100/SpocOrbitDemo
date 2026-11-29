using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.LinksImages;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetLinksImagesIssue;

public class GetLinksImagesIssueHandler : IRequestHandler<GetLinksImagesIssueRequest, ApiResponse<LinksImagesIssueDetailDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetLinksImagesIssueHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<LinksImagesIssueDetailDto>> Handle(GetLinksImagesIssueRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.LinksImagesService
            .GetIssueAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, request.IssueId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<LinksImagesIssueDetailDto>.Ok(result);
    }
}
