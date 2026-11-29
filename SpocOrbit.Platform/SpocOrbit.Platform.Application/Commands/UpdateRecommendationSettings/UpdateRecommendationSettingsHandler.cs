using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Seo.Recommendations;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.UpdateRecommendationSettings;

public class UpdateRecommendationSettingsHandler : IRequestHandler<UpdateRecommendationSettingsRequest, ApiResponse<RecSettingsDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public UpdateRecommendationSettingsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<RecSettingsDto>> Handle(UpdateRecommendationSettingsRequest request, CancellationToken cancellationToken)
    {
        var input = new RecSettingsDto(request.EnableRules, request.EnableAi, request.DefaultStatus, request.DefaultPriority, request.DefaultAssigneeId, request.CreateFixTaskByDefault,
            request.ShowAiUsage, request.MaxAiPerDay, null, request.AllowedModels ?? new(), Array.Empty<string>(), request.Temperature, request.IncludePageFacts, true, true, true);
        var saved = await _serviceContainer.RecommendationSettingsService.UpdateAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, input, cancellationToken).ConfigureAwait(false);
        var result = saved with { CanEdit = RecommendationContract.IsAdmin(_currentUser.Roles) };
        return ApiResponse<RecSettingsDto>.Ok(result, "Recommendation settings saved.");
    }
}
