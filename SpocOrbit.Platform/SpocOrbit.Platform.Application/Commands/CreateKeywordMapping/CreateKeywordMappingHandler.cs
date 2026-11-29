using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Keywords;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.CreateKeywordMapping;

public class CreateKeywordMappingHandler : IRequestHandler<CreateKeywordMappingRequest, ApiResponse<KeywordPageMappingDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public CreateKeywordMappingHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<KeywordPageMappingDto>> Handle(CreateKeywordMappingRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.KeywordMappingService
            .CreateAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, request.PageUrl, request.Keyword, request.MappingType, request.Source, request.SearchIntent, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<KeywordPageMappingDto>.Ok(result);
    }
}
