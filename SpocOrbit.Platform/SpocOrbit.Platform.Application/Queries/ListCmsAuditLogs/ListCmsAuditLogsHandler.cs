using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Cms;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListCmsAuditLogs;

public class ListCmsAuditLogsHandler : IRequestHandler<ListCmsAuditLogsRequest, ApiResponse<PagedResult<CmsAuditEntryDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListCmsAuditLogsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<CmsAuditEntryDto>>> Handle(ListCmsAuditLogsRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.CmsChangeService.ListAuditAsync(_currentUser.OrganizationId, request.WebsiteId, request.ChangeId, request.Action, request.PageNumber, request.PageSize, cancellationToken).ConfigureAwait(false);
        return ApiResponse<PagedResult<CmsAuditEntryDto>>.Ok(result);
    }
}
