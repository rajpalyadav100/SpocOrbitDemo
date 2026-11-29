using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Seo.Recommendations;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.CreateRecommendation;

public class CreateRecommendationHandler : IRequestHandler<CreateRecommendationRequest, ApiResponse<RecommendationDetailDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public CreateRecommendationHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<RecommendationDetailDto>> Handle(CreateRecommendationRequest request, CancellationToken cancellationToken)
    {
        var input = new CreateRecommendationInput(request.WebsiteId, request.AuditId, request.PageUrl, request.Type, request.Priority, request.Title, request.Notes, request.Status,
            request.AssigneeId, request.Tags, request.CreateFixTask, request.EvidenceIds is null && request.IssueIds is null ? null : (request.EvidenceIds ?? new()).Concat(request.IssueIds ?? new()).Distinct().ToList(), request.AiSuggestion);
        var created = await _serviceContainer.RecommendationService.CreateAsync(_currentUser.OrganizationId, _currentUser.UserId, input, request.IdempotencyKey, cancellationToken).ConfigureAwait(false);
        var result = RecommendationContract.Enrich(created, RecommendationContract.IsAdmin(_currentUser.Roles));
        return ApiResponse<RecommendationDetailDto>.Ok(result, "Recommendation created.");
    }
}
