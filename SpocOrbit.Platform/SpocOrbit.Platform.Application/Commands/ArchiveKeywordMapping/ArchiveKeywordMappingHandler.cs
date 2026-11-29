using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Keywords;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.ArchiveKeywordMapping;

public class ArchiveKeywordMappingHandler : IRequestHandler<ArchiveKeywordMappingRequest, ApiResponse<bool>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ArchiveKeywordMappingHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<bool>> Handle(ArchiveKeywordMappingRequest request, CancellationToken cancellationToken)
    {
        await _serviceContainer.KeywordMappingService
            .ArchiveAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, request.MappingId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<bool>.Ok(true);
    }
}
