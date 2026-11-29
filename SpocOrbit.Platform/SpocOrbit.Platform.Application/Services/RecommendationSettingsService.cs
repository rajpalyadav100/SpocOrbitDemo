using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo.Recommendations;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>
/// BE-ON-011.10: organization-level recommendation preferences. Settings are scoped to the caller's organization (the route's website is only checked for
/// ownership) and validated against the plan entitlements and the provider configuration (allowed models, temperature range). No provider secret is ever
/// stored or returned. <c>CanEdit</c> is left false here; the handler sets it from the caller's role.
/// </summary>
public sealed class RecommendationSettingsService : IRecommendationSettingsService
{
    private readonly IRecommendationSettingsRepository _repo;
    private readonly IRecommendationAiClient _client;
    private readonly IEntitlementService _entitlements;
    private readonly IOrganizationRepository _orgs;
    private readonly IWebsiteRepository _websites;
    private readonly RecommendationAiOptions _options;
    private readonly IClock _clock;

    public RecommendationSettingsService(IRecommendationSettingsRepository repo, IRecommendationAiClient client, IEntitlementService entitlements, IOrganizationRepository orgs,
        IWebsiteRepository websites, RecommendationAiOptions options, IClock clock)
    {
        _repo = repo;
        _client = client;
        _entitlements = entitlements;
        _orgs = orgs;
        _websites = websites;
        _options = options;
        _clock = clock;
    }

    public async Task<RecSettingsDto> GetAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        return await LoadAsync(organizationId, ct);
    }

    public async Task<RecSettingsDto> UpdateAsync(Guid organizationId, Guid userId, Guid websiteId, RecSettingsDto input, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var status = Parse<RecommendationStatus>(input.DefaultStatus, "defaultStatus");
        if (status is not (RecommendationStatus.Pending or RecommendationStatus.InReview)) throw Invalid("defaultStatus", "The default status must be Pending or InReview.");
        var priority = Parse<RecommendationPriority>(input.DefaultPriority, "defaultPriority");

        if (input.Temperature < 0m || (double)input.Temperature > _options.MaxTemperature)
            throw Invalid("temperature", $"The temperature must be between 0 and {_options.MaxTemperature}.");

        var models = (input.AllowedModels ?? Array.Empty<string>()).Select(m => m?.Trim() ?? string.Empty).Where(m => m.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (models.Any(m => !_client.AvailableModels.Contains(m, StringComparer.OrdinalIgnoreCase))) throw Invalid("allowedModels", "A selected model is not available in the AI configuration.");

        if (input.EnableAi && !await _entitlements.IsFeatureEnabledAsync(organizationId, FeatureCodes.OnPageAiCredits, ct))
            throw Invalid("enableAi", "Your plan does not include AI-assisted suggestions.");

        var monthly = await MonthlyLimitAsync(organizationId, ct);
        if (input.MaxAiPerDay < 0) throw Invalid("maxAiPerDay", "The daily limit must not be negative.");
        if (monthly.HasValue && input.MaxAiPerDay > monthly.Value) throw Invalid("maxAiPerDay", $"The daily limit cannot exceed the plan's monthly allowance ({monthly}).");

        if (input.DefaultAssigneeId.HasValue && (await _orgs.GetMembersAsync(organizationId, ct)).All(m => m.UserId != input.DefaultAssigneeId.Value))
            throw Invalid("defaultAssigneeId", "The default assignee must be a member of the organization.");

        await _repo.UpsertAsync(organizationId, new RecommendationSettingsRow
        {
            RuleBasedEnabled = input.EnableRules, AiEnabled = input.EnableAi, DefaultStatus = status.ToString(), DefaultPriority = priority.ToString(),
            DefaultAssigneeId = input.DefaultAssigneeId, CreateFixTaskDefault = input.CreateFixTaskByDefault, ShowAiUsage = input.ShowAiUsage,
            MaxAiCreditsPerDay = input.MaxAiPerDay == 0 ? null : input.MaxAiPerDay, // 0 means no daily cap
            AllowedModelsJson = models.Count == 0 ? null : RecommendationJson.Serialize(models), Temperature = input.Temperature, IncludePageFacts = input.IncludePageFacts,
            UpdatedAt = _clock.UtcNow
        }, userId, ct);
        return await LoadAsync(organizationId, ct);
    }

    private async Task<RecSettingsDto> LoadAsync(Guid organizationId, CancellationToken ct)
    {
        var row = await _repo.GetAsync(organizationId, ct);
        var monthly = await MonthlyLimitAsync(organizationId, ct);
        var available = _client.AvailableModels;
        if (row is null)
            return new RecSettingsDto(true, true, nameof(RecommendationStatus.Pending), nameof(RecommendationPriority.Medium), null, false, true, 0, monthly, Array.Empty<string>(), available, 0.4m, true,
                true, true, false);
        return new RecSettingsDto(row.RuleBasedEnabled, row.AiEnabled, row.DefaultStatus, row.DefaultPriority, row.DefaultAssigneeId, row.CreateFixTaskDefault, row.ShowAiUsage,
            row.MaxAiCreditsPerDay ?? 0, monthly, RecommendationJson.StringList(row.AllowedModelsJson), available, row.Temperature, row.IncludePageFacts, true, true, false);
    }

    private async Task<long?> MonthlyLimitAsync(Guid organizationId, CancellationToken ct)
    {
        var snapshot = await _entitlements.GetSnapshotAsync(organizationId, ct);
        return snapshot.Items.FirstOrDefault(i => string.Equals(i.FeatureCode, FeatureCodes.OnPageAiCredits, StringComparison.OrdinalIgnoreCase))?.Limit;
    }

    private async Task EnsureWebsiteAsync(Guid organizationId, Guid websiteId, CancellationToken ct) =>
        _ = await _websites.GetAsync(organizationId, websiteId, ct) ?? throw new NotFoundException("Website", websiteId);

    private static T Parse<T>(string value, string field) where T : struct, Enum =>
        Enum.TryParse<T>(value, true, out var parsed) && Enum.IsDefined(parsed)
            ? parsed
            : throw Invalid(field, $"{field} must be one of: {string.Join(", ", Enum.GetNames<T>())}.");

    private static ValidationException Invalid(string field, string message) => new(new Dictionary<string, string[]> { [field] = new[] { message } });
}
