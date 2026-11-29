using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Keywords;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.UpdateKeywordMapping;

public class UpdateKeywordMappingHandler : IRequestHandler<UpdateKeywordMappingRequest, ApiResponse<KeywordPageMappingDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public UpdateKeywordMappingHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<KeywordPageMappingDto>> Handle(UpdateKeywordMappingRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.KeywordMappingService
            .UpdateAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, request.MappingId, request.Keyword, request.MappingType, request.SearchIntent, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<KeywordPageMappingDto>.Ok(result);
    }
}
