using System.Text.Json;
using SpocOrbit.Platform.Application.Accessibility;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Fixes;
using SpocOrbit.Platform.Application.Models.Fixes;
using SpocOrbit.Platform.Application.Models.Problems;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>BE-FIX-001 Fix Center. Groups come from the rule catalogue plus the organization's current problems; review
/// marks are keyed by (website, fingerprint) so they survive re-crawls; every action is appended to the audit with
/// identifiers only (never code or note text). Nothing here can change a customer's website.</summary>
public sealed class FixCenterService : IFixCenterService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly string[] Categories = { "SEO", "Accessibility" };
    private static readonly string[] MarkStates = { "MarkedForReview", "Cleared" };
    private const int MaxNoteLength = 1000;

    private readonly IFixCenterRepository _center;
    private readonly IFixRepository _fixes;
    private readonly IProblemRepository _problems;
    private readonly IOrganizationRepository _organizations;
    private readonly IAccessibilityRuleCatalog _rules;
    private readonly IClock _clock;

    public FixCenterService(IFixCenterRepository center, IFixRepository fixes, IProblemRepository problems,
        IOrganizationRepository organizations, IAccessibilityRuleCatalog rules, IClock clock)
    {
        _center = center;
        _fixes = fixes;
        _problems = problems;
        _organizations = organizations;
        _rules = rules;
        _clock = clock;
    }

    // ---------------- groups ----------------

    private sealed record GroupMeta(IFixTemplate Template, FixContentEntry Content, string Band, string Review);

    private static GroupMeta? MetaFor(string ruleCode)
    {
        var template = FixTemplateCatalog.Get(ruleCode);
        if (template is null) return null;

        var band = ConfidenceBands.For(template.BaseConfidence);
        return new GroupMeta(template, FixContentCatalog.Get(template.TemplateKey, ruleCode) ?? FixContentCatalog.Fallback, band,
            TypicalReview(template, band));
    }

    /// <summary>What reviewing usually looks like for this template (group level, before any evidence): content that a person
    /// must write, or settings that may be intentional, always need review.</summary>
    private static string TypicalReview(IFixTemplate template, string band)
    {
        if (band == ConfidenceBands.Low || template.FixType == FixTypes.ContentChange || template.TemplateKey == "fix.seo.indexability")
            return ReviewRequirements.Required;
        return band == ConfidenceBands.Medium || template.FixType == FixTypes.ConfigChange
            ? ReviewRequirements.Recommended
            : ReviewRequirements.None;
    }

    private async Task<List<(FixGroupListItemDto Dto, FixGroupRow Row, GroupMeta Meta)>> BuildGroupsAsync(Guid organizationId,
        Guid? websiteId, CancellationToken ct)
    {
        var rows = await _center.ListGroupsAsync(organizationId, websiteId, ct);
        var ruleSet = await _rules.GetAsync(ct);
        var groups = new List<(FixGroupListItemDto, FixGroupRow, GroupMeta)>();

        foreach (var row in rows)
        {
            var meta = MetaFor(row.RuleCode);
            if (meta is null) continue;

            var dto = new FixGroupListItemDto(row.RuleCode, FixRuleTitles.Title(row.RuleCode, ruleSet), FixRuleTitles.Category(row.Source),
                meta.Template.TemplateKey, meta.Template.FixType, meta.Band, meta.Review,
                ((ProblemSeverity)row.HighestSeverity).ToString(), row.ProblemCount, row.AffectedElements, row.WebsiteCount,
                row.MarkedForReviewCount, FirstSentence(meta.Content.Impact));
            groups.Add((dto, row, meta));
        }

        return groups;
    }

    public async Task<FixCenterSummaryDto> GetSummaryAsync(Guid organizationId, Guid userId, Guid? websiteId, CancellationToken ct = default)
    {
        var groups = await BuildGroupsAsync(organizationId, websiteId, ct);
        var counts = await _center.GetMarkCountsAsync(organizationId, websiteId, userId, ct);

        int Sum(Func<(FixGroupListItemDto Dto, FixGroupRow Row, GroupMeta Meta), bool> where) =>
            groups.Where(where).Sum(g => g.Row.ProblemCount);

        return new FixCenterSummaryDto(
            ProblemsWithFixes: groups.Sum(g => g.Row.ProblemCount),
            FixGroups: groups.Count,
            ByConfidenceBand: new[] { ConfidenceBands.High, ConfidenceBands.Medium, ConfidenceBands.Low }
                .ToDictionary(b => b, b => Sum(g => g.Meta.Band == b)),
            ByFixType: new[] { FixTypes.CodeChange, FixTypes.ContentChange, FixTypes.ConfigChange, FixTypes.GuidanceOnly }
                .ToDictionary(t => t, t => Sum(g => g.Meta.Template.FixType == t)),
            ByCategory: Categories.ToDictionary(c => c, c => Sum(g => g.Dto.Category == c)),
            ManualReviewRequired: Sum(g => g.Meta.Review == ReviewRequirements.Required),
            MarkedForReview: counts.MarkedForReview,
            AssignedToMe: counts.AssignedToMe);
    }

    public async Task<PagedResult<FixGroupListItemDto>> ListGroupsAsync(Guid organizationId, FixGroupFilter filter, int page, int pageSize,
        CancellationToken ct = default)
    {
        var categories = Csv(filter.Category, "category", Categories);
        var bands = Csv(filter.Confidence, "confidence", new[] { ConfidenceBands.High, ConfidenceBands.Medium, ConfidenceBands.Low });
        var types = Csv(filter.FixType, "fixType", new[] { FixTypes.CodeChange, FixTypes.ContentChange, FixTypes.ConfigChange, FixTypes.GuidanceOnly });
        var reviews = Csv(filter.Review, "review", new[] { ReviewRequirements.None, ReviewRequirements.Recommended, ReviewRequirements.Required });
        var query = filter.Query?.Trim();

        var groups = (await BuildGroupsAsync(organizationId, filter.WebsiteId, ct))
            .Where(g => categories.Count == 0 || categories.Contains(g.Dto.Category))
            .Where(g => bands.Count == 0 || bands.Contains(g.Meta.Band))
            .Where(g => types.Count == 0 || types.Contains(g.Meta.Template.FixType))
            .Where(g => reviews.Count == 0 || reviews.Contains(g.Meta.Review))
            .Where(g => string.IsNullOrEmpty(query)
                || g.Dto.RuleTitle.Contains(query, StringComparison.OrdinalIgnoreCase)
                || g.Dto.RuleCode.Contains(query, StringComparison.OrdinalIgnoreCase))
            .ToList();

        var ordered = Sort(groups, filter.Sort).Select(g => g.Dto).ToList();
        var paging = new PageRequest { Page = page, PageSize = pageSize };
        return new PagedResult<FixGroupListItemDto>(ordered.Skip(paging.Offset).Take(paging.PageSize).ToList(), paging.Page, paging.PageSize, ordered.Count);
    }

    private static IEnumerable<(FixGroupListItemDto Dto, FixGroupRow Row, GroupMeta Meta)> Sort(
        List<(FixGroupListItemDto Dto, FixGroupRow Row, GroupMeta Meta)> groups, string? sort)
    {
        var tokens = Csv(sort, "sort", new[] { "problemCount", "severity", "confidence", "rule", "elements" }, allowDescending: true);
        if (tokens.Count == 0) tokens = new List<string> { "-problemCount" };

        IOrderedEnumerable<(FixGroupListItemDto Dto, FixGroupRow Row, GroupMeta Meta)>? ordered = null;
        foreach (var token in tokens)
        {
            var desc = token.StartsWith('-');
            Func<(FixGroupListItemDto Dto, FixGroupRow Row, GroupMeta Meta), object> key = token.TrimStart('-') switch
            {
                "severity" => g => g.Row.HighestSeverity,
                "confidence" => g => g.Meta.Template.BaseConfidence,
                "rule" => g => g.Dto.RuleTitle,
                "elements" => g => g.Row.AffectedElements,
                _ => g => g.Row.ProblemCount
            };

            ordered = ordered is null
                ? (desc ? groups.OrderByDescending(key) : groups.OrderBy(key))
                : (desc ? ordered.ThenByDescending(key) : ordered.ThenBy(key));
        }

        return ordered!.ThenBy(g => g.Dto.RuleCode, StringComparer.Ordinal);
    }

    public async Task<FixGroupDetailDto> GetGroupAsync(Guid organizationId, string ruleCode, Guid? websiteId, int page, int pageSize,
        CancellationToken ct = default)
    {
        // GAP-05: an old (superseded) code opens its owner's group; superseded codes are no longer in the current set.
        ruleCode = SeoRuleOwnership.OwnerOf(ruleCode);
        var meta = MetaFor(ruleCode) ?? throw new NotFoundException($"FIX_GROUP_NOT_FOUND: no fix group for rule {ruleCode}.");
        var paging = new PageRequest { Page = page, PageSize = pageSize };

        var (rows, total) = await _center.ListGroupProblemsAsync(organizationId, ruleCode, websiteId, paging, ct);
        if (total == 0) throw new NotFoundException($"FIX_GROUP_NOT_FOUND: there are no current problems for rule {ruleCode}.");

        var ruleSet = await _rules.GetAsync(ct);
        var problems = rows.Select(r => new FixGroupProblemDto(r.FindingId, r.Source, r.WebsiteId, r.WebsiteName, r.Url,
            ((ProblemSeverity)r.Severity).ToString(), r.ChangeStatus ?? "Unclassified", r.Occurrences, r.MarkedForReview)).ToList();

        return new FixGroupDetailDto(ruleCode, FixRuleTitles.Title(ruleCode, ruleSet), FixRuleTitles.Category(rows[0].Source),
            meta.Template.TemplateKey, meta.Template.Version, meta.Template.FixType, meta.Band, meta.Review, meta.Content.Impact,
            meta.Content.Steps, GenericExamples(meta.Template, ruleCode), meta.Content.References,
            new PagedResult<FixGroupProblemDto>(problems, paging.Page, paging.PageSize, total));
    }

    /// <summary>Rule-level examples with no customer evidence: only templates that can build them from a sample page do.</summary>
    private static IReadOnlyList<CodeExampleDto> GenericExamples(IFixTemplate template, string ruleCode)
    {
        try
        {
            var sample = new FixContext(ruleCode, ProblemSource.Seo, Guid.Empty, string.Empty, "https://example.com/page", "Example",
                "https://example.com", string.Empty, null, "Automated", null, true, false, 0, Array.Empty<FixElement>(), null);
            return template.Generate(sample).Examples;
        }
        catch (Exception)
        {
            return Array.Empty<CodeExampleDto>();
        }
    }

    // ---------------- copy events ----------------

    public async Task RecordCopyAsync(Guid organizationId, Guid userId, ProblemSource source, Guid findingId, Guid recommendationId,
        string codeExampleId, CancellationToken ct = default)
    {
        var finding = await _problems.GetDetailAsync(organizationId, source, findingId, ct)
            ?? throw new NotFoundException("Problem", findingId);

        // The recommendation must belong to this problem's identity (same website and fingerprint).
        var recommendation = await _fixes.GetByIdAsync(organizationId, recommendationId, ct);
        if (recommendation is null || recommendation.WebsiteId != finding.WebsiteId || recommendation.Fingerprint != finding.Fingerprint)
            throw new NotFoundException("FixRecommendation", recommendationId);

        var examples = JsonSerializer.Deserialize<List<CodeExampleDto>>(recommendation.CodeExamples ?? "[]", Json) ?? new List<CodeExampleDto>();
        var example = examples.FirstOrDefault(e => e.Id == codeExampleId)
            ?? throw new ValidationException(new Dictionary<string, string[]> { ["codeExampleId"] = new[] { "Unknown code example." } });

        var minute = _clock.UtcNow.UtcDateTime.ToString("yyyyMMddHHmm");
        var added = await _center.AddAuditEventAsync(new NewFixAuditEvent(organizationId, finding.WebsiteId, finding.Fingerprint, finding.Id,
            recommendation.Id, "CodeCopied", userId,
            Serialize(new { recommendationId = recommendation.Id, codeExampleId, language = example.Language, hasPlaceholders = example.Placeholders.Count > 0 }),
            null, $"copy:{userId}:{recommendation.Id}:{codeExampleId}:{minute}"), ct);

        if (added) FixMetrics.RecordCopied(recommendation.TemplateKey, recommendation.ConfidenceBand ?? "Unknown");
    }

    // ---------------- review marks ----------------

    public async Task<ReviewMarkResult> UpsertReviewMarkAsync(Guid organizationId, Guid userId, ProblemSource source, Guid findingId,
        string? note, Guid? assigneeUserId, string? ifMatch, CancellationToken ct = default)
    {
        var finding = await _problems.GetDetailAsync(organizationId, source, findingId, ct)
            ?? throw new NotFoundException("Problem", findingId);

        if (note is { Length: > MaxNoteLength })
            throw new ValidationException(new Dictionary<string, string[]> { ["note"] = new[] { $"The note can be at most {MaxNoteLength} characters." } });

        if (assigneeUserId is { } assignee && await _organizations.GetMemberRoleAsync(organizationId, assignee, ct) is null)
            throw new ValidationException(new Dictionary<string, string[]>
            {
                ["assigneeUserId"] = new[] { "FIX.ASSIGNEE_NOT_MEMBER: the assignee must be a member of this organization." }
            });

        var role = await _organizations.GetMemberRoleAsync(organizationId, userId, ct);
        var existing = await _center.GetActiveMarkAsync(organizationId, finding.WebsiteId, finding.Fingerprint, ct);

        if (existing is null)
        {
            var created = await _center.AddMarkAsync(organizationId, finding.WebsiteId, finding.Fingerprint, finding.RuleCode,
                NormalizeNote(note), assigneeUserId, userId, ct);
            await AuditAsync(organizationId, finding, "MarkedForReview", userId,
                new { markId = created.Id, assigneeUserId = created.AssigneeUserId, noteLength = created.Note?.Length ?? 0 }, ct);
            FixMetrics.RecordReviewMarked();
            return new ReviewMarkResult(ReviewMarkMapper.ToDto(created, userId, role), Created: true);
        }

        // null means "leave as is" on an existing mark, so a bare repeat of the request is idempotent.
        var newNote = note is null ? existing.Note : NormalizeNote(note);
        var newAssignee = assigneeUserId ?? existing.AssigneeUserId;
        var noteChanged = note is not null && newNote != existing.Note;
        var assigneeChanged = newAssignee != existing.AssigneeUserId;
        if (!noteChanged && !assigneeChanged) return new ReviewMarkResult(ReviewMarkMapper.ToDto(existing, userId, role), Created: false);

        var version = ParseIfMatch(ifMatch) ?? throw new PreconditionRequiredException("PRECONDITION_REQUIRED: send the current ETag in If-Match to update a review mark.");
        if (!version.SequenceEqual(existing.RowVersion)) throw new PreconditionFailedException("PRECONDITION_FAILED: the review mark was changed by someone else. Reload it and try again.");

        if (await _center.UpdateMarkAsync(organizationId, existing.Id, version, newNote, newAssignee, ct) == 0)
            throw new PreconditionFailedException("PRECONDITION_FAILED: the review mark was changed by someone else. Reload it and try again.");

        var updated = (await _center.GetMarkByIdAsync(organizationId, existing.Id, ct))!;
        var changed = new List<string>();
        if (noteChanged) changed.Add("note");
        if (assigneeChanged) changed.Add("assignee");
        await AuditAsync(organizationId, finding, "ReviewUpdated", userId,
            new { markId = updated.Id, changed, noteLength = updated.Note?.Length ?? 0 }, ct);
        return new ReviewMarkResult(ReviewMarkMapper.ToDto(updated, userId, role), Created: false);
    }

    public async Task ClearReviewMarkAsync(Guid organizationId, Guid userId, ProblemSource source, Guid findingId, string? ifMatch,
        CancellationToken ct = default)
    {
        var finding = await _problems.GetDetailAsync(organizationId, source, findingId, ct)
            ?? throw new NotFoundException("Problem", findingId);
        var mark = await _center.GetActiveMarkAsync(organizationId, finding.WebsiteId, finding.Fingerprint, ct)
            ?? throw new NotFoundException("REVIEW_MARK_NOT_FOUND: there is no active review mark for this problem.");

        var role = await _organizations.GetMemberRoleAsync(organizationId, userId, ct);
        if (!ReviewMarkMapper.CanClear(mark, userId, role))
            throw new ForbiddenException("FIX.REVIEW_CLEAR_NOT_ALLOWED: only the person who marked it, the assignee, an Admin or an Owner can clear this review mark.");

        var version = ParseIfMatch(ifMatch) ?? throw new PreconditionRequiredException("PRECONDITION_REQUIRED: send the current ETag in If-Match to clear a review mark.");
        if (!version.SequenceEqual(mark.RowVersion) || await _center.ClearMarkAsync(organizationId, mark.Id, version, userId, ct) == 0)
            throw new PreconditionFailedException("PRECONDITION_FAILED: the review mark was changed by someone else. Reload it and try again.");

        await AuditAsync(organizationId, finding, "ReviewCleared", userId,
            new { markId = mark.Id, durationMarkedHours = Math.Round((_clock.UtcNow - mark.MarkedAt).TotalHours, 1) }, ct);
        FixMetrics.RecordReviewCleared();
    }

    public async Task<PagedResult<ReviewMarkListItemDto>> ListReviewMarksAsync(Guid organizationId, Guid userId, Guid? websiteId,
        string? assignee, string? state, int page, int pageSize, CancellationToken ct = default)
    {
        Guid? assigneeId = null;
        if (!string.IsNullOrWhiteSpace(assignee))
        {
            if (assignee.Equals("me", StringComparison.OrdinalIgnoreCase)) assigneeId = userId;
            else if (Guid.TryParse(assignee, out var parsed)) assigneeId = parsed;
            else throw new ValidationException(new Dictionary<string, string[]> { ["assignee"] = new[] { "assignee must be 'me' or a user id." } });
        }

        if (state is not null && !MarkStates.Contains(state))
            throw new ValidationException(new Dictionary<string, string[]> { ["state"] = new[] { "state must be MarkedForReview or Cleared." } });

        var paging = new PageRequest { Page = page, PageSize = pageSize };
        var (rows, total) = await _center.ListMarksAsync(organizationId, websiteId, assigneeId, state, paging, ct);
        var ruleSet = await _rules.GetAsync(ct);

        var items = rows.Select(r => new ReviewMarkListItemDto(r.MarkId, r.FindingId, r.Source, r.WebsiteId, r.WebsiteName, r.RuleCode,
            FixRuleTitles.Title(r.RuleCode, ruleSet), r.Url, ((ProblemSeverity)r.Severity).ToString(), r.State,
            r.Note is { Length: > 120 } ? r.Note[..120] + "…" : r.Note,
            new UserRefDto(r.MarkedByUserId, r.MarkedByName ?? "Unknown user"),
            r.AssigneeUserId is { } a ? new UserRefDto(a, r.AssigneeName ?? "Unknown user") : null, r.MarkedAt)).ToList();

        return new PagedResult<ReviewMarkListItemDto>(items, paging.Page, paging.PageSize, total);
    }

    // ---------------- activity ----------------

    public async Task<PagedResult<FixActivityDto>> GetActivityAsync(Guid organizationId, ProblemSource source, Guid findingId, int page,
        int pageSize, CancellationToken ct = default)
    {
        var finding = await _problems.GetDetailAsync(organizationId, source, findingId, ct)
            ?? throw new NotFoundException("Problem", findingId);

        var paging = new PageRequest { Page = page, PageSize = pageSize };
        var (rows, total) = await _center.ListAuditEventsAsync(organizationId, finding.WebsiteId, finding.Fingerprint, paging, ct);
        var members = (await _organizations.GetMembersAsync(organizationId, ct))
            .ToDictionary(m => m.UserId, m => m.DisplayName ?? m.Email);

        var items = rows.Select(r => new FixActivityDto(r.Id, r.Action,
            r.ActorUserId is { } actor ? new UserRefDto(actor, r.ActorName ?? "Unknown user") : null, r.OccurredAt, ActivityText(r, members))).ToList();
        return new PagedResult<FixActivityDto>(items, paging.Page, paging.PageSize, total);
    }

    /// <summary>Server-generated wording from the action and its identifier-only details; never note text or code.</summary>
    private static string ActivityText(FixAuditEventRow row, IReadOnlyDictionary<Guid, string> members)
    {
        JsonElement details = default;
        var hasDetails = false;
        try
        {
            if (!string.IsNullOrWhiteSpace(row.Details))
            {
                details = JsonDocument.Parse(row.Details).RootElement;
                hasDetails = true;
            }
        }
        catch (JsonException)
        {
            // Unreadable details just mean generic wording.
        }

        string? Text(string name) => hasDetails && details.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;

        return row.Action switch
        {
            "Generated" => $"Suggested fix created (confidence {Text("band") ?? "unknown"}, review {(Text("reviewRequirement") ?? "unknown").ToLowerInvariant()})",
            "CodeCopied" => "Copied code for " + (Text("codeExampleId") is { } id && id.StartsWith("el-", StringComparison.Ordinal) ? $"element {id[3..]}" : "an example"),
            "MarkedForReview" => Text("assigneeUserId") is { } a && Guid.TryParse(a, out var assignee) && members.TryGetValue(assignee, out var name)
                ? $"Marked for review and assigned to {name}"
                : "Marked for review",
            "ReviewUpdated" => "Review details updated",
            "ReviewCleared" => "Review cleared",
            "GenerationRejected" => "The suggested fix didn't pass a safety check, so guidance is shown instead",
            "VerificationRequested" => "Verification requested",
            "VerificationPassed" => "Verification passed: the problem was not found on the live page",
            "VerificationFailed" => "Verification failed: the problem is still on the live page",
            "VerificationInconclusive" => "Verification was inconclusive",
            "ProblemResolved" => "Marked as verified fixed",
            "ProblemReopened" => "Reopened",
            "ResolutionAttemptRejected" => "Marking as resolved was refused: a passed verification is required",
            _ => row.Action
        };
    }

    // ---------------- helpers ----------------

    private Task AuditAsync(Guid organizationId, ProblemDetailRow finding, string action, Guid userId, object details, CancellationToken ct) =>
        _center.AddAuditEventAsync(new NewFixAuditEvent(organizationId, finding.WebsiteId, finding.Fingerprint, finding.Id, null, action, userId,
            Serialize(details), null, null), ct);

    private static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Json);

    private static string? NormalizeNote(string? note) => string.IsNullOrWhiteSpace(note) ? null : note.Trim();

    private static string FirstSentence(string text)
    {
        var end = text.IndexOf(". ", StringComparison.Ordinal);
        return end > 0 ? text[..(end + 1)] : text;
    }

    private static byte[]? ParseIfMatch(string? ifMatch)
    {
        if (string.IsNullOrWhiteSpace(ifMatch)) return null;

        var value = ifMatch.Trim();
        if (value.StartsWith("W/", StringComparison.Ordinal)) value = value[2..];
        value = value.Trim('"');

        try
        {
            var bytes = Convert.FromBase64String(value);
            if (bytes.Length == 8) return bytes;
        }
        catch (FormatException)
        {
            // falls through to the validation error below
        }

        throw new ValidationException(new Dictionary<string, string[]> { ["If-Match"] = new[] { "If-Match must carry the ETag of the review mark." } });
    }

    /// <summary>Parses a comma-separated filter against an allowed set (case-insensitive), or throws a 422.</summary>
    private static List<string> Csv(string? csv, string field, IReadOnlyCollection<string> allowed, bool allowDescending = false)
    {
        var result = new List<string>();
        foreach (var raw in (csv ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var name = allowDescending ? raw.TrimStart('-') : raw;
            var match = allowed.FirstOrDefault(a => a.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (match is null)
                throw new ValidationException(new Dictionary<string, string[]> { [field] = new[] { $"{field} must be one of: {string.Join(", ", allowed)}." } });

            result.Add(allowDescending && raw.StartsWith('-') ? "-" + match : match);
        }

        return result;
    }
}
