using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Application.Models.Websites;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo.Recommendations;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>
/// BE-ON-011: page recommendations (rule generation, CRUD, workflow, evidence, versions, bulk). Every call first proves the website (and recommendation,
/// findings, assignee) belong to the organization (404/422 otherwise). Every change to a record is written together with its version and audit row in one
/// transaction; versions are append-only. Approval only changes the state: nothing on the live website is published or modified.
/// </summary>
public sealed class RecommendationService : IRecommendationService
{
    private const int MaxBulkItems = 100;
    private const int MaxIdempotencyKeyLength = 100;

    /// <summary>GAP-31: an unfinished claim older than this belongs to a crashed request and may be taken over by a retry.</summary>
    private static readonly TimeSpan StaleClaimAfter = TimeSpan.FromMinutes(5);

    private readonly IRecommendationRepository _repo;
    private readonly IRecommendationSettingsRepository _settings;
    private readonly IAiUsageRepository _aiUsage;
    private readonly IRecommendationRequestRepository _requests;
    private readonly IWebsiteRepository _websites;
    private readonly ICrawlRunRepository _runs;
    private readonly IOrganizationRepository _orgs;
    private readonly IFixCenterService _fixCenter;
    private readonly IClock _clock;
    private readonly ILogger<RecommendationService> _logger;

    public RecommendationService(IRecommendationRepository repo, IRecommendationSettingsRepository settings, IAiUsageRepository aiUsage, IRecommendationRequestRepository requests,
        IWebsiteRepository websites, ICrawlRunRepository runs, IOrganizationRepository orgs, IFixCenterService fixCenter, IClock clock, ILogger<RecommendationService> logger)
    {
        _repo = repo;
        _settings = settings;
        _aiUsage = aiUsage;
        _requests = requests;
        _websites = websites;
        _runs = runs;
        _orgs = orgs;
        _fixCenter = fixCenter;
        _clock = clock;
        _logger = logger;
    }

    // ---- BE-ON-011.1 rule-based generation ----

    public Task<GenerateRuleRecommendationsResultDto> GenerateRulesAsync(Guid organizationId, Guid userId, Guid websiteId, Guid auditId, string? idempotencyKey = null,
        CancellationToken ct = default) =>
        RunIdempotentAsync(organizationId, userId, websiteId, "GenerateRules", idempotencyKey, $"{auditId:N}",
            () => GenerateRulesCoreAsync(organizationId, userId, websiteId, auditId, ct), _ => null, ct);

    private async Task<GenerateRuleRecommendationsResultDto> GenerateRulesCoreAsync(Guid organizationId, Guid userId, Guid websiteId, Guid auditId, CancellationToken ct)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var job = await EnsureAuditAsync(organizationId, websiteId, auditId, ct);
        if ((CrawlJobStatus)job.Status != CrawlJobStatus.Completed)
            throw new ConflictException("Recommendations can only be generated for a completed audit.");

        var settings = await _settings.GetAsync(organizationId, ct);
        if (settings is { RuleBasedEnabled: false })
            throw new ConflictException("Rule-based recommendations are disabled in the recommendation settings.");
        var defaultStatus = settings is null ? RecommendationStatus.Pending : ParseEnum<RecommendationStatus>(settings.DefaultStatus, "defaultStatus");

        var inputs = await _repo.ListRuleInputsAsync(organizationId, websiteId, auditId, ct);
        // GAP-31: pages of this audit sharing each rule (feeds expectedImpact); computed from the inputs already loaded, no extra query.
        var pagesPerRule = inputs.GroupBy(i => i.RuleCode, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Select(i => i.CrawlPageId).Distinct().Count(), StringComparer.Ordinal);
        var unmapped = 0;
        var mapped = new List<(RuleInputRow Input, RecommendationType Type)>();
        foreach (var input in inputs)
        {
            var type = RecommendationRuleMapper.TypeFor(input.RuleCode);
            if (type is null) unmapped++;
            else mapped.Add((input, type.Value));
        }

        var now = _clock.UtcNow;
        int created = 0, existing = 0;
        foreach (var group in mapped.GroupBy(m => (m.Input.CrawlPageId, m.Type)))
        {
            var items = group.Select(g => g.Input).OrderByDescending(i => i.Severity).ThenBy(i => i.RuleCode, StringComparer.Ordinal).ToList();
            var top = items[0];
            var (title, description, action) = RecommendationRuleMapper.Describe(group.Key.Type, top.Description);
            var row = new RecommendationRow
            {
                Id = Guid.NewGuid(), OrganizationId = organizationId, WebsiteId = websiteId, CrawlJobId = auditId, CrawlPageId = top.CrawlPageId,
                PageUrl = top.PageUrl, RecommendationType = group.Key.Type.ToString(), RuleCode = top.RuleCode,
                Priority = RecommendationRuleMapper.PriorityFor(top.Severity).ToString(), Status = defaultStatus.ToString(), Source = RecommendationSource.Rule.ToString(),
                Title = title, Description = description, SuggestedAction = action, TagsJson = "[]",
                FindingIdsJson = RecommendationJson.Serialize(items.Select(i => i.FindingId).Distinct().ToList()),
                EvidenceJson = EvidenceJson(top.PageUrl, auditId, top.PageTitle, top.MetaDescription,
                    items.Select(i => (i.FindingId, i.RuleCode, i.Severity, i.Description, i.Evidence)), pagesPerRule[top.RuleCode]),
                Fingerprint = RecommendationRuleMapper.Fingerprint(websiteId, auditId, top.PageUrl, group.Key.Type),
                CurrentVersion = 1, CreatedBy = userId, UpdatedBy = userId, CreatedAt = now, UpdatedAt = now
            };
            var version = NewVersion(null, row, 1, $"Generated by rule {top.RuleCode}", RecommendationChangeSource.Rule, userId, now, null, "Generated", top.RuleCode);
            if (await _repo.InsertRuleAsync(row, version, ct)) created++;
            else existing++;
        }

