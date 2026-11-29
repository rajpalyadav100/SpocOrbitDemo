using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;

namespace SpocOrbit.Platform.Application.Commands.UpdateRecommendationSettings;

/// <summary>BE-ON-011.10: saves the organization's recommendation preferences, validated against plan entitlements and the provider configuration. Owner/admin only (the controller enforces OrgAdmin).</summary>
public class UpdateRecommendationSettingsRequest : IRequest<ApiResponse<RecSettingsDto>>
{
    public Guid WebsiteId { get; set; }
    public bool EnableRules { get; set; } = true;
    public bool EnableAi { get; set; } = true;
    public string DefaultStatus { get; set; } = "Pending";
    public string DefaultPriority { get; set; } = "Medium";
    public Guid? DefaultAssigneeId { get; set; }
    public bool CreateFixTaskByDefault { get; set; }
    public bool ShowAiUsage { get; set; } = true;
    public int MaxAiPerDay { get; set; }
    public List<string>? AllowedModels { get; set; }
    public decimal Temperature { get; set; } = 0.4m;
    public bool IncludePageFacts { get; set; } = true;
}
