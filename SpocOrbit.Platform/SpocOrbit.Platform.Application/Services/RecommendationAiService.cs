using System.Text.Json;
using Microsoft.Extensions.Logging;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Application.Models.Websites;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo.Recommendations;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>
/// BE-ON-011.3/.4/.9: AI-assisted drafting. Order of operations: tenant checks, settings, idempotent-retry lookup, plan and daily entitlement check, provider
/// call, strict output validation and sanitization, and only then usage recording. A failed, invalid, cancelled or retried generation is never charged. The
/// result is always a suggestion; saving it is a separate explicit create/update. Prompts and page content are never logged.
/// </summary>
public sealed class RecommendationAiService : IRecommendationAiService
{
    /// <summary>Provider calls per generation when the output fails validation (1 retry). Provider failures are never retried here.</summary>
    private const int UnusableOutputAttempts = 2;

    private readonly IRecommendationRepository _repo;
    private readonly IRecommendationSettingsRepository _settings;
    private readonly IAiUsageRepository _usage;
    private readonly IRecommendationAiClient _client;
    private readonly IEntitlementService _entitlements;
    private readonly IPlanService _plans;
    private readonly IWebsiteRepository _websites;
    private readonly RecommendationAiOptions _options;
    private readonly IClock _clock;
    private readonly ILogger<RecommendationAiService> _logger;

    public RecommendationAiService(IRecommendationRepository repo, IRecommendationSettingsRepository settings, IAiUsageRepository usage, IRecommendationAiClient client,
        IEntitlementService entitlements, IPlanService plans, IWebsiteRepository websites, RecommendationAiOptions options, IClock clock, ILogger<RecommendationAiService> logger)
    {
        _repo = repo;
        _settings = settings;
        _usage = usage;
        _client = client;
        _entitlements = entitlements;
        _plans = plans;
        _websites = websites;
        _options = options;
        _clock = clock;
        _logger = logger;
    }

    public async Task<AiGenerateResultDto> GenerateAsync(Guid organizationId, Guid userId, AiGenerateInput input, CancellationToken ct = default)
    {
        var type = ParseType(input.GenerationType);
        if (type == AiGenerationType.Explain) throw Invalid("type", "Use the explain endpoint to explain a recommendation.");
        if (type == AiGenerationType.CustomPrompt && string.IsNullOrWhiteSpace(input.Prompt)) throw Invalid("prompt", "A custom prompt is required for this generation type.");

        var site = await EnsureWebsiteAsync(organizationId, input.WebsiteId, ct);
        if (!RecommendationContract.IsOnSite(site.Url, input.PageUrl)) throw Invalid("pageUrl", "The page URL must be an http(s) URL on the website's domain.");
        var pageUrl = input.PageUrl.Trim();
        var page = await _repo.FindPageContextAsync(organizationId, input.WebsiteId, pageUrl, input.AuditId, ct);

        RecommendationRow? recommendation = null;
        if (input.RecommendationId.HasValue)
        {
            recommendation = await _repo.GetAsync(organizationId, input.RecommendationId.Value, ct) ?? throw new NotFoundException("Recommendation", input.RecommendationId.Value);
            if (recommendation.WebsiteId != input.WebsiteId) throw new NotFoundException("Recommendation", recommendation.Id);
        }

        var settings = await _settings.GetAsync(organizationId, ct);
        var includeFacts = input.IncludePageFacts && (settings?.IncludePageFacts ?? true);
        var findings = await FindingsForAsync(organizationId, input.WebsiteId, page, pageUrl, recommendation, ct);

        var context = new AiPromptContext(type, pageUrl, recommendation?.RecommendationType, input.Keywords ?? Array.Empty<string>(), input.Context, input.Prompt,
            input.Tone, input.Length, includeFacts ? page?.PageTitle : null, includeFacts ? page?.MetaDescription : null,
            includeFacts ? HeadingsSummary(page?.HeadingsJson) : null, null, FindingLines(findings), null);

        return await ExecuteAsync(organizationId, userId, input.WebsiteId, site.Url, type, recommendation?.Id, page?.CrawlPageId, pageUrl, context, settings, FindingLines(findings),
            input.IdempotencyKey, ct);
    }

