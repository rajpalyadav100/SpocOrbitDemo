using System.Diagnostics;
using System.Text.Json;
using SpocOrbit.Platform.Application.Accessibility;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Fixes;
using SpocOrbit.Platform.Application.Models.Fixes;
using SpocOrbit.Platform.Application.Models.Problems;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>DG-FIX-001 / BE-FIX-001: turns a finding into a deterministic, confidence-rated, suggested fix.
/// IMPORTANT boundary: this service only ever *recommends*. It makes no network calls (no page fetch, no AI), has no
/// dependency that could write to a customer's code, repository, CMS or server, and there is no "apply" operation
/// anywhere in it or its callers (a reflection test enforces the dependency rule).</summary>
public sealed class FixService : IFixService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);


    private readonly IProblemRepository _problems;
    private readonly IFixRepository _fixes;
    private readonly IFixCenterRepository _center;
    private readonly IWebsiteRepository _websites;
    private readonly IOrganizationRepository _organizations;
    private readonly IAccessibilityRuleCatalog _rules;
    private readonly AccessibilityOptions _a11yOptions;
    private readonly ILogger<FixService> _logger;

    public FixService(IProblemRepository problems, IFixRepository fixes, IFixCenterRepository center, IWebsiteRepository websites,
        IOrganizationRepository organizations, IAccessibilityRuleCatalog rules, AccessibilityOptions a11yOptions,
        ILogger<FixService> logger)
    {
        _problems = problems;
        _fixes = fixes;
        _center = center;
        _websites = websites;
        _organizations = organizations;
        _rules = rules;
        _a11yOptions = a11yOptions;
        _logger = logger;
    }

    public async Task<FixRecommendationDto> GetOrGenerateAsync(Guid organizationId, Guid userId, ProblemSource source,
        Guid findingId, CancellationToken ct = default)
    {
        // The finding lookup is itself tenant-scoped (organization_id filtered in SQL) — reused from DG-PROB-001.
        var finding = await _problems.GetDetailAsync(organizationId, source, findingId, ct)
            ?? throw new NotFoundException("Problem", findingId);
        var website = await _websites.GetAsync(organizationId, finding.WebsiteId, ct)
            ?? throw new NotFoundException("Website", finding.WebsiteId);

        var template = FixTemplateCatalog.Get(finding.RuleCode);
        if (template is null)
        {
            FixMetrics.RecordNoTemplate(finding.RuleCode);
            throw new ValidationException(new Dictionary<string, string[]>
            {
                ["ruleCode"] = new[] { $"FIX.NO_TEMPLATE: there is no fix template for rule {finding.RuleCode}." }
            });
        }

        var context = FixContextBuilder.Build(finding, source, website.Name, website.Url);
        var evidenceHash = FixContextBuilder.EvidenceHash(finding);

        var row = await _center.GetByKeyAsync(organizationId, finding.WebsiteId, finding.Fingerprint, template.TemplateKey,
            template.Version, evidenceHash, ct);
        row ??= await GenerateAndStoreAsync(organizationId, userId, finding, source, context, template, evidenceHash, ct);

        var mark = await _center.GetActiveMarkAsync(organizationId, finding.WebsiteId, finding.Fingerprint, ct);
        var markDto = mark is null ? null : await ToMarkDtoAsync(organizationId, userId, mark, ct);
        var ruleSet = await _rules.GetAsync(ct);

        return ToDto(row, finding, context, markDto, FixRuleTitles.Title(finding.RuleCode, ruleSet),
            source == ProblemSource.Accessibility ? _a11yOptions.DisclaimerText : null);
    }

    public async Task<FixRecommendationDto> RecordActionAsync(Guid organizationId, Guid? userId, Guid fixId,
        FixAuditAction action, string? metadata, CancellationToken ct = default)
    {
        // Legacy (v1) endpoint: kept so existing clients keep working. The fix must belong to the caller's organization
        // before anything is recorded.
        var existing = await _fixes.GetByIdAsync(organizationId, fixId, ct)
            ?? throw new NotFoundException("FixRecommendation", fixId);

        await _fixes.RecordAuditAsync(organizationId, userId, fixId, action, Truncate(metadata, 200), ct);

        var row = action switch
        {
            FixAuditAction.MarkedForReview => await _fixes.UpdateStatusAsync(organizationId, fixId, FixReviewStatus.MarkedForReview, ct),
            FixAuditAction.Dismissed => await _fixes.UpdateStatusAsync(organizationId, fixId, FixReviewStatus.Dismissed, ct),
            _ => existing
        };

        return row is null ? throw new NotFoundException("FixRecommendation", fixId) : ToLegacyDto(row);
    }

    // ---- generation ----

    private async Task<FixRecommendationRow> GenerateAndStoreAsync(Guid organizationId, Guid userId, ProblemDetailRow finding,
        ProblemSource source, FixContext context, IFixTemplate template, string evidenceHash, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        var content = FixContentCatalog.Get(template.TemplateKey, finding.RuleCode) ?? FixContentCatalog.Fallback;

        var result = Build(template, context, content, out var rejectedBy);
        if (rejectedBy is not null)
        {
            // Never present output that failed validation: fall back to guidance only and say so in the audit.
            FixMetrics.RecordRejected(template.TemplateKey, rejectedBy);
            _logger.LogWarning("FixGenerationRejected template {TemplateKey} v{Version}: {Rule}", template.TemplateKey, template.Version, rejectedBy);
            await _center.AddAuditEventAsync(new NewFixAuditEvent(organizationId, finding.WebsiteId, finding.Fingerprint, finding.Id, null,
                "GenerationRejected", null, Serialize(new { templateKey = template.TemplateKey, templateVersion = template.Version, rule = rejectedBy }),
                CorrelationId(), null), ct);

            result = BuildGuidanceOnly(template, context, content);
        }

        var first = result.Draft.Examples.FirstOrDefault();
        var stored = await _center.AddRecommendationAsync(organizationId, new NewFixRecommendation(
            finding.WebsiteId, source.ToString(), finding.Id, finding.Fingerprint, FixRuleTitles.Category(source.ToString()), finding.RuleCode,
            template.TemplateKey, template.Version, evidenceHash, result.Draft.FixType, result.Confidence.Score, result.Confidence.Band,
            Serialize(result.Confidence.Factors), result.Review.Requirement, Serialize(result.Review.Reasons), content.Impact,
            Serialize(content.Steps), Serialize(result.Draft.Examples), Serialize(result.Draft.Metadata), Serialize(content.References),
            Serialize(new { count = result.Draft.OtherElementsCount, selectors = result.Draft.OtherElementSelectors }),
            (int)LegacyKind(result.Draft.FixType), (int)LegacyConfidence(result.Confidence.Band),
            result.Review.Requirement != ReviewRequirements.None, content.Impact, first?.Before, first?.After), ct);

        sw.Stop();
        FixMetrics.RecordGenerated(template.TemplateKey, result.Confidence.Band, result.Review.Requirement, sw.ElapsedMilliseconds);

        // Audit details carry identifiers and classifications only — never code or snippets.
        await _center.AddAuditEventAsync(new NewFixAuditEvent(organizationId, finding.WebsiteId, finding.Fingerprint, finding.Id, stored.Id,
            "Generated", null,
            Serialize(new
            {
                recommendationId = stored.Id, templateKey = template.TemplateKey, templateVersion = template.Version,
                confidenceScore = result.Confidence.Score, band = result.Confidence.Band,
                reviewRequirement = result.Review.Requirement, triggeredByUserId = userId
            }),
            CorrelationId(), null), ct);

        return stored;
    }

    private sealed record BuiltFix(FixDraft Draft, ConfidenceResult Confidence, ReviewResult Review);

    private static BuiltFix Build(IFixTemplate template, FixContext context, FixContentEntry content, out string? rejectedBy)
    {
        FixDraft draft;
        try
        {
            draft = template.Generate(context);
        }
        catch (Exception)
        {
            rejectedBy = "template_error";
            return BuildGuidanceOnly(template, context, content);
        }

        var confidence = ConfidenceCalculator.Compute(template, draft, context);
        var review = ReviewClassifier.Classify(confidence.Band, draft, context);
        var warning = ReviewClassifier.Warning(review.Requirement, review.Reasons);

        rejectedBy = FixOutputValidator.Validate(content.Impact, content.Steps, draft.Examples, warning);
        return new BuiltFix(draft, confidence, review);
    }

    private static BuiltFix BuildGuidanceOnly(IFixTemplate template, FixContext context, FixContentEntry content)
    {
        var draft = new FixDraft(FixTypes.GuidanceOnly);
        var confidence = ConfidenceCalculator.Compute(template, draft, context);
        var review = ReviewClassifier.Classify(confidence.Band, draft, context);
        return new BuiltFix(draft, confidence, review);
    }

    // ---- mapping ----

    private FixRecommendationDto ToDto(FixRecommendationRow r, ProblemDetailRow finding, FixContext context, ReviewMarkDto? mark,
        string ruleTitle, string? disclaimer)
    {
        var legacy = ToLegacyDto(r);
        if (r.ConfidenceBand is null || r.ConfidenceScore is null) return legacy; // generated before the template catalogue

        var reasons = Deserialize<List<ReviewReasonDto>>(r.ReviewReasons) ?? new List<ReviewReasonDto>();
        var requirement = r.ReviewRequirement ?? ReviewRequirements.Required;
        var other = Deserialize<OtherElements>(r.OtherElements);

        return legacy with
        {
            TemplateKey = r.TemplateKey,
            TemplateVersion = r.TemplateVersion,
            FixType = r.FixType,
            ConfidenceScore = r.ConfidenceScore,
            ConfidenceBand = r.ConfidenceBand,
            ConfidenceFactors = Deserialize<List<ConfidenceFactorDto>>(r.ConfidenceFactors) ?? new List<ConfidenceFactorDto>(),
            ReviewRequirement = requirement,
            ReviewReasons = reasons,
            Presentation = ReviewClassifier.Presentation(r.ConfidenceBand, requirement),
            ReviewWarning = ReviewClassifier.Warning(requirement, reasons),
            Problem = new FixProblemSectionDto(ruleTitle, ((ProblemSeverity)finding.Severity).ToString(),
                finding.ChangeStatus ?? "Unclassified", finding.WebsiteName, finding.Url, finding.Description),
            Impact = r.Impact,
            Evidence = new FixEvidenceRefDto(finding.Source == nameof(ProblemSource.Accessibility) ? "a11y.v1" : "seo.v1",
                context.TotalElementCount, EvidenceSummary(finding, context)),
            Steps = Deserialize<List<string>>(r.Steps) ?? new List<string>(),
            CodeExamples = Deserialize<List<CodeExampleDto>>(r.CodeExamples) ?? new List<CodeExampleDto>(),
            BeforeAfterMetadata = Deserialize<Dictionary<string, object?>>(r.BeforeAfterMetadata) ?? new Dictionary<string, object?>(),
            References = Deserialize<List<ReferenceDto>>(r.ReferencesJson) ?? new List<ReferenceDto>(),
            OtherElementsCount = other?.Count ?? 0,
            OtherElementSelectors = other?.Selectors ?? new List<string>(),
            ReviewMark = mark,
            IsCurrent = finding.IsCurrent,
            Disclaimer = disclaimer
        };
    }

    private static string EvidenceSummary(ProblemDetailRow finding, FixContext context) =>
        finding.Source == nameof(ProblemSource.Accessibility)
            ? $"{context.TotalElementCount} affected element(s)"
            : Truncate(ContentSafetyGuard.StripControl(finding.Evidence ?? string.Empty).Trim(), 200) ?? string.Empty;

    private static FixRecommendationDto ToLegacyDto(FixRecommendationRow r) => new(
        r.Id, r.WebsiteId, r.Source, r.FindingId, r.RuleCode,
        ((FixKind)r.FixKind).ToString(), ((FixConfidence)r.Confidence).ToString(), r.RequiresManualReview,
        r.Guidance, r.CodeBefore, r.CodeAfter, r.GeneratedBy, ((FixReviewStatus)r.Status).ToString(),
        r.GeneratedAt, r.UpdatedAt);

    private async Task<ReviewMarkDto> ToMarkDtoAsync(Guid organizationId, Guid userId, ReviewMarkRow mark, CancellationToken ct)
    {
        var role = await _organizations.GetMemberRoleAsync(organizationId, userId, ct);
        return ReviewMarkMapper.ToDto(mark, userId, role);
    }

    private static FixKind LegacyKind(string fixType) => fixType switch
    {
        FixTypes.CodeChange or FixTypes.ConfigChange => FixKind.CodeSnippet,
        FixTypes.ContentChange => FixKind.ContentSuggestion,
        _ => FixKind.ManualGuidance
    };

    private static FixConfidence LegacyConfidence(string band) => band switch
    {
        ConfidenceBands.High => FixConfidence.High,
        ConfidenceBands.Medium => FixConfidence.Medium,
        _ => FixConfidence.Low
    };

    private static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Json);
    private static T? Deserialize<T>(string? json) => string.IsNullOrWhiteSpace(json) ? default : JsonSerializer.Deserialize<T>(json, Json);
    private static string? Truncate(string? value, int max) => value is null || value.Length <= max ? value : value[..max];
    private static string? CorrelationId() => Activity.Current?.TraceId.ToString();

    private sealed record OtherElements(int Count, List<string> Selectors);
}

/// <summary>Shared mapping of a stored review mark to its API shape (ETag = base64 of the SQL row version).</summary>
public static class ReviewMarkMapper
{
    public static ReviewMarkDto ToDto(ReviewMarkRow mark, Guid callerUserId, int? callerRole) => new(
        mark.Id, mark.State, mark.Note,
        new UserRefDto(mark.MarkedByUserId, mark.MarkedByName ?? "Unknown user"), mark.MarkedAt,
        mark.AssigneeUserId is { } assignee ? new UserRefDto(assignee, mark.AssigneeName ?? "Unknown user") : null,
        mark.ClearedByUserId is { } cleared ? new UserRefDto(cleared, mark.ClearedByName ?? "Unknown user") : null,
        mark.ClearedAt, CanClear(mark, callerUserId, callerRole), Convert.ToBase64String(mark.RowVersion));

    /// <summary>The marker, the assignee, or an Owner/Admin may clear a mark.</summary>
    public static bool CanClear(ReviewMarkRow mark, Guid callerUserId, int? callerRole) =>
        callerUserId == mark.MarkedByUserId || callerUserId == mark.AssigneeUserId
        || callerRole is (int)OrganizationRole.Admin or (int)OrganizationRole.Owner;
}
