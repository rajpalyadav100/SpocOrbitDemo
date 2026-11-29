using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Fixes;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.RecordFixAction;

public class RecordFixActionHandler : IRequestHandler<RecordFixActionRequest, ApiResponse<FixRecommendationDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public RecordFixActionHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<FixRecommendationDto>> Handle(RecordFixActionRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.FixService
            .RecordActionAsync(_currentUser.OrganizationId, _currentUser.UserId, request.FixId, request.Action,
                request.Metadata, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<FixRecommendationDto>.Ok(result, "Fix action recorded.");
    }
}
