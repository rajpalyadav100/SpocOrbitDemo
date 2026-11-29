using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Keywords;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetKeywordMapping;

public class GetKeywordMappingHandler : IRequestHandler<GetKeywordMappingRequest, ApiResponse<KeywordPageMappingDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetKeywordMappingHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<KeywordPageMappingDto>> Handle(GetKeywordMappingRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.KeywordMappingService
            .GetAsync(_currentUser.OrganizationId, request.WebsiteId, request.MappingId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<KeywordPageMappingDto>.Ok(result);
    }
}