    public async Task<AiExplainDto> ExplainAsync(Guid organizationId, Guid userId, Guid websiteId, Guid recommendationId, string? idempotencyKey, CancellationToken ct = default)
    {
        var site = await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var rec = await _repo.GetAsync(organizationId, recommendationId, ct);
        if (rec is null || rec.WebsiteId != websiteId) throw new NotFoundException("Recommendation", recommendationId);
        var settings = await _settings.GetAsync(organizationId, ct);
        var page = rec.CrawlPageId.HasValue ? await _repo.GetPageContextAsync(organizationId, rec.WebsiteId, rec.CrawlPageId.Value, ct) : null;
        var findings = await FindingsForAsync(organizationId, rec.WebsiteId, page, rec.PageUrl, rec, ct);
        var includeFacts = settings?.IncludePageFacts ?? true;

        var text = string.Join(" ", new[] { rec.Title, rec.Description, rec.SuggestedAction }.Where(p => !string.IsNullOrWhiteSpace(p)));
        var context = new AiPromptContext(AiGenerationType.Explain, rec.PageUrl, rec.RecommendationType, Array.Empty<string>(), null, null, null, null,
            includeFacts ? page?.PageTitle : null, includeFacts ? page?.MetaDescription : null, includeFacts ? HeadingsSummary(page?.HeadingsJson) : null, null, FindingLines(findings), text);

        var result = await ExecuteAsync(organizationId, userId, websiteId, site.Url, AiGenerationType.Explain, rec.Id, rec.CrawlPageId, rec.PageUrl, context, settings,
            FindingLines(findings), idempotencyKey, ct);
        return new AiExplainDto(result.Explanation ?? string.Empty, result.GenerationId, result.CreditsUsed);
    }

    public async Task<AiUsageDetailDto> GetUsageAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var plan = await _plans.GetCurrentPlanAsync(organizationId, ct);
        var snapshot = await _entitlements.GetSnapshotAsync(organizationId, ct);
        var item = snapshot.Items.FirstOrDefault(i => string.Equals(i.FeatureCode, FeatureCodes.OnPageAiCredits, StringComparison.OrdinalIgnoreCase));