        _logger.LogInformation("Rule recommendations for audit {AuditId}: {Created} created, {Existing} existing, {Unmapped} unmapped findings", auditId, created, existing, unmapped);
        return new GenerateRuleRecommendationsResultDto(websiteId, auditId, created, existing, unmapped);
    }

    // ---- BE-ON-011.2 management ----

    public async Task<RecommendationOverviewDto> GetOverviewAsync(Guid organizationId, Guid websiteId, Guid? auditId, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        if (auditId.HasValue) await EnsureAuditAsync(organizationId, websiteId, auditId.Value, ct);

        var counts = await _repo.GetCountsAsync(organizationId, websiteId, auditId, ct);
        var byType = Merge(await _repo.GetCountsByAsync(organizationId, websiteId, auditId, "recommendation_type", ct), RecommendationContract.NormalizeType)
            .Select(c => new RecDistributionItemDto(c.Key, RecommendationContract.TypeLabel(c.Key), c.Count)).ToList();
        var byPriority = Merge(await _repo.GetCountsByAsync(organizationId, websiteId, auditId, "priority", ct), k => k)
            .Select(c => new RecDistributionItemDto(c.Key, c.Key, c.Count)).ToList();
        var settings = await _settings.GetAsync(organizationId, ct);

        return new RecommendationOverviewDto(counts.Total, counts.Approved, counts.InReview, counts.Pending, counts.Dismissed, counts.Completed, byType, byPriority,
            BuildInsights(counts, byType, byPriority), null, true, settings?.RuleBasedEnabled ?? true);
    }

    public async Task<PagedResult<RecommendationListItemDto>> ListAsync(Guid organizationId, RecommendationFilter filter, int page, int pageSize, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, filter.WebsiteId, ct);
        var canonical = Canonical(filter);
        var request = new PageRequest { Page = page, PageSize = pageSize };
        var (rows, total) = await _repo.ListAsync(organizationId, canonical, request.Offset, request.PageSize, ct);
        return new PagedResult<RecommendationListItemDto>(rows.Select(ToListItem).ToList(), request.Page, request.PageSize, total);
    }

    public async Task<IReadOnlyList<RecommendationListItemDto>> ExportAsync(Guid organizationId, RecommendationFilter filter, int maxRows, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, filter.WebsiteId, ct);
        var canonical = Canonical(filter);
        var all = new List<RecommendationListItemDto>();
        for (var offset = 0; offset < maxRows; offset += 200)
        {
            var (rows, _) = await _repo.ListAsync(organizationId, canonical, offset, 200, ct);
            all.AddRange(rows.Select(ToListItem));
            if (rows.Count < 200) break;
        }
        return all.Take(maxRows).ToList();
    }

    public async Task<RecommendationDetailDto> GetAsync(Guid organizationId, Guid websiteId, Guid id, CancellationToken ct = default) =>
        ToDetail(await LoadAsync(organizationId, websiteId, id, ct));

    public Task<RecommendationDetailDto> CreateAsync(Guid organizationId, Guid userId, CreateRecommendationInput input, string? idempotencyKey = null, CancellationToken ct = default) =>
        RunIdempotentAsync(organizationId, userId, input.WebsiteId, "Create", idempotencyKey,
            RecommendationJson.Serialize(input with
            {
                PageUrl = input.PageUrl.Trim(),
                Tags = input.Tags?.OrderBy(t => t, StringComparer.Ordinal).ToList(),
                FindingIds = input.FindingIds?.Distinct().OrderBy(g => g).ToList()
            }),
            () => CreateCoreAsync(organizationId, userId, input, ct), r => r.Id, ct);

    private async Task<RecommendationDetailDto> CreateCoreAsync(Guid organizationId, Guid userId, CreateRecommendationInput input, CancellationToken ct)
    {
        var site = await EnsureWebsiteAsync(organizationId, input.WebsiteId, ct);
        var type = ParseEnum<RecommendationType>(input.Type, "type");
        var priority = ParseEnum<RecommendationPriority>(input.Priority, "priority");
        var page = await ResolvePageAsync(organizationId, site, input.PageUrl, input.AuditId, ct);
        var pageUrl = input.PageUrl.Trim();

        var settings = await _settings.GetAsync(organizationId, ct);
        var status = string.IsNullOrWhiteSpace(input.Status)
            ? (settings is null ? RecommendationStatus.Pending : ParseEnum<RecommendationStatus>(settings.DefaultStatus, "defaultStatus"))
            : ParseEnum<RecommendationStatus>(input.Status, "status");
        if (status is not (RecommendationStatus.Pending or RecommendationStatus.InReview))
            throw Invalid("status", "A new recommendation must start as Pending or InReview; use the approve, dismiss or complete actions afterwards.");

        var findingIds = input.FindingIds?.Distinct().ToList() ?? new List<Guid>();
        var findings = await LoadLinkedFindingsAsync(organizationId, site.Id, findingIds, pageUrl, ct);
        await EnsureAssigneeAsync(organizationId, input.AssigneeId, ct);

        var now = _clock.UtcNow;
        var ai = ToStored(input.AiSuggestion, now);
        var source = ai is null ? RecommendationSource.Manual : (findings.Count > 0 ? RecommendationSource.RuleAndAi : RecommendationSource.Ai);
        var row = new RecommendationRow
        {
            Id = Guid.NewGuid(), OrganizationId = organizationId, WebsiteId = site.Id, CrawlJobId = page?.CrawlJobId ?? input.AuditId, CrawlPageId = page?.CrawlPageId,
            PageUrl = page?.Url ?? pageUrl, RecommendationType = type.ToString(), RuleCode = findings.OrderByDescending(f => f.Severity).FirstOrDefault()?.RuleCode,
            Priority = priority.ToString(), Status = status.ToString(), Source = source.ToString(), Title = input.Title.Trim(), Details = Trim(input.Notes),
            TagsJson = RecommendationJson.Serialize(CleanTags(input.Tags)), FindingIdsJson = RecommendationJson.Serialize(findingIds),
            EvidenceJson = EvidenceJson(page?.Url ?? pageUrl, page?.CrawlJobId ?? input.AuditId, page?.PageTitle, page?.MetaDescription,
                findings.Select(f => (f.Id, f.RuleCode, f.Severity, f.Description, f.Evidence))),
            AiSuggestionJson = ai is null ? null : RecommendationJson.Serialize(ai),
            AssignedUserId = input.AssigneeId, CurrentVersion = 1, CreatedBy = userId, UpdatedBy = userId, CreatedAt = now, UpdatedAt = now
        };
        await _repo.InsertAsync(row, NewVersion(null, row, 1, ai is null ? "Created" : "Created with a saved AI suggestion", ai is null ? RecommendationChangeSource.Manual : RecommendationChangeSource.Ai,
            userId, now, null, "Created", null), ct);
        _logger.LogInformation("Recommendation {RecommendationId} created for website {WebsiteId}", row.Id, row.WebsiteId);

        if (input.CreateFixTask) await TryCreateFixTaskAsync(organizationId, userId, row, ct);
        return ToDetail(row);
    }

    public async Task<RecommendationDetailDto> UpdateAsync(Guid organizationId, Guid userId, Guid websiteId, Guid id, UpdateRecommendationInput input, CancellationToken ct = default)
    {
        var current = await LoadAsync(organizationId, websiteId, id, ct);
        await EnsureAssigneeAsync(organizationId, input.AssigneeId, ct);

        var next = current.Clone();
        if (!string.IsNullOrWhiteSpace(input.Type)) next.RecommendationType = ParseEnum<RecommendationType>(input.Type, "type").ToString();
        if (!string.IsNullOrWhiteSpace(input.Priority)) next.Priority = ParseEnum<RecommendationPriority>(input.Priority, "priority").ToString();
        next.Title = input.Title.Trim();
        next.Details = Trim(input.Notes);
        next.TagsJson = RecommendationJson.Serialize(CleanTags(input.Tags));
        next.AssignedUserId = input.AssigneeId;

        if (input.FindingIds is not null)
        {
            var ids = input.FindingIds.Distinct().ToList();
            await LoadLinkedFindingsAsync(organizationId, websiteId, ids, current.PageUrl, ct);
            next.FindingIdsJson = RecommendationJson.Serialize(ids);
        }

        var ai = ToStored(input.AiSuggestion, _clock.UtcNow);
        if (ai is not null)
        {
            next.AiSuggestionJson = RecommendationJson.Serialize(ai);
            var hasFindings = RecommendationJson.Guids(next.FindingIdsJson).Count > 0 || current.Source is "Rule" or "RuleAi" or "RuleAndAi";
            if (current.Source is "Manual") next.Source = hasFindings ? nameof(RecommendationSource.RuleAndAi) : nameof(RecommendationSource.Ai);
            else if (current.Source is "Rule") next.Source = nameof(RecommendationSource.RuleAndAi);
        }

        RecommendationStatus? target = null;
        if (!string.IsNullOrWhiteSpace(input.Status))
        {
            var requested = ParseEnum<RecommendationStatus>(input.Status, "status");
            if (requested.ToString() != current.Status)
            {
                var from = ParseEnum<RecommendationStatus>(current.Status, "status");
                if (!RecommendationTransitions.IsAllowed(from, requested)) throw new ConflictException($"A recommendation cannot move from {from} to {requested}.");
                target = requested;
                next.Status = requested.ToString();
            }
        }

        var contentChanged = RecommendationJson.Serialize(RecommendationJson.ToContent(next)) != RecommendationJson.Serialize(RecommendationJson.ToContent(current))
                             || next.AssignedUserId != current.AssignedUserId || next.FindingIdsJson != current.FindingIdsJson || next.Source != current.Source;
        if (!contentChanged && target is null)
        {
            if (input.CreateFixTask) await TryCreateFixTaskAsync(organizationId, userId, current, ct);
            return ToDetail(current);
        }
        if (contentChanged) EnsureEditable(current);

        var summary = (contentChanged, target) switch
        {
            (true, { } t) => $"Edited; status changed from {current.Status} to {t}",
            (true, null) => ai is not null ? "Saved AI suggestion" : "Edited",
            (false, { } t) => $"Status changed from {current.Status} to {t}",
            _ => "Edited"
        };
        var audit = contentChanged ? (ai is not null ? "AiSaved" : "Updated") : AuditFor(target!.Value);
        var saved = await SaveAsync(current, next, userId, summary, ai is not null ? RecommendationChangeSource.Ai : RecommendationChangeSource.Manual, null, audit, ct);
        if (input.CreateFixTask) await TryCreateFixTaskAsync(organizationId, userId, next, ct);
        return ToDetail(saved);
    }

    public async Task DeleteAsync(Guid organizationId, Guid userId, Guid websiteId, Guid id, CancellationToken ct = default)
    {
        var current = await LoadAsync(organizationId, websiteId, id, ct);
        if (current.Status is not ("Pending" or "Dismissed"))
            throw new ConflictException("Only a Pending or Dismissed recommendation can be deleted. Dismiss it first.");
        if (!await _repo.SoftDeleteAsync(organizationId, id, userId, _clock.UtcNow, ct)) throw new NotFoundException("Recommendation", id);
        _logger.LogInformation("Recommendation {RecommendationId} deleted (history retained)", id);
    }

    public async Task<RecommendationDetailDto> TransitionAsync(Guid organizationId, Guid userId, Guid websiteId, Guid id, RecommendationStatus target, bool createFixTask,
        CancellationToken ct = default)
    {
        var current = await LoadAsync(organizationId, websiteId, id, ct);
        var from = ParseEnum<RecommendationStatus>(current.Status, "status");
        if (!RecommendationTransitions.IsAllowed(from, target)) throw new ConflictException($"A recommendation cannot move from {from} to {target}.");

        var next = current.Clone();
        next.Status = target.ToString();
        var saved = await SaveAsync(current, next, userId, $"Status changed from {from} to {target}", RecommendationChangeSource.Manual, null, AuditFor(target), ct);
        if (createFixTask) await TryCreateFixTaskAsync(organizationId, userId, next, ct);
        return ToDetail(saved);
    }

    public async Task<RecommendationCopyDto> CopyAsync(Guid organizationId, Guid websiteId, Guid id, CancellationToken ct = default)
    {
        var row = await LoadAsync(organizationId, websiteId, id, ct);
        var ai = RecommendationJson.Stored(row.AiSuggestionJson);
        var parts = new[] { row.Title, row.Description, row.SuggestedAction, ai?.Title, ai?.MetaDescription, ai?.Content, row.Details }.Where(p => !string.IsNullOrWhiteSpace(p));
        return new RecommendationCopyDto(row.Id, string.Join("\n\n", parts));
    }

    // ---- BE-ON-011.8 bulk ----

    public Task<BulkRecommendationResultDto> BulkAsync(Guid organizationId, Guid userId, BulkRecommendationInput input, string? idempotencyKey = null, CancellationToken ct = default) =>
        RunIdempotentAsync(organizationId, userId, input.WebsiteId, "Bulk", idempotencyKey,
            $"{(input.Action ?? string.Empty).Trim().ToLowerInvariant()}|{string.Join(",", input.Ids.Distinct().OrderBy(g => g))}|{input.Priority}|{input.Status}",
            () => BulkCoreAsync(organizationId, userId, input, ct), _ => null, ct);

    private async Task<BulkRecommendationResultDto> BulkCoreAsync(Guid organizationId, Guid userId, BulkRecommendationInput input, CancellationToken ct)
    {
        await EnsureWebsiteAsync(organizationId, input.WebsiteId, ct);
        var ids = input.Ids.Distinct().ToList();
        if (ids.Count == 0 || ids.Count > MaxBulkItems) throw Invalid("ids", $"Select between 1 and {MaxBulkItems} recommendations.");

        var action = (input.Action ?? string.Empty).Trim().ToLowerInvariant();
        RecommendationPriority? priority = null;
        RecommendationStatus? status = null;
        switch (action)
        {
            case "approve" or "dismiss": break;
            case "changepriority": priority = ParseEnum<RecommendationPriority>(input.Priority ?? string.Empty, "priority"); break;
            case "changestatus":
                status = ParseEnum<RecommendationStatus>(input.Status ?? string.Empty, "status");
                if (!RecommendationTransitions.IsBulkStatusTarget(status.Value)) throw Invalid("status", "Bulk status change supports Pending, InReview and Completed. Use the approve or dismiss action for the others.");
                break;
            default: throw Invalid("action", "Action must be approve, dismiss, changePriority or changeStatus.");
        }

        // Safe per-record processing: each record is its own transaction, so one failure never rolls back or hides the others.
        var results = new List<BulkItemResultDto>(ids.Count);
        foreach (var id in ids)
        {
            try
            {
                var row = await LoadAsync(organizationId, input.WebsiteId, id, ct);
                switch (action)
                {
                    case "approve": await TransitionAsync(organizationId, userId, input.WebsiteId, id, RecommendationStatus.Approved, false, ct); break;
                    case "dismiss": await TransitionAsync(organizationId, userId, input.WebsiteId, id, RecommendationStatus.Dismissed, false, ct); break;
                    case "changepriority": await ChangePriorityAsync(row, priority!.Value, userId, ct); break;
                    default: await TransitionAsync(organizationId, userId, input.WebsiteId, id, status!.Value, false, ct); break;
                }
                results.Add(new BulkItemResultDto(id, true, null));
            }
            catch (DomainException ex) when (ex is NotFoundException or ConflictException or ValidationException)
            {
                results.Add(new BulkItemResultDto(id, false, ex.Message));
            }
        }

        var succeeded = results.Count(r => r.Success);
        _logger.LogInformation("Bulk recommendation action {Action}: {Succeeded} succeeded, {Failed} failed", action, succeeded, results.Count - succeeded);
        return new BulkRecommendationResultDto(results.Count, succeeded, results.Count - succeeded, results);
    }

    // ---- BE-ON-011.6 evidence ----

    public async Task<RecEvidenceDto> GetEvidenceAsync(Guid organizationId, Guid websiteId, Guid id, CancellationToken ct = default)
    {
        var row = await LoadAsync(organizationId, websiteId, id, ct);
        var page = row.CrawlPageId.HasValue ? await _repo.GetPageContextAsync(organizationId, row.WebsiteId, row.CrawlPageId.Value, ct) : null;
        var findings = await LoadFindingsAsync(organizationId, row, ct);
        return BuildEvidence(row.PageUrl, page, findings);
    }

    public async Task<RecEvidenceDto> GetPageEvidenceAsync(Guid organizationId, Guid websiteId, string pageUrl, Guid? auditId, CancellationToken ct = default)
    {
        var site = await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var page = await ResolvePageAsync(organizationId, site, pageUrl, auditId, ct);
        var findings = await _repo.ListFindingsByUrlAsync(organizationId, websiteId, page?.Url ?? pageUrl.Trim(), page?.CrawlJobId ?? auditId, ct);
        return BuildEvidence(page?.Url ?? pageUrl.Trim(), page, findings);
    }

    public async Task<IReadOnlyList<RecFindingDto>> GetRelatedIssuesAsync(Guid organizationId, Guid websiteId, Guid id, CancellationToken ct = default)
    {
        var row = await LoadAsync(organizationId, websiteId, id, ct);
        return (await LoadFindingsAsync(organizationId, row, ct)).Select(ToFinding).ToList();
    }

    // ---- BE-ON-011.5 versions ----

    public async Task<IReadOnlyList<RecVersionDto>> ListVersionsAsync(Guid organizationId, Guid websiteId, Guid id, CancellationToken ct = default)
    {
        var row = await LoadAsync(organizationId, websiteId, id, ct);
        var names = await MemberNamesAsync(organizationId, ct);
        return (await _repo.ListVersionsAsync(organizationId, id, ct)).Select(v => ToVersion(v, row, names)).ToList();
    }

    public async Task<RecVersionDto> GetVersionAsync(Guid organizationId, Guid websiteId, Guid id, Guid versionId, CancellationToken ct = default)
    {
        var row = await LoadAsync(organizationId, websiteId, id, ct);
        var version = await _repo.GetVersionAsync(organizationId, id, versionId, ct) ?? throw new NotFoundException("Version", versionId);
        return ToVersion(version, row, await MemberNamesAsync(organizationId, ct));
    }

    public async Task<RecVersionCompareDto> CompareVersionsAsync(Guid organizationId, Guid websiteId, Guid id, Guid fromVersionId, Guid toVersionId, CancellationToken ct = default)
    {
        if (fromVersionId == toVersionId) throw Invalid("versionIds", "Choose two different versions to compare.");
        var row = await LoadAsync(organizationId, websiteId, id, ct);
        var names = await MemberNamesAsync(organizationId, ct);
        var a = await _repo.GetVersionAsync(organizationId, id, fromVersionId, ct) ?? throw new NotFoundException("Version", fromVersionId);
        var b = await _repo.GetVersionAsync(organizationId, id, toVersionId, ct) ?? throw new NotFoundException("Version", toVersionId);
        var from = Snapshot(a);
        var to = Snapshot(b);

        var fields = new List<RecFieldChangeDto>();
        void Diff(string field, string? previous, string? updated) { if (!string.Equals(previous, updated, StringComparison.Ordinal)) fields.Add(new RecFieldChangeDto(field, previous, updated)); }
        Diff("Recommendation", from.Title, to.Title);
        Diff("Details / notes", from.Details, to.Details);
        Diff("Type", from.RecommendationType, to.RecommendationType);
        Diff("Priority", from.Priority, to.Priority);
        Diff("Tags", string.Join(", ", from.Tags), string.Join(", ", to.Tags));
        Diff("AI title", from.AiSuggestion?.Title, to.AiSuggestion?.Title);
        Diff("AI meta description", from.AiSuggestion?.MetaDescription, to.AiSuggestion?.MetaDescription);
        Diff("AI content", from.AiSuggestion?.Content, to.AiSuggestion?.Content);
        Diff("Status", a.Status, b.Status);
        return new RecVersionCompareDto(ToVersion(a, row, names), ToVersion(b, row, names), fields.Count == 0 ? "No differences." : $"{fields.Count} field(s) changed.", fields);
    }

    public Task<RecommendationDetailDto> RestoreVersionAsync(Guid organizationId, Guid userId, Guid websiteId, Guid id, Guid versionId, string? idempotencyKey = null,
        CancellationToken ct = default) =>
        RunIdempotentAsync(organizationId, userId, websiteId, "Restore", idempotencyKey, $"{id:N}|{versionId:N}",
            () => RestoreVersionCoreAsync(organizationId, userId, websiteId, id, versionId, ct), r => r.Id, ct);

    private async Task<RecommendationDetailDto> RestoreVersionCoreAsync(Guid organizationId, Guid userId, Guid websiteId, Guid id, Guid versionId, CancellationToken ct)
    {
        var current = await LoadAsync(organizationId, websiteId, id, ct);
        EnsureEditable(current);
        var version = await _repo.GetVersionAsync(organizationId, id, versionId, ct) ?? throw new NotFoundException("Version", versionId);
        var content = Snapshot(version);

        var next = current.Clone();
        next.Title = content.Title;
        next.Details = content.Details;
        next.RecommendationType = content.RecommendationType;
        next.Priority = content.Priority;
        next.TagsJson = RecommendationJson.Serialize(content.Tags);
        next.AiSuggestionJson = content.AiSuggestion is null ? null : RecommendationJson.Serialize(content.AiSuggestion);
        // The historical version is never touched: restoring appends a new current version carrying the old content.
        return ToDetail(await SaveAsync(current, next, userId, $"Restored from version {version.VersionNumber}", RecommendationChangeSource.Manual, null, "VersionRestored", ct));
    }

    public async Task<IReadOnlyList<RecActivityDto>> ListActivityAsync(Guid organizationId, Guid websiteId, Guid id, CancellationToken ct = default)
    {
        await LoadAsync(organizationId, websiteId, id, ct);
        var names = await MemberNamesAsync(organizationId, ct);
        return (await _repo.ListAuditAsync(organizationId, id, ct))
            .Select(a => new RecActivityDto(a.Id, ActivityKind(a.Action), ActorName(names, a.ActorUserId), a.OccurredAt)).ToList();
    }

    // ---- helpers ----

    /// <summary>
    /// GAP-31: runs <paramref name="work"/> at most once per (organization, operation, key). The key is claimed BEFORE the work (unique index), so two
    /// concurrent requests can never both write. A retry with the same key and payload replays the stored response; the same key with another payload,
    /// or while the first request is still running, is a 409. A failed write releases the claim so a corrected retry can run. No key: runs as before.
    /// </summary>
    private async Task<T> RunIdempotentAsync<T>(Guid organizationId, Guid userId, Guid websiteId, string operation, string? idempotencyKey, string canonicalRequest,
        Func<Task<T>> work, Func<T, Guid?> recommendationIdOf, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey)) return await work();
        var key = idempotencyKey.Trim();
        if (key.Length > MaxIdempotencyKeyLength) throw Invalid("idempotencyKey", $"The idempotency key must be at most {MaxIdempotencyKeyLength} characters.");
        await EnsureWebsiteAsync(organizationId, websiteId, ct); // the claim references the website; another tenant's website is a 404 before anything is written

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{websiteId:N}|{canonicalRequest}"));
        var now = _clock.UtcNow;
        var claimId = Guid.NewGuid();
        var claimed = await _requests.TryClaimAsync(new RecommendationRequestRow
        {
            Id = claimId, OrganizationId = organizationId, WebsiteId = websiteId, Operation = operation, IdempotencyKey = key, RequestHash = hash, CreatedBy = userId, CreatedAt = now
        }, ct);

        if (!claimed)
        {
            var existing = await _requests.FindAsync(organizationId, operation, key, ct) ?? throw new ConflictException("The request is already being processed. Try again shortly.");
            if (!existing.RequestHash.AsSpan().SequenceEqual(hash)) throw new ConflictException("The idempotency key was already used for a different request.");
            if (existing.CompletedAt is not null && existing.ResponseJson is not null)
            {
                _logger.LogInformation("Recommendation {Operation} replayed for an idempotent retry", operation);
                return JsonSerializer.Deserialize<T>(existing.ResponseJson, RecommendationJson.Options)!;
            }
            var staleBefore = now - StaleClaimAfter;
            if (existing.CreatedAt >= staleBefore || !await _requests.TakeOverStaleAsync(organizationId, existing.Id, staleBefore, now, userId, ct))
                throw new ConflictException("The request is already being processed. Try again shortly.");
            claimId = existing.Id;
        }

        T result;
        try
        {
            result = await work();
        }
        catch
        {
            await _requests.ReleaseAsync(organizationId, claimId, CancellationToken.None);
            throw;
        }
        await _requests.CompleteAsync(organizationId, claimId, recommendationIdOf(result), RecommendationJson.Serialize(result), _clock.UtcNow, ct);
        return result;
    }

    private async Task<RecommendationRow> SaveAsync(RecommendationRow current, RecommendationRow next, Guid userId, string summary, RecommendationChangeSource source,
        Guid? aiGenerationId, string auditAction, CancellationToken ct)
    {
        var now = _clock.UtcNow;
        next.CurrentVersion = current.CurrentVersion + 1;
        next.UpdatedBy = userId;
        next.UpdatedAt = now;
        var version = NewVersion(current, next, next.CurrentVersion, summary, source, userId, now, aiGenerationId, auditAction, null);
        if (!await _repo.SaveChangeAsync(next, current.CurrentVersion, version, ct))
            throw new ConflictException("The recommendation was changed by someone else. Reload it and try again.");
        return next;
    }

    private async Task ChangePriorityAsync(RecommendationRow current, RecommendationPriority priority, Guid userId, CancellationToken ct)
    {
        EnsureEditable(current);
        if (current.Priority == priority.ToString()) throw new ConflictException($"The priority is already {priority}.");
        var next = current.Clone();
        next.Priority = priority.ToString();
        await SaveAsync(current, next, userId, $"Priority changed from {current.Priority} to {priority}", RecommendationChangeSource.Manual, null, "PriorityChanged", ct);
    }

    /// <summary>Creates the Fix Center review item for the first linked finding. Advisory only; an existing task or any Fix Center refusal never fails the recommendation action.</summary>
    private async Task TryCreateFixTaskAsync(Guid organizationId, Guid userId, RecommendationRow row, CancellationToken ct)
    {
        var findingId = RecommendationJson.Guids(row.FindingIdsJson).FirstOrDefault();
        if (findingId == Guid.Empty) return;
        try
        {
            await _fixCenter.UpsertReviewMarkAsync(organizationId, userId, ProblemSource.Seo, findingId, $"From recommendation: {row.Title}", row.AssignedUserId, null, ct);
        }
        catch (DomainException ex)
        {
            _logger.LogInformation("Fix task for recommendation {RecommendationId} was not created: {Reason}", row.Id, ex.GetType().Name);
        }
    }

    private static string AuditFor(RecommendationStatus target) => target switch
    {
        RecommendationStatus.Approved => "Approved",
        RecommendationStatus.Dismissed => "Dismissed",
        RecommendationStatus.InReview => "MarkedInReview",
        RecommendationStatus.Completed => "Completed",
        _ => "Reopened"
    };

    private static string ActivityKind(string action) => action switch
    {
        "Created" or "Generated" => "Created",
        "AiSaved" => "AiGenerated",
        "Approved" => "Approved",
        "Dismissed" => "Dismissed",
        "VersionRestored" => "Restored",
        _ => "Updated"
    };

    private static RecommendationVersionWrite NewVersion(RecommendationRow? previous, RecommendationRow next, int number, string summary, RecommendationChangeSource source,
        Guid? userId, DateTimeOffset now, Guid? aiGenerationId, string auditAction, string? auditDetails) =>
        new(Guid.NewGuid(), number, previous is null ? null : RecommendationJson.Serialize(RecommendationJson.ToContent(previous)),
            RecommendationJson.Serialize(RecommendationJson.ToContent(next)), next.Status, summary, source.ToString(), userId, now, aiGenerationId, auditAction, auditDetails ?? summary);

    private async Task<RecommendationRow> LoadAsync(Guid organizationId, Guid websiteId, Guid id, CancellationToken ct)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var row = await _repo.GetAsync(organizationId, id, ct);
        return row is null || row.WebsiteId != websiteId ? throw new NotFoundException("Recommendation", id) : row;
    }

    private async Task<IReadOnlyList<FindingRow>> LoadFindingsAsync(Guid organizationId, RecommendationRow row, CancellationToken ct)
    {
        var ids = RecommendationJson.Guids(row.FindingIdsJson);
        return ids.Count == 0 ? Array.Empty<FindingRow>() : await _repo.GetFindingsAsync(organizationId, row.WebsiteId, ids.ToList(), ct);
    }

    private async Task<List<FindingRow>> LoadLinkedFindingsAsync(Guid organizationId, Guid websiteId, IReadOnlyList<Guid> ids, string pageUrl, CancellationToken ct)
    {
        if (ids.Count == 0) return new List<FindingRow>();
        var found = (await _repo.GetFindingsAsync(organizationId, websiteId, ids.ToList(), ct)).ToList();
        if (found.Count != ids.Count) throw new NotFoundException("SEO finding", ids.Except(found.Select(f => f.Id)).First());
        if (found.Any(f => !string.Equals(f.Url, pageUrl.Trim(), StringComparison.OrdinalIgnoreCase))) throw Invalid("evidenceIds", "Every linked finding must belong to the selected page.");
        return found;
    }

    private async Task<WebsiteRow> EnsureWebsiteAsync(Guid organizationId, Guid websiteId, CancellationToken ct) =>
        await _websites.GetAsync(organizationId, websiteId, ct) ?? throw new NotFoundException("Website", websiteId);

    private async Task<CrawlJobRow> EnsureAuditAsync(Guid organizationId, Guid websiteId, Guid auditId, CancellationToken ct)
    {
        var job = await _runs.GetDetailAsync(organizationId, auditId, ct);
        if (job is null || job.WebsiteId != websiteId) throw new NotFoundException("Audit", auditId);
        return job;
    }

    /// <summary>The page must be on the website's domain; its crawl record is returned when it was crawled (optionally within one audit), otherwise null.</summary>
    private async Task<PageContextRow?> ResolvePageAsync(Guid organizationId, WebsiteRow site, string pageUrl, Guid? auditId, CancellationToken ct)
    {
        if (!RecommendationContract.IsOnSite(site.Url, pageUrl)) throw Invalid("pageUrl", "The page URL must be an http(s) URL on the website's domain.");
        if (auditId.HasValue) await EnsureAuditAsync(organizationId, site.Id, auditId.Value, ct);
        return await _repo.FindPageContextAsync(organizationId, site.Id, pageUrl.Trim(), auditId, ct);
    }

    private async Task EnsureAssigneeAsync(Guid organizationId, Guid? userId, CancellationToken ct)
    {
        if (!userId.HasValue) return;
        var members = await _orgs.GetMembersAsync(organizationId, ct);
        if (members.All(m => m.UserId != userId.Value)) throw Invalid("assigneeId", "The assignee must be a member of the organization.");
    }

    private async Task<Dictionary<Guid, string>> MemberNamesAsync(Guid organizationId, CancellationToken ct) =>
        (await _orgs.GetMembersAsync(organizationId, ct)).GroupBy(m => m.UserId).ToDictionary(g => g.Key, g => string.IsNullOrWhiteSpace(g.First().DisplayName) ? g.First().Email : g.First().DisplayName!);

    private static string? ActorName(Dictionary<Guid, string> names, Guid? userId) => userId.HasValue && names.TryGetValue(userId.Value, out var n) ? n : null;

    private static void EnsureEditable(RecommendationRow row)
    {
        if (row.Status is not ("Pending" or "InReview"))
            throw new ConflictException($"A {row.Status} recommendation cannot be edited. Move it back to Pending or InReview first.");
    }

    private static RecommendationFilter Canonical(RecommendationFilter filter)
    {
        var type = Canon<RecommendationType>(filter.Type, "type");
        var canonical = filter with
        {
            Type = type, Priority = Canon<RecommendationPriority>(filter.Priority, "priority"), Status = Canon<RecommendationStatus>(filter.Status, "status"),
            Source = Canon<RecommendationSource>(filter.Source, "source"),
            Tag = string.IsNullOrWhiteSpace(filter.Tag) ? null : filter.Tag.Trim() // GAP-31
        };
        if (canonical.CreatedFrom > canonical.CreatedTo || canonical.UpdatedFrom > canonical.UpdatedTo)
            throw Invalid("dateRange", "The start of a date range must not be after its end.");
        return canonical;
    }

    private static List<(string Key, long Count)> Merge(IReadOnlyList<CountRow> rows, Func<string, string> normalize) =>
        rows.GroupBy(r => normalize(r.Key)).Select(g => (g.Key, g.Sum(r => r.Count))).OrderByDescending(c => c.Item2).ThenBy(c => c.Key, StringComparer.Ordinal).ToList();

    private static IReadOnlyList<RecInsightDto> BuildInsights(RecommendationCountsRow counts, IReadOnlyList<RecDistributionItemDto> byType, IReadOnlyList<RecDistributionItemDto> byPriority)
    {
        var insights = new List<RecInsightDto>();
        var high = byPriority.FirstOrDefault(p => p.Key == nameof(RecommendationPriority.High))?.Count ?? 0;
        if (high > 0) insights.Add(new RecInsightDto("warning", $"{high} high-priority recommendations can improve page relevance and click-through."));
        if (counts.InReview > 0) insights.Add(new RecInsightDto("info", $"{counts.InReview} recommendations are under review."));
        var top = byType.OrderByDescending(t => t.Count).FirstOrDefault();
        if (top is { Count: > 0 }) insights.Add(new RecInsightDto("info", $"Top opportunity: {top.Label} for {top.Count} pages."));
        return insights;
    }

    /// <summary><paramref name="affectedPageCount"/> (GAP-31): audit pages sharing the top rule; only known at rule generation, null otherwise.</summary>
    private static string EvidenceJson(string pageUrl, Guid? auditId, string? title, string? meta, IEnumerable<(Guid Id, string RuleCode, int Severity, string? Description, string? Evidence)> findings,
        int? affectedPageCount = null) =>
        RecommendationJson.Serialize(new
        {
            pageUrl, crawlJobId = auditId, currentTitle = title, currentMetaDescription = meta, affectedPageCount,
            findings = findings.Select(f => new { id = f.Id, ruleCode = f.RuleCode, severity = ((SeoSeverity)f.Severity).ToString(), description = f.Description, evidence = f.Evidence })
        });

    private static StoredAiSuggestion? ToStored(AiSuggestionInput? input, DateTimeOffset now)
    {
        if (input is null) return null;
        string? Clean(string? v, int max) => string.IsNullOrWhiteSpace(v) ? null : RecommendationContract.SanitizeText(v, max);
        var stored = new StoredAiSuggestion(Clean(input.Title, 300), Clean(input.MetaDescription, 500), Clean(input.Content, 8000), null, now);
        return stored.Title is null && stored.MetaDescription is null && stored.Content is null ? null : stored;
    }

    private static RecommendationListItemDto ToListItem(RecommendationRow r) => new(r.Id, r.PageUrl, r.Title, RecommendationContract.NormalizeType(r.RecommendationType), r.Priority, r.Status,
        RecommendationContract.NormalizeSource(r.Source), r.UpdatedAt, !string.IsNullOrWhiteSpace(r.AiSuggestionJson), Array.Empty<string>());

    private static RecommendationDetailDto ToDetail(RecommendationRow r)
    {
        var findingIds = RecommendationJson.Guids(r.FindingIdsJson);
        var (currentTitle, currentMeta, severity, affectedPages) = EvidenceFacts(r.EvidenceJson);
        var stored = RecommendationJson.Stored(r.AiSuggestionJson);
        var ai = stored is null ? null : new RecAiSuggestionDto(stored.Title, stored.MetaDescription, stored.Content, Array.Empty<RecIdeaDto>(), stored.Explanation, "Ai", stored.GeneratedAt,
            findingIds.Select(f => f.ToString()).ToList());
        return new RecommendationDetailDto(r.Id, r.PageUrl, r.Title, RecommendationContract.NormalizeType(r.RecommendationType), r.Priority, r.Status, RecommendationContract.NormalizeSource(r.Source),
            r.UpdatedAt, stored is not null, Array.Empty<string>(), r.CrawlJobId, r.Description ?? string.Empty, r.SuggestedAction,
            RecommendationRuleMapper.ExpectedImpact(severity, affectedPages), currentTitle, currentMeta, r.CreatedAt, r.Details,
            r.AssignedUserId, RecommendationJson.Tags(r.TagsJson), ai, Array.Empty<string>(), findingIds, findingIds, r.CurrentVersion);
    }

    /// <summary>Current page facts plus (GAP-31) the highest linked finding severity and the audit pages sharing the rule, read from the stored evidence.</summary>
    private static (string? Title, string? Meta, int? Severity, int? AffectedPages) EvidenceFacts(string? evidenceJson)
    {
        if (string.IsNullOrWhiteSpace(evidenceJson)) return (null, null, null, null);
        try
        {
            using var doc = JsonDocument.Parse(evidenceJson);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return (null, null, null, null);
            string? Read(string name) => root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

            int? severity = null;
            if (root.TryGetProperty("findings", out var findings) && findings.ValueKind == JsonValueKind.Array)
            {
                foreach (var f in findings.EnumerateArray())
                {
                    if (f.ValueKind == JsonValueKind.Object && f.TryGetProperty("severity", out var s) && s.ValueKind == JsonValueKind.String
                        && Enum.TryParse<SeoSeverity>(s.GetString(), true, out var parsed) && Enum.IsDefined(parsed))
                        severity = Math.Max(severity ?? int.MinValue, (int)parsed);
                }
            }
            int? pages = root.TryGetProperty("affectedPageCount", out var p) && p.ValueKind == JsonValueKind.Number && p.TryGetInt32(out var n) ? n : null;
            return (Read("currentTitle"), Read("currentMetaDescription"), severity, pages);
        }
        catch (JsonException) { return (null, null, null, null); }
    }

    private static RecFindingDto ToFinding(FindingRow f) => new(f.Id, RecommendationContract.RuleTitle(f.RuleCode), f.RuleCode, ((SeoSeverity)f.Severity).ToString(), ((FindingStatus)f.Status).ToString(),
        f.Url, f.LastSeenAt, f.Description, f.Evidence, null);

    private static RecEvidenceDto BuildEvidence(string pageUrl, PageContextRow? page, IReadOnlyList<FindingRow> findings)
    {
        // Only facts that exist are returned; a missing page or facts row is reported as absent, never invented.
        var facts = new List<RecFactDto>();
        if (page is { HasPageFacts: true } || page?.PageTitle is not null)
        {
            facts.Add(new RecFactDto("Title", page!.PageTitle));
            facts.Add(new RecFactDto("Meta description", page.MetaDescription));
            if (page.WordCount.HasValue) facts.Add(new RecFactDto("Word count", page.WordCount.Value.ToString()));
        }
        return new RecEvidenceDto(pageUrl, page?.CrawledAt, facts, ParseHeadings(page?.HeadingsJson), findings.Select(ToFinding).ToList(), Array.Empty<RecPerformanceMetricDto>());
    }

    private static IReadOnlyList<RecHeadingDto> ParseHeadings(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return Array.Empty<RecHeadingDto>();
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return Array.Empty<RecHeadingDto>();
            var list = new List<RecHeadingDto>();
            foreach (var el in doc.RootElement.EnumerateArray())
            {
                if (el.ValueKind != JsonValueKind.Object) continue;
                if (el.TryGetProperty("level", out var level) && level.TryGetInt32(out var l) && el.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String)
                    list.Add(new RecHeadingDto($"H{l}", text.GetString() ?? string.Empty));
            }
            return list;
        }
        catch (JsonException) { return Array.Empty<RecHeadingDto>(); }
    }

    private static RecommendationContent Snapshot(RecommendationVersionRow v) =>
        RecommendationJson.Content(v.ContentJson) ?? new RecommendationContent(string.Empty, null, null, null, string.Empty, string.Empty, Array.Empty<string>());

    private static RecVersionDto ToVersion(RecommendationVersionRow v, RecommendationRow rec, Dictionary<Guid, string> names)
    {
        var isCurrent = v.VersionNumber == rec.CurrentVersion;
        var title = Snapshot(v).Title;
        return new RecVersionDto(v.Id, v.VersionNumber, v.ChangeSummary, title.Length > 120 ? title[..120] : title, ActorName(names, v.ChangedBy), v.ChangedAt, v.ChangeSource, v.Status, isCurrent,
            !isCurrent && rec.Status is "Pending" or "InReview");
    }

    private static string? Trim(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static List<string> CleanTags(IReadOnlyList<string>? tags) =>
        (tags ?? Array.Empty<string>()).Select(t => t?.Trim() ?? string.Empty).Where(t => t.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    private static string? Canon<T>(string? value, string field) where T : struct, Enum =>
        string.IsNullOrWhiteSpace(value) || value.Equals("All", StringComparison.OrdinalIgnoreCase) ? null : ParseEnum<T>(value, field).ToString();

    private static T ParseEnum<T>(string value, string field) where T : struct, Enum =>
        Enum.TryParse<T>(value, true, out var parsed) && Enum.IsDefined(parsed)
            ? parsed
            : throw Invalid(field, $"{field} must be one of: {string.Join(", ", Enum.GetNames<T>())}.");

    private static ValidationException Invalid(string field, string message) => new(new Dictionary<string, string[]> { [field] = new[] { message } });
}
