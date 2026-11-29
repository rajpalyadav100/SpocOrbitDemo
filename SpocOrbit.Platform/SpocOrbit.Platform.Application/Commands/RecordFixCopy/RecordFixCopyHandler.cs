using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.RecordFixCopy;

public class RecordFixCopyHandler : IRequestHandler<RecordFixCopyRequest, ApiResponse<bool>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public RecordFixCopyHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<bool>> Handle(RecordFixCopyRequest request, CancellationToken cancellationToken)
    {
        await _serviceContainer.FixCenterService
            .RecordCopyAsync(_currentUser.OrganizationId, _currentUser.UserId, request.Source, request.FindingId,
                request.RecommendationId, request.CodeExampleId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<bool>.Ok(true);
    }
}