        var (start, end) = MonthPeriod();
        var byType = await _usage.SummarizeByTypeAsync(organizationId, start, end, ct);
        var used = item?.Used ?? byType.Sum(b => b.Credits);
        var total = item?.Limit ?? 0;
        var percent = total > 0 ? Math.Round(used * 100.0 / total, 1) : 0;
        var features = byType.Select(b => new AiUsageFeatureDto(b.GenerationType, b.Credits, used > 0 ? Math.Round(b.Credits * 100.0 / used, 1) : 0)).ToList();
        // Upgrading is worth offering when the plan has no AI allowance or most of it is used.
        return new AiUsageDetailDto(used, total, item?.Remaining ?? 0, percent, plan.Plan.Name, end, item is null || !item.Enabled || percent >= 80, features);
    }

    public async Task<PagedResult<AiUsageHistoryItemDto>> ListUsageHistoryAsync(Guid organizationId, Guid websiteId, DateTimeOffset? from, DateTimeOffset? to, int page, int pageSize,
        CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        if (from > to) throw Invalid("dateRange", "The start of the date range must not be after its end.");
        var request = new PageRequest { Page = page, PageSize = pageSize };
        var (rows, total) = await _usage.ListAsync(organizationId, from, to, request.Offset, request.PageSize, ct);
        return new PagedResult<AiUsageHistoryItemDto>(rows.Select(r => new AiUsageHistoryItemDto(r.Id, r.CreatedAt, r.GenerationType, r.Credits, r.PageUrl, "Succeeded")).ToList(),
            request.Page, request.PageSize, total);
    }

    private async Task<AiGenerateResultDto> ExecuteAsync(Guid organizationId, Guid userId, Guid websiteId, string siteUrl, AiGenerationType type, Guid? recommendationId, Guid? crawlPageId,
        string pageUrl, AiPromptContext context, RecommendationSettingsRow? settings, IReadOnlyList<string> supportingFacts, string? idempotencyKey, CancellationToken ct)
    {
        if (settings is { AiEnabled: false }) throw new ConflictException("AI-assisted suggestions are disabled in the recommendation settings.");

        var key = string.IsNullOrWhiteSpace(idempotencyKey) ? Guid.NewGuid().ToString("N") : idempotencyKey.Trim();
        if (key.Length > 100) throw Invalid("idempotencyKey", "The idempotency key must be at most 100 characters.");

        // A retry of a generation that already succeeded returns the stored suggestion and is never charged again.
        var prior = await _usage.FindByKeyAsync(organizationId, key, ct);
        if (prior is not null) return Reused(prior, supportingFacts);

        var credits = AiCreditCosts.For(type);
        await _entitlements.EnsureWithinLimitAsync(organizationId, FeatureCodes.OnPageAiCredits, credits, ct);
        if (settings?.MaxAiCreditsPerDay is { } cap)
        {
            var today = new DateTimeOffset(_clock.UtcNow.UtcDateTime.Date, TimeSpan.Zero);
            var usedToday = await _usage.SumCreditsSinceAsync(organizationId, today, ct);
            if (usedToday + credits > cap)
                throw new EntitlementException(FeatureCodes.OnPageAiCredits, cap, usedToday, $"The daily AI credit limit ({usedToday}/{cap}) has been reached. Try again tomorrow or raise it in the settings.");
        }

        var model = RecommendationJson.StringList(settings?.AllowedModelsJson).FirstOrDefault();
        var request = new RecommendationAiRequest(RecommendationPromptBuilder.BuildSystemPrompt(type),
            RecommendationPromptBuilder.BuildUserPrompt(context, _options.MaxPageTextChars, _options.MaxUserTextChars), model, (double)(settings?.Temperature ?? 0.4m), "Recommendation");
        // Model output that breaks the strict contract (extra members, wrong shape, missing fields) is usually a one-off: ask once
        // more before failing. Validation is never relaxed, and nothing is charged until a usable suggestion exists.
        RecommendationAiResponse response = null!;
        AiValidationResult validation = null!;
        for (var attempt = 1; attempt <= UnusableOutputAttempts; attempt++)
        {
            response = await _client.CompleteAsync(request, ct);
            if (response.Failure != AiFailure.None)
            {
                _logger.LogWarning("AI generation {GenerationType} failed: {Failure}", type, response.Failure);
                throw response.Failure switch
                {
                    AiFailure.Disabled => (DomainException)new ExternalServiceException("AI assistance is not configured."),
                    AiFailure.RateLimited => new ServiceBusyException("The AI provider is rate limiting requests. Try again shortly."),
                    _ => new ExternalServiceException("The AI provider is unavailable. Try again shortly.")
                };
            }

            validation = AiOutputValidator.Validate(type, response.Content, siteUrl, _options.MaxOutputChars);
            if (validation.IsValid)
            {
                break;
            }
            _logger.LogWarning("AI generation {GenerationType} produced unusable output (attempt {Attempt} of {Attempts}): {Reason}",
                type, attempt, UnusableOutputAttempts, validation.Error);
        }
        if (!validation.IsValid)
        {
            throw new ExternalServiceException("The AI response could not be used. Try again.");
        }

        var now = _clock.UtcNow;
        var generationId = Guid.NewGuid();
        var log = new AiUsageLogRow
        {
            Id = generationId, OrganizationId = organizationId, WebsiteId = websiteId, RecommendationId = recommendationId, CrawlPageId = crawlPageId, PageUrl = pageUrl,
            GenerationType = type.ToString(), Credits = credits, IdempotencyKey = key, Model = response.Model, ResponseJson = RecommendationJson.Serialize(validation.Suggestion),
            CreatedBy = userId, CreatedAt = now
        };
        if (!await _usage.TryAddAsync(log, ct))
        {
            // A concurrent request with the same key won the race: return its stored result instead of charging twice.
            var winner = await _usage.FindByKeyAsync(organizationId, key, ct) ?? throw new ConflictException("The generation is already being processed.");
            return Reused(winner, supportingFacts);
        }

        await _entitlements.RecordUsageAsync(organizationId, FeatureCodes.OnPageAiCredits, credits, userId, $"AI {type}", ct);
        var snapshot = await _entitlements.GetSnapshotAsync(organizationId, ct);
        var remaining = snapshot.Items.FirstOrDefault(i => string.Equals(i.FeatureCode, FeatureCodes.OnPageAiCredits, StringComparison.OrdinalIgnoreCase))?.Remaining;

        _logger.LogInformation("AI generation {GenerationId} ({GenerationType}) completed, {Credits} credits", generationId, type, credits);
        return ToResult(generationId, type.ToString(), validation.Suggestion!, response.Model, credits, remaining, false, now, supportingFacts);
    }

    private static AiGenerateResultDto Reused(AiUsageLogRow prior, IReadOnlyList<string> supportingFacts)
    {
        AiSuggestionDto? suggestion = null;
        if (!string.IsNullOrWhiteSpace(prior.ResponseJson))
        {
            try { suggestion = JsonSerializer.Deserialize<AiSuggestionDto>(prior.ResponseJson, RecommendationJson.Options); }
            catch (JsonException) { suggestion = null; }
        }
        if (suggestion is null) throw new ConflictException("The earlier generation with this key has no stored result.");
        return ToResult(prior.Id, prior.GenerationType, suggestion, prior.Model, 0, null, true, prior.CreatedAt, supportingFacts);
    }

    private static AiGenerateResultDto ToResult(Guid id, string type, AiSuggestionDto s, string? model, int credits, long? remaining, bool reused, DateTimeOffset at,
        IReadOnlyList<string> supportingFacts) =>
        new(type, s.Title, s.MetaDescription, RecommendationContract.FormatContent(s), s.Explanation, supportingFacts, credits, at, true, id, model, remaining, reused, s);

    private async Task<WebsiteRow> EnsureWebsiteAsync(Guid organizationId, Guid websiteId, CancellationToken ct) =>
        await _websites.GetAsync(organizationId, websiteId, ct) ?? throw new NotFoundException("Website", websiteId);

    private async Task<IReadOnlyList<FindingRow>> FindingsForAsync(Guid organizationId, Guid websiteId, PageContextRow? page, string pageUrl, RecommendationRow? recommendation, CancellationToken ct)
    {
        var ids = recommendation is null ? Array.Empty<Guid>() : RecommendationJson.Guids(recommendation.FindingIdsJson).ToArray();
        if (ids.Length > 0) return await _repo.GetFindingsAsync(organizationId, websiteId, ids, ct);
        return await _repo.ListFindingsByUrlAsync(organizationId, websiteId, pageUrl, page?.CrawlJobId, ct);
    }

    private static IReadOnlyList<string> FindingLines(IReadOnlyList<FindingRow> findings) =>
        findings.Take(10).Select(f => $"{f.RuleCode} ({(SeoSeverity)f.Severity}): {f.Description}").ToList();

    private static string? HeadingsSummary(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return null;
            var parts = new List<string>();
            foreach (var el in doc.RootElement.EnumerateArray().Take(30))
                if (el.ValueKind == JsonValueKind.Object && el.TryGetProperty("level", out var l) && el.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.String)
                    parts.Add($"H{l}: {t.GetString()}");
            return parts.Count == 0 ? null : string.Join(" | ", parts);
        }
        catch (JsonException) { return null; }
    }

    private (DateTimeOffset Start, DateTimeOffset End) MonthPeriod()
    {
        var now = _clock.UtcNow;
        var start = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);
        return (start, start.AddMonths(1));
    }

    private static AiGenerationType ParseType(string value) =>
        Enum.TryParse<AiGenerationType>(value, true, out var parsed) && Enum.IsDefined(parsed)
            ? parsed
            : throw Invalid("type", $"type must be one of: {string.Join(", ", Enum.GetNames<AiGenerationType>().Where(n => n != nameof(AiGenerationType.Explain)))}.");

    private static ValidationException Invalid(string field, string message) => new(new Dictionary<string, string[]> { [field] = new[] { message } });
}
