using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.StructuredData;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.UpdateStructuredDataIssueStatus;

public class UpdateStructuredDataIssueStatusHandler : IRequestHandler<UpdateStructuredDataIssueStatusRequest, ApiResponse<StructuredDataStatusUpdateDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public UpdateStructuredDataIssueStatusHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<StructuredDataStatusUpdateDto>> Handle(UpdateStructuredDataIssueStatusRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.StructuredDataService
            .UpdateIssueStatusAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, request.AuditId, request.IssueId, request.Status, cancellationToken).ConfigureAwait(false);
        return ApiResponse<StructuredDataStatusUpdateDto>.Ok(result);
    }
}
