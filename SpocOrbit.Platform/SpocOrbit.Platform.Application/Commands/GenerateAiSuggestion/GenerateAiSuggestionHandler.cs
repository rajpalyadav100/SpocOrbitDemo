using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.GenerateAiSuggestion;

public class GenerateAiSuggestionHandler : IRequestHandler<GenerateAiSuggestionRequest, ApiResponse<AiGenerateResultDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GenerateAiSuggestionHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<AiGenerateResultDto>> Handle(GenerateAiSuggestionRequest request, CancellationToken cancellationToken)
    {
        var input = new AiGenerateInput(request.WebsiteId, request.AuditId, request.PageUrl, request.Type, request.Keywords, request.Context, request.Prompt, request.Tone,
            request.Length, request.IncludePageFacts, request.RecommendationId, request.IdempotencyKey);
        var result = await _serviceContainer.RecommendationAiService.GenerateAsync(_currentUser.OrganizationId, _currentUser.UserId, input, cancellationToken).ConfigureAwait(false);
        return ApiResponse<AiGenerateResultDto>.Ok(result);
    }
}
