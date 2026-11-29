using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Seo.Recommendations;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Commands.UpdateRecommendation;

public class UpdateRecommendationHandler : IRequestHandler<UpdateRecommendationRequest, ApiResponse<RecommendationDetailDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public UpdateRecommendationHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<RecommendationDetailDto>> Handle(UpdateRecommendationRequest request, CancellationToken cancellationToken)
    {
        var isAdmin = RecommendationContract.IsAdmin(_currentUser.Roles);
        if (!string.IsNullOrWhiteSpace(request.Status) && Enum.TryParse<RecommendationStatus>(request.Status, true, out var requested) && RecommendationContract.RequiresAdmin(requested) && !isAdmin)
            throw new ForbiddenException("Only an owner or admin can approve or dismiss a recommendation.");
        var input = new UpdateRecommendationInput(request.Type, request.Priority, request.Title, request.Notes, request.Status, request.AssigneeId, request.Tags, request.CreateFixTask,
            request.EvidenceIds is null && request.IssueIds is null ? null : (request.EvidenceIds ?? new()).Concat(request.IssueIds ?? new()).Distinct().ToList(), request.AiSuggestion);
        var updated = await _serviceContainer.RecommendationService.UpdateAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, request.Id, input, cancellationToken).ConfigureAwait(false);
        var result = RecommendationContract.Enrich(updated, isAdmin);
        return ApiResponse<RecommendationDetailDto>.Ok(result, "Recommendation updated.");
    }
}
