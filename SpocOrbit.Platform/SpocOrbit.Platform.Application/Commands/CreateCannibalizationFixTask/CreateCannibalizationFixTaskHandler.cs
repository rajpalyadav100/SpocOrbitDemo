using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Keywords;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.CreateCannibalizationFixTask;

public class CreateCannibalizationFixTaskHandler : IRequestHandler<CreateCannibalizationFixTaskRequest, ApiResponse<CannibalizationFixTaskDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public CreateCannibalizationFixTaskHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<CannibalizationFixTaskDto>> Handle(CreateCannibalizationFixTaskRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.CannibalizationService
            .CreateFixTaskAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, request.CandidateId, request.Note, request.AssigneeUserId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<CannibalizationFixTaskDto>.Ok(result);
    }
}
