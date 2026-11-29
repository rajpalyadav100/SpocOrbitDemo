using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Metadata;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetMetadataSummary;

public class GetMetadataSummaryHandler : IRequestHandler<GetMetadataSummaryRequest, ApiResponse<MetadataSummaryDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetMetadataSummaryHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<MetadataSummaryDto>> Handle(GetMetadataSummaryRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.MetadataAnalysisService
            .GetSummaryAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<MetadataSummaryDto>.Ok(result);
    }
}
