using Microsoft.Extensions.Logging;
using SpocOrbit.Platform.Application.Cms;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.Cms;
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
/// BE-ON-015: CMS change application. Flow: preview (reads the live CMS value, stores before/proposed and a SHA-256 change hash) → approve (explicit
/// confirmation; the hash and the live CMS value must still match) → apply (queues only approved changes; plan-limited, idempotent, duplicate-safe)
/// → worker publishes (re-reads the CMS, refuses to overwrite a newer value, marks Applied only when the CMS echoes the approved value).
/// Recommendations are never published automatically and AI/crawled text cannot approve anything. Everything is organization-scoped and audited.
/// </summary>
public sealed class CmsChangeService : ICmsChangeService
{
    private static readonly string[] InProgress = { nameof(CmsChangeStatus.Approved), nameof(CmsChangeStatus.Queued), nameof(CmsChangeStatus.Processing) };

    private readonly ICmsChangeRepository _changes;
    private readonly ICmsConnectionRepository _connections;
    private readonly ICmsAuditRepository _audit;
    private readonly IRecommendationRepository _recommendations;
    private readonly IRecommendationService _recommendationService;
    private readonly IWebsiteRepository _websites;
    private readonly CmsProviderRegistry _providers;
    private readonly ISecretStore _secrets;
    private readonly IEntitlementService _entitlements;
    private readonly CmsOptions _options;
    private readonly IClock _clock;
    private readonly ILogger<CmsChangeService> _logger;

    public CmsChangeService(ICmsChangeRepository changes, ICmsConnectionRepository connections, ICmsAuditRepository audit, IRecommendationRepository recommendations,
        IRecommendationService recommendationService, IWebsiteRepository websites, CmsProviderRegistry providers, ISecretStore secrets, IEntitlementService entitlements,
        CmsOptions options, IClock clock, ILogger<CmsChangeService> logger)
    {
        _changes = changes;
        _connections = connections;
        _audit = audit;
        _recommendations = recommendations;
        _recommendationService = recommendationService;
        _websites = websites;
        _providers = providers;
        _secrets = secrets;
        _entitlements = entitlements;
        _options = options;
        _clock = clock;
        _logger = logger;
    }

    // ---------------- shared helpers ----------------

    private static ValidationException Invalid(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = new[] { message } });

    private async Task EnsureEnabledAsync(Guid organizationId, CancellationToken ct)
    {
        if (!_options.Enabled) throw new ForbiddenException("CMS integration is disabled.");
        if (!await _entitlements.IsFeatureEnabledAsync(organizationId, FeatureCodes.OnPageCmsIntegration, ct))
        {
            throw new EntitlementException(FeatureCodes.OnPageCmsIntegration, 0, 0, "CMS integration is not included in your plan.");
        }
    }

    private static Exception ProviderFailure(CmsErrorKind kind, string summary) => kind switch
    {
        CmsErrorKind.AuthenticationFailed or CmsErrorKind.PermissionDenied => Invalid("credentials", summary),
        CmsErrorKind.RateLimited => new RateLimitedException(summary, 60),
        CmsErrorKind.ResourceNotFound => new NotFoundException(summary),
        _ => new ExternalServiceException(summary)
    };

    private static bool IsTransient(CmsErrorKind kind) => kind is CmsErrorKind.Unavailable or CmsErrorKind.RateLimited or CmsErrorKind.Timeout;

    private static bool IsRetryable(string? errorKind) =>
        errorKind is nameof(CmsErrorKind.Unavailable) or nameof(CmsErrorKind.RateLimited) or nameof(CmsErrorKind.Timeout) or nameof(CmsErrorKind.InvalidResponse);

    private static CmsChangeType ParseType(string value) =>
        Enum.TryParse<CmsChangeType>(value, out var type) ? type : throw new ConflictException("The change targets an unsupported CMS field.");

    private static string? Truncate(string? value, int max) => value is null || value.Length <= max ? value : value[..max];

    private async Task<(CmsConnectionRow Connection, ICmsProviderAdapter Adapter, CmsEndpoint Endpoint)> OpenConnectionAsync(Guid organizationId, Guid websiteId, Guid connectionId, CancellationToken ct)
    {
        var connection = await _connections.GetAsync(organizationId, connectionId, ct);
        if (connection is null || connection.WebsiteId != websiteId) throw new NotFoundException("CmsConnection", connectionId);
        if (connection.Status != nameof(CmsConnectionStatus.Connected)) throw new ConflictException("The CMS connection is not connected. Test the connection first.");

        var adapter = _providers.Resolve(connection.Provider);
        var secret = await _secrets.GetSecretAsync(connection.CredentialRef, ct) ?? throw Invalid("credentials", "The CMS credential is not available.");
        return (connection, adapter, new CmsEndpoint(connection.SiteIdentifier, secret));
    }

    private async Task<CmsChangeRow> RequireAsync(Guid organizationId, Guid websiteId, Guid changeId, CancellationToken ct)
    {
        var row = await _changes.GetAsync(organizationId, changeId, ct);
        if (row is null || row.WebsiteId != websiteId) throw new NotFoundException("CmsChange", changeId);
        return row;
    }

    private Task AuditAsync(CmsChangeRow row, Guid? userId, string action, string result, string? before, string? after, string? response, CancellationToken ct) =>
        _audit.AddAsync(new NewCmsAudit(row.OrganizationId, row.WebsiteId, row.ConnectionId, row.Id, row.RecommendationId, action, Truncate(before, 2000), Truncate(after, 2000),
            userId, result, Truncate(response, 500), _clock.UtcNow), ct);

    private async Task<(string Provider, bool SupportsRollback)> ProviderInfoAsync(Guid organizationId, Guid connectionId, Dictionary<Guid, (string, bool)> cache, CancellationToken ct)
    {
        if (cache.TryGetValue(connectionId, out var known)) return known;
        var connection = await _connections.GetAsync(organizationId, connectionId, ct);
        var info = ("Unknown", false);
        if (connection is not null)
        {
            try { info = (connection.Provider, _providers.Resolve(connection.Provider).Capabilities.SupportsRollback); }
            catch (ValidationException) { info = (connection.Provider, false); }
        }
        cache[connectionId] = info;
        return info;
    }

    private CmsChangeDto ToDto(CmsChangeRow r, string provider, bool supportsRollback)
    {
        var now = _clock.UtcNow;
        var preview = r.Status is nameof(CmsChangeStatus.Draft) or nameof(CmsChangeStatus.PendingApproval) or nameof(CmsChangeStatus.Approved) or nameof(CmsChangeStatus.ConflictDetected);
        var errors = preview && Enum.TryParse<CmsChangeType>(r.ChangeType, out var type)
            ? CmsRules.ValidateProposed(type, r.ProposedValue, r.BeforeValue, _options)
            : Array.Empty<string>();
        var stale = r.Status == nameof(CmsChangeStatus.PendingApproval) && r.PreviewExpiresAt is { } expires && expires < now;

        return new CmsChangeDto(r.Id, r.WebsiteId, r.ConnectionId, r.RecommendationId, provider, r.PageUrl, r.ResourceId, r.ChangeType, r.BeforeValue, r.ProposedValue, r.ApprovedValue,
            r.ChangeHash, CmsRules.Diff(r.BeforeValue, r.ProposedValue), r.Status, r.Status == nameof(CmsChangeStatus.ConflictDetected) ? "Detected" : "None",
            errors.Count == 0 ? "Valid" : "Invalid", errors, r.PreviewExpiresAt, stale, r.ApprovalId, r.RequestedBy, r.ApprovedBy, r.ApprovedAt, r.AppliedAt, r.CmsResponse, r.FailureDetails,
            r.Status == nameof(CmsChangeStatus.Failed) && IsRetryable(r.ErrorKind), r.Status == nameof(CmsChangeStatus.Applied) && supportsRollback, r.CreatedAt, r.UpdatedAt);
    }

    private async Task<IReadOnlyList<CmsChangeDto>> ToDtosAsync(Guid organizationId, IEnumerable<CmsChangeRow> rows, CancellationToken ct)
    {
        var cache = new Dictionary<Guid, (string, bool)>();
        var list = new List<CmsChangeDto>();
        foreach (var row in rows)
        {
            var (provider, rollback) = await ProviderInfoAsync(organizationId, row.ConnectionId, cache, ct);
            list.Add(ToDto(row, provider, rollback));
        }
        return list;
    }

    // ---------------- eligibility ----------------

    public async Task<IReadOnlyList<CmsEligibleRecommendationDto>> ListEligibleRecommendationsAsync(Guid organizationId, Guid websiteId, Guid connectionId, CancellationToken ct = default)
    {
        await EnsureEnabledAsync(organizationId, ct);
        var website = await _websites.GetAsync(organizationId, websiteId, ct) ?? throw new NotFoundException("Website", websiteId);
        var connection = await _connections.GetAsync(organizationId, connectionId, ct);
        if (connection is null || connection.WebsiteId != websiteId) throw new NotFoundException("CmsConnection", connectionId);
        var fields = _providers.Resolve(connection.Provider).Capabilities.Fields;

        var filter = new RecommendationFilter(websiteId, null, null, "TitleMeta", null, nameof(RecommendationStatus.Approved), null, null, null, null, null, null, null, true);
        var (items, _) = await _recommendations.ListAsync(organizationId, filter, 0, 100, ct);

        var result = new List<CmsEligibleRecommendationDto>();
        foreach (var rec in items)
        {
            if (!CmsRules.SameHost(rec.PageUrl, website.Url)) continue;
            var ai = RecommendationJson.Stored(rec.AiSuggestionJson);
            var types = CmsRules.ProposedFields(rec.RecommendationType, ai?.Title, ai?.MetaDescription).Where(f => fields.Contains(f.Field)).Select(f => f.Field.ToString()).ToList();
            if (types.Count > 0) result.Add(new CmsEligibleRecommendationDto(rec.Id, rec.PageUrl, rec.Title, rec.Priority, types));
        }
        return result;
    }

    // ---------------- preview ----------------

    public async Task<CmsPreviewResultDto> PreviewAsync(Guid organizationId, Guid userId, CmsPreviewInput input, CancellationToken ct = default)
    {
        await EnsureEnabledAsync(organizationId, ct);
        var items = (input.Items ?? Array.Empty<CmsPreviewItemInput>()).GroupBy(i => i.RecommendationId).Select(g => g.First()).ToList();
        if (items.Count == 0 || items.Count > _options.MaxBatchSize) throw Invalid("items", $"Select between 1 and {_options.MaxBatchSize} recommendations.");

        var website = await _websites.GetAsync(organizationId, input.WebsiteId, ct) ?? throw new NotFoundException("Website", input.WebsiteId);
        var (connection, adapter, endpoint) = await OpenConnectionAsync(organizationId, input.WebsiteId, input.ConnectionId, ct);

        var changes = new List<CmsChangeDto>();
        var skipped = new List<CmsPreviewSkippedDto>();
        foreach (var item in items)
        {
            var rec = await _recommendations.GetAsync(organizationId, item.RecommendationId, ct);
            if (rec is null || rec.WebsiteId != input.WebsiteId) throw new NotFoundException("Recommendation", item.RecommendationId);
            if (rec.Status != nameof(RecommendationStatus.Approved)) { skipped.Add(new(rec.Id, "Only approved recommendations can be applied to the CMS.")); continue; }
            if (!CmsRules.SameHost(rec.PageUrl, website.Url)) { skipped.Add(new(rec.Id, "The page does not belong to this website.")); continue; }

            var ai = RecommendationJson.Stored(rec.AiSuggestionJson);
            var fields = CmsRules.ProposedFields(rec.RecommendationType, ai?.Title, ai?.MetaDescription).Where(f => adapter.Capabilities.Fields.Contains(f.Field)).ToList();
            if (fields.Count == 0) { skipped.Add(new(rec.Id, "This recommendation has no change the CMS provider supports.")); continue; }

            string resourceId;
            if (!string.IsNullOrWhiteSpace(item.ResourceId))
            {
                resourceId = item.ResourceId.Trim();
            }
            else
            {
                var resolved = await adapter.ResolveResourceAsync(endpoint, rec.PageUrl, ct);
                if (!resolved.Success)
                {
                    if (resolved.Error is CmsErrorKind.ResourceNotFound or CmsErrorKind.UnsupportedField) { skipped.Add(new(rec.Id, resolved.Summary)); continue; }
                    throw ProviderFailure(resolved.Error, resolved.Summary);
                }
                resourceId = resolved.ResourceId!;
            }

            await _audit.AddAsync(new NewCmsAudit(organizationId, input.WebsiteId, connection.Id, null, rec.Id, CmsAuditActions.RecommendationSelected, null, null, userId, CmsAuditActions.ResultSuccess, null, _clock.UtcNow), ct);

            foreach (var (field, proposed) in fields)
            {
                var read = await adapter.ReadFieldAsync(endpoint, resourceId, field, ct);
                if (!read.Success)
                {
                    if (read.Error is CmsErrorKind.ResourceNotFound or CmsErrorKind.UnsupportedField) { skipped.Add(new(rec.Id, read.Summary)); continue; }
                    throw ProviderFailure(read.Error, read.Summary);
                }

                var saved = await SavePreviewAsync(organizationId, userId, connection, rec, resourceId, field, read.Value ?? string.Empty, proposed, ct);
                if (saved is null) { skipped.Add(new(rec.Id, "A publish is already in progress for this change.")); continue; }
                changes.Add(ToDto(saved, connection.Provider, adapter.Capabilities.SupportsRollback));
            }
        }

        return new CmsPreviewResultDto(changes, skipped);
    }

    private async Task<CmsChangeRow?> SavePreviewAsync(Guid organizationId, Guid userId, CmsConnectionRow connection, RecommendationRow rec, string resourceId, CmsChangeType field,
        string before, string proposed, CancellationToken ct)
    {
        var now = _clock.UtcNow;
        var type = field.ToString();
        var row = new CmsChangeRow
        {
            Id = Guid.NewGuid(), OrganizationId = organizationId, WebsiteId = rec.WebsiteId, RecommendationId = rec.Id, ConnectionId = connection.Id, ResourceId = resourceId,
            PageUrl = rec.PageUrl, ChangeType = type, BeforeValue = before, ProposedValue = proposed, ChangeHash = CmsRules.ComputeHash(connection.Id, resourceId, field, before, proposed),
            Status = nameof(CmsChangeStatus.PendingApproval), RequestedBy = userId, PreviewExpiresAt = now.AddMinutes(Math.Max(1, _options.PreviewExpiryMinutes)), CreatedAt = now, UpdatedAt = now
        };

        var existing = await _changes.FindOpenAsync(organizationId, rec.Id, type, connection.Id, ct);
        if (existing is null)
        {
            if (!await _changes.TryInsertAsync(row, ct)) throw new ConflictException("A preview for this change is being created. Try again.");
            await AuditAsync(row, userId, CmsAuditActions.PreviewGenerated, CmsAuditActions.ResultSuccess, before, proposed, null, ct);
            return row;
        }

        if (existing.Status is nameof(CmsChangeStatus.Queued) or nameof(CmsChangeStatus.Processing) or nameof(CmsChangeStatus.RollbackPending)) return null;

        // Refreshing replaces the values and clears any approval: the user must approve the new preview again.
        row.Id = existing.Id;
        row.CreatedAt = existing.CreatedAt;
        if (!await _changes.RefreshPreviewAsync(row, ct)) throw new ConflictException("The change was modified while the preview was refreshed. Try again.");
        await AuditAsync(row, userId, CmsAuditActions.PreviewRefreshed, CmsAuditActions.ResultSuccess, before, proposed, null, ct);
        return row;
    }

    public async Task<CmsChangeDto> GetAsync(Guid organizationId, Guid websiteId, Guid changeId, CancellationToken ct = default)
    {
        await EnsureEnabledAsync(organizationId, ct);
        var row = await RequireAsync(organizationId, websiteId, changeId, ct);
        return (await ToDtosAsync(organizationId, new[] { row }, ct))[0];
    }

    // ---------------- validate ----------------

    public async Task<IReadOnlyList<CmsValidationItemDto>> ValidateAsync(Guid organizationId, CmsValidateInput input, CancellationToken ct = default)
    {
        await EnsureEnabledAsync(organizationId, ct);
        var ids = (input.ChangeIds ?? Array.Empty<Guid>()).Distinct().ToList();
        if (ids.Count == 0 || ids.Count > _options.MaxBatchSize) throw Invalid("changeIds", $"Select between 1 and {_options.MaxBatchSize} changes.");

        var now = _clock.UtcNow;
        var result = new List<CmsValidationItemDto>();
        foreach (var id in ids)
        {
            var row = await RequireAsync(organizationId, input.WebsiteId, id, ct);
            var errors = new List<string>();
            if (row.Status != nameof(CmsChangeStatus.PendingApproval)) errors.Add("Only changes awaiting approval can be validated.");
            if (row.PreviewExpiresAt is { } expires && expires < now) errors.Add("The preview has expired. Refresh the preview.");
            errors.AddRange(CmsRules.ValidateProposed(ParseType(row.ChangeType), row.ProposedValue, row.BeforeValue, _options));
            result.Add(new CmsValidationItemDto(row.Id, errors.Count == 0, errors));
        }
        return result;
    }

    // ---------------- approve ----------------

    public async Task<CmsApprovalDto> ApproveAsync(Guid organizationId, Guid userId, CmsApproveInput input, CancellationToken ct = default)
    {
        await EnsureEnabledAsync(organizationId, ct);
        if (!input.Confirmed) throw Invalid("confirmed", "Explicit approval confirmation is required.");
        var items = (input.Items ?? Array.Empty<CmsApprovalItemInput>()).GroupBy(i => i.ChangeId).Select(g => g.First()).ToList();
        if (items.Count == 0 || items.Count > _options.MaxBatchSize) throw Invalid("items", $"Select between 1 and {_options.MaxBatchSize} changes.");

        var now = _clock.UtcNow;
        var rows = new List<CmsChangeRow>();
        foreach (var item in items)
        {
            var row = await RequireAsync(organizationId, input.WebsiteId, item.ChangeId, ct);
            if (row.Status != nameof(CmsChangeStatus.PendingApproval)) throw new ConflictException("Only changes awaiting approval can be approved. Refresh the preview.");
            // The approval is tied to the exact previewed change: any difference in the version means the user approved something else.
            if (!string.Equals(row.ChangeHash, item.PreviewVersion, StringComparison.Ordinal)) throw new ConflictException("The preview changed. Refresh the preview and approve again.");
            if (row.PreviewExpiresAt is { } expires && expires < now) throw new ConflictException("The preview has expired. Refresh the preview and approve again.");
            var errors = CmsRules.ValidateProposed(ParseType(row.ChangeType), row.ProposedValue, row.BeforeValue, _options);
            if (errors.Count > 0) throw new ValidationException(new Dictionary<string, string[]> { ["changes"] = errors.ToArray() });
            rows.Add(row);
        }

        // Final check against the live CMS before approval: never approve over a value that changed after the preview.
        var connections = new Dictionary<Guid, (CmsConnectionRow, ICmsProviderAdapter, CmsEndpoint)>();
        var conflicts = new List<(CmsChangeRow Row, string Current)>();
        foreach (var row in rows)
        {
            if (!connections.TryGetValue(row.ConnectionId, out var open))
            {
                open = await OpenConnectionAsync(organizationId, input.WebsiteId, row.ConnectionId, ct);
                connections[row.ConnectionId] = open;
            }
            var read = await open.Item2.ReadFieldAsync(open.Item3, row.ResourceId, ParseType(row.ChangeType), ct);
            if (!read.Success) throw ProviderFailure(read.Error, read.Summary);
            if (!string.Equals(read.Value, row.BeforeValue, StringComparison.Ordinal)) conflicts.Add((row, read.Value ?? string.Empty));
        }

        if (conflicts.Count > 0)
        {
            foreach (var (row, current) in conflicts)
            {
                await _changes.MarkConflictAsync(organizationId, row.Id, nameof(CmsChangeStatus.PendingApproval), "The CMS value changed after the preview.", now, ct);
                await AuditAsync(row, userId, CmsAuditActions.PublishingConflict, CmsAuditActions.ResultBlocked, row.BeforeValue, current, "Approval blocked: the CMS value changed after the preview.", ct);
            }
            throw new ConflictException("The CMS content changed after the preview. Refresh the preview and approve again.");
        }

        var approvalId = Guid.NewGuid();
        foreach (var row in rows)
        {
            if (!await _changes.TryApproveAsync(organizationId, row.Id, row.ChangeHash, approvalId, row.ProposedValue, userId, now, ct))
            {
                throw new ConflictException("A change was modified during approval. Refresh the preview and approve again.");
            }
            await AuditAsync(row, userId, CmsAuditActions.ApprovalGranted, CmsAuditActions.ResultSuccess, row.BeforeValue, row.ProposedValue, null, ct);
        }

        _logger.LogInformation("CMS approval {ApprovalId} granted for {Count} change(s) on website {WebsiteId}", approvalId, rows.Count, input.WebsiteId);
        var approved = new List<CmsChangeRow>();
        foreach (var row in rows) approved.Add(await _changes.GetAsync(organizationId, row.Id, ct) ?? row);
        return new CmsApprovalDto(approvalId, await ToDtosAsync(organizationId, approved, ct));
    }

    // ---------------- apply ----------------

    public async Task<CmsApplyResultDto> ApplyAsync(Guid organizationId, Guid userId, CmsApplyInput input, CancellationToken ct = default)
    {
        await EnsureEnabledAsync(organizationId, ct);
        var ids = (input.ChangeIds ?? Array.Empty<Guid>()).Distinct().ToList();
        if (input.ApprovalId == Guid.Empty || ids.Count == 0 || ids.Count > _options.MaxBatchSize) throw Invalid("changeIds", $"Select between 1 and {_options.MaxBatchSize} approved changes.");

        var key = string.IsNullOrWhiteSpace(input.IdempotencyKey) ? null : input.IdempotencyKey.Trim();
        if (key is { Length: > CmsRules.MaxIdempotencyKeyLength }) throw Invalid("idempotencyKey", "The idempotency key is too long.");
        if (key is not null)
        {
            // A repeat of the same request returns what was queued the first time; nothing is queued or metered twice.
            var previous = await _changes.ListByIdempotencyKeyAsync(organizationId, userId, key, ct);
            if (previous.Count > 0) return new CmsApplyResultDto(previous[0].ApprovalId ?? input.ApprovalId, await ToDtosAsync(organizationId, previous, ct));
        }

        var rows = new List<CmsChangeRow>();
        foreach (var id in ids)
        {
            var row = await RequireAsync(organizationId, input.WebsiteId, id, ct);
            if (row.ApprovalId != input.ApprovalId) throw new ConflictException("The change is not part of this approval.");
            var retry = row.Status == nameof(CmsChangeStatus.Failed) && IsRetryable(row.ErrorKind);
            if (row.Status != nameof(CmsChangeStatus.Approved) && !retry) throw new ConflictException($"A change in status {row.Status} cannot be applied. Only approved changes can be published.");
            if (string.IsNullOrEmpty(row.ApprovedValue)) throw new ConflictException("The change has no approved value.");
            rows.Add(row);
        }

        foreach (var connectionId in rows.Select(r => r.ConnectionId).Distinct())
        {
            var connection = await _connections.GetAsync(organizationId, connectionId, ct);
            if (connection is null || connection.Status != nameof(CmsConnectionStatus.Connected)) throw new ConflictException("The CMS connection is not connected.");
        }

        // Plan limit: checked before queueing, recorded after (and compensated by the worker when a change does not end Applied).
        await _entitlements.EnsureWithinLimitAsync(organizationId, FeatureCodes.OnPageCmsChangesPerMonth, rows.Count, ct);

        var now = _clock.UtcNow;
        foreach (var row in rows)
        {
            var queued = row.Status == nameof(CmsChangeStatus.Failed)
                ? await _changes.TryRequeueFailedAsync(organizationId, row.Id, now, ct)
                : await _changes.TryQueueAsync(organizationId, row.Id, input.ApprovalId, key, now, ct);
            if (!queued) throw new ConflictException("The change was already queued or published. Duplicate publishing is not allowed.");

            await _entitlements.RecordUsageAsync(organizationId, FeatureCodes.OnPageCmsChangesPerMonth, 1, userId, "CMS change queued", ct);
            await AuditAsync(row, userId, CmsAuditActions.PublishingRequested, CmsAuditActions.ResultSuccess, row.BeforeValue, row.ApprovedValue, null, ct);
        }

        _logger.LogInformation("CMS apply requested for approval {ApprovalId}: {Count} change(s) queued", input.ApprovalId, rows.Count);
        var current = new List<CmsChangeRow>();
        foreach (var row in rows) current.Add(await _changes.GetAsync(organizationId, row.Id, ct) ?? row);
        return new CmsApplyResultDto(input.ApprovalId, await ToDtosAsync(organizationId, current, ct));
    }

    // ---------------- reads ----------------

    public async Task<PagedResult<CmsChangeDto>> ListAsync(Guid organizationId, CmsChangeFilter filter, CancellationToken ct = default)
    {
        await EnsureEnabledAsync(organizationId, ct);
        _ = await _websites.GetAsync(organizationId, filter.WebsiteId, ct) ?? throw new NotFoundException("Website", filter.WebsiteId);
        var page = Math.Max(1, filter.Page);
        var size = Math.Clamp(filter.PageSize, 1, 100);
        var (items, total) = await _changes.ListAsync(organizationId, filter with { Page = page, PageSize = size }, ct);
        return new PagedResult<CmsChangeDto>(await ToDtosAsync(organizationId, items, ct), page, size, total);
    }

    public async Task<CmsChangeStatusDto> GetStatusAsync(Guid organizationId, Guid websiteId, Guid changeId, CancellationToken ct = default)
    {
        await EnsureEnabledAsync(organizationId, ct);
        var row = await RequireAsync(organizationId, websiteId, changeId, ct);
        var dto = (await ToDtosAsync(organizationId, new[] { row }, ct))[0];
        var batch = row.ApprovalId is { } approvalId ? await _changes.ListByApprovalAsync(organizationId, approvalId, ct) : new[] { row };
        return new CmsChangeStatusDto(row.Id, row.RecommendationId, row.PageUrl, row.ChangeType, row.Status, row.CmsResponse, row.AppliedAt, row.FailureDetails, dto.RetryAvailable, dto.RollbackAvailable, Progress(row.ApprovalId, batch));
    }

    private static CmsBatchProgressDto Progress(Guid? approvalId, IReadOnlyList<CmsChangeRow> rows)
    {
        var applied = rows.Count(r => r.Status == nameof(CmsChangeStatus.Applied));
        var failed = rows.Count(r => r.Status is nameof(CmsChangeStatus.Failed) or nameof(CmsChangeStatus.RollbackFailed));
        var conflict = rows.Count(r => r.Status == nameof(CmsChangeStatus.ConflictDetected));
        var inProgress = rows.Count(r => InProgress.Contains(r.Status) || r.Status == nameof(CmsChangeStatus.RollbackPending));
        var status = inProgress > 0 ? nameof(CmsChangeStatus.Processing)
            : applied == rows.Count ? nameof(CmsChangeStatus.Applied)
            : applied > 0 ? nameof(CmsChangeStatus.PartiallyApplied)
            : conflict > 0 && failed == 0 ? nameof(CmsChangeStatus.ConflictDetected)
            : nameof(CmsChangeStatus.Failed);
        return new CmsBatchProgressDto(approvalId, rows.Count, applied, failed, conflict, inProgress, status);
    }

    public async Task<PagedResult<CmsAuditEntryDto>> ListAuditAsync(Guid organizationId, Guid websiteId, Guid? changeId, string? action, int page, int pageSize, CancellationToken ct = default)
    {
        await EnsureEnabledAsync(organizationId, ct);
        _ = await _websites.GetAsync(organizationId, websiteId, ct) ?? throw new NotFoundException("Website", websiteId);
        var p = Math.Max(1, page);
        var size = Math.Clamp(pageSize, 1, 100);
        var (items, total) = await _audit.ListAsync(organizationId, websiteId, changeId, string.IsNullOrWhiteSpace(action) ? null : action.Trim(), p, size, ct);
        return new PagedResult<CmsAuditEntryDto>(items, p, size, total);
    }

    // ---------------- worker ----------------

    public async Task<int> ProcessPendingAsync(TimeSpan lease, int batchSize, CancellationToken ct = default)
    {
        if (!_options.Enabled) return 0;

        var processed = 0;
        for (var i = 0; i < Math.Max(1, batchSize); i++)
        {
            var row = await _changes.TryClaimNextAsync(_clock.UtcNow, lease, Math.Max(1, _options.MaxAttempts), ct);
            if (row is null) break;

            try
            {
                await ProcessOneAsync(row, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                // A single change never takes the worker down; it ends Failed with a safe message.
                _logger.LogError(ex, "CMS change {ChangeId} processing failed unexpectedly", row.Id);
                await FinishFailedAsync(row, CmsErrorKind.InvalidResponse, "Publishing failed unexpectedly. Nothing was confirmed as applied.", ct);
            }
            processed++;
        }
        return processed;
    }

    private async Task ProcessOneAsync(CmsChangeRow row, CancellationToken ct)
    {
        _logger.LogInformation("Publishing CMS change {ChangeId} (attempt {Attempt})", row.Id, row.AttemptCount);
        await AuditAsync(row, row.RequestedBy, CmsAuditActions.PublishingStarted, CmsAuditActions.ResultSuccess, null, null, null, ct);

        var connection = await _connections.GetAsync(row.OrganizationId, row.ConnectionId, ct);
        if (connection is null || connection.Status != nameof(CmsConnectionStatus.Connected))
        {
            await FinishFailedAsync(row, CmsErrorKind.Rejected, "The CMS connection is not available.", ct);
            return;
        }

        ICmsProviderAdapter adapter;
        try { adapter = _providers.Resolve(connection.Provider); }
        catch (ValidationException) { await FinishFailedAsync(row, CmsErrorKind.UnsupportedField, "The CMS provider is not supported.", ct); return; }

        var secret = await _secrets.GetSecretAsync(connection.CredentialRef, ct);
        if (secret is null) { await FinishFailedAsync(row, CmsErrorKind.AuthenticationFailed, "The CMS credential is not available.", ct); return; }
        var endpoint = new CmsEndpoint(connection.SiteIdentifier, secret);

        var type = ParseType(row.ChangeType);
        var approved = row.ApprovedValue;
        // Defence in depth: only the exact previewed and approved values may be written.
        if (string.IsNullOrEmpty(approved) || !string.Equals(CmsRules.ComputeHash(connection.Id, row.ResourceId, type, row.BeforeValue, approved), row.ChangeHash, StringComparison.Ordinal))
        {
            await FinishFailedAsync(row, CmsErrorKind.Rejected, "The approved value does not match the previewed change.", ct);
            return;
        }

        var current = await adapter.ReadFieldAsync(endpoint, row.ResourceId, type, ct);
        if (!current.Success)
        {
            if (IsTransient(current.Error) && row.AttemptCount < _options.MaxAttempts) { await RequeueAsync(row, current.Error, current.Summary, ct); return; }
            await FinishFailedAsync(row, current.Error, current.Summary, ct);
            return;
        }

        // Reconcile: an earlier attempt may have written the value before its result was stored.
        if (string.Equals(current.Value, approved, StringComparison.Ordinal))
        {
            await FinishAppliedAsync(row, "The CMS already contains the approved value.", ct);
            return;
        }

        // Never silently overwrite a newer CMS value.
        if (!string.Equals(current.Value, row.BeforeValue, StringComparison.Ordinal))
        {
            await _changes.CompleteAsync(row.Id, nameof(CmsChangeStatus.Processing), nameof(CmsChangeStatus.ConflictDetected), null, null, "The CMS value changed after approval. Refresh the preview and approve again.", null, true, _clock.UtcNow, ct);
            await AuditAsync(row, row.RequestedBy, CmsAuditActions.PublishingConflict, CmsAuditActions.ResultBlocked, row.BeforeValue, current.Value, "The CMS value changed after approval.", ct);
            await RefundAsync(row, ct);
            return;
        }

        var write = await adapter.WriteFieldAsync(endpoint, row.ResourceId, type, approved, ct);
        if (!write.Success)
        {
            // Nothing was written for a rate limit, so it is safe to retry. A timeout or outage may have applied the change: do not retry blindly.
            if (write.Error == CmsErrorKind.RateLimited && row.AttemptCount < _options.MaxAttempts) { await RequeueAsync(row, write.Error, write.Summary, ct); return; }
            var message = write.Error is CmsErrorKind.Timeout or CmsErrorKind.Unavailable
                ? write.Summary + " The outcome is unknown; retrying will first check the CMS value."
                : write.Summary;
            await FinishFailedAsync(row, write.Error, message, ct);
            return;
        }

        // Applied only when the CMS echoes the approved value back.
        if (!string.Equals(write.Value, approved, StringComparison.Ordinal))
        {
            await FinishFailedAsync(row, CmsErrorKind.InvalidResponse, "The CMS response did not confirm the approved value.", ct);
            return;
        }

        await FinishAppliedAsync(row, write.Summary, ct);
    }

    private async Task RequeueAsync(CmsChangeRow row, CmsErrorKind kind, string summary, CancellationToken ct)
    {
        await _changes.CompleteAsync(row.Id, nameof(CmsChangeStatus.Processing), nameof(CmsChangeStatus.Queued), null, null, Truncate(summary, 1000), kind.ToString(), false, _clock.UtcNow, ct);
        _logger.LogWarning("CMS change {ChangeId} will be retried after {Error}", row.Id, kind);
    }

    private async Task FinishFailedAsync(CmsChangeRow row, CmsErrorKind kind, string message, CancellationToken ct)
    {
        await _changes.CompleteAsync(row.Id, nameof(CmsChangeStatus.Processing), nameof(CmsChangeStatus.Failed), null, null, Truncate(message, 1000), kind.ToString(), false, _clock.UtcNow, ct);
        await AuditAsync(row, row.RequestedBy, CmsAuditActions.PublishingFailed, CmsAuditActions.ResultFailed, row.BeforeValue, null, message, ct);
        await RefundAsync(row, ct);
        await AfterTerminalAsync(row, ct);
        _logger.LogWarning("CMS change {ChangeId} failed: {Error}", row.Id, kind);
    }

    private async Task FinishAppliedAsync(CmsChangeRow row, string response, CancellationToken ct)
    {
        var now = _clock.UtcNow;
        if (!await _changes.CompleteAsync(row.Id, nameof(CmsChangeStatus.Processing), nameof(CmsChangeStatus.Applied), now, Truncate(response, 500), null, null, false, now, ct)) return;
        await AuditAsync(row, row.RequestedBy, CmsAuditActions.PublishingSucceeded, CmsAuditActions.ResultSuccess, row.BeforeValue, row.ApprovedValue, response, ct);
        await AfterTerminalAsync(row, ct);
        _logger.LogInformation("CMS change {ChangeId} applied", row.Id);

        // The recommendation is completed only once every one of its CMS changes is confirmed applied.
        if (await _changes.CountUnfinishedForRecommendationAsync(row.OrganizationId, row.RecommendationId, ct) == 0)
        {
            try { await _recommendationService.TransitionAsync(row.OrganizationId, row.RequestedBy, row.WebsiteId, row.RecommendationId, RecommendationStatus.Completed, false, ct); }
            catch (DomainException ex) { _logger.LogWarning("Recommendation {RecommendationId} was not completed after publishing: {Reason}", row.RecommendationId, ex.Message); }
        }
    }

    private Task RefundAsync(CmsChangeRow row, CancellationToken ct) =>
        _entitlements.RecordUsageAsync(row.OrganizationId, FeatureCodes.OnPageCmsChangesPerMonth, -1, row.RequestedBy, "CMS change did not apply", ct);

    private async Task AfterTerminalAsync(CmsChangeRow row, CancellationToken ct)
    {
        if (row.ApprovalId is not { } approvalId) return;
        var batch = await _changes.ListByApprovalAsync(row.OrganizationId, approvalId, ct);
        if (batch.Any(r => InProgress.Contains(r.Status))) return;
        if (batch.Any(r => r.Status == nameof(CmsChangeStatus.Applied)) && batch.Any(r => r.Status is nameof(CmsChangeStatus.Failed) or nameof(CmsChangeStatus.ConflictDetected)))
        {
            await AuditAsync(row, row.RequestedBy, CmsAuditActions.PublishingPartiallySucceeded, CmsAuditActions.ResultFailed, null, null,
                $"{batch.Count(r => r.Status == nameof(CmsChangeStatus.Applied))} of {batch.Count} changes applied.", ct);
        }
    }

    // ---------------- rollback ----------------

    public async Task<CmsChangeDto> RollbackAsync(Guid organizationId, Guid userId, CmsRollbackInput input, CancellationToken ct = default)
    {
        await EnsureEnabledAsync(organizationId, ct);
        if (!input.Confirmed) throw Invalid("confirmed", "Explicit rollback confirmation is required.");

        var row = await RequireAsync(organizationId, input.WebsiteId, input.ChangeId, ct);
        if (row.Status != nameof(CmsChangeStatus.Applied)) throw new ConflictException("Only an applied change can be rolled back.");

        var (connection, adapter, endpoint) = await OpenConnectionAsync(organizationId, input.WebsiteId, row.ConnectionId, ct);
        if (!adapter.Capabilities.SupportsRollback) throw new ConflictException("Rollback is not supported by this CMS provider.");

        var type = ParseType(row.ChangeType);
        await AuditAsync(row, userId, CmsAuditActions.RollbackRequested, CmsAuditActions.ResultSuccess, row.ApprovedValue, row.BeforeValue, null, ct);

        // The resource must still exist and still hold the value this application wrote; anything else was changed independently.
        var current = await adapter.ReadFieldAsync(endpoint, row.ResourceId, type, ct);
        if (!current.Success)
        {
            if (current.Error == CmsErrorKind.ResourceNotFound) throw new ConflictException("The CMS resource no longer exists, so the change cannot be rolled back.");
            throw ProviderFailure(current.Error, current.Summary);
        }
        if (!string.Equals(current.Value, row.ApprovedValue, StringComparison.Ordinal))
        {
            await AuditAsync(row, userId, CmsAuditActions.RollbackBlocked, CmsAuditActions.ResultBlocked, current.Value, row.BeforeValue, "The CMS value was changed after publishing.", ct);
            throw new ConflictException("The CMS value was changed after publishing, so rolling back is unsafe.");
        }

        var now = _clock.UtcNow;
        if (!await _changes.TryBeginRollbackAsync(organizationId, row.Id, userId, current.Value ?? string.Empty, now, ct)) throw new ConflictException("A rollback is already in progress or the change is no longer applied.");

        var write = await adapter.WriteFieldAsync(endpoint, row.ResourceId, type, row.BeforeValue, ct);
        var restored = write.Success && string.Equals(write.Value, row.BeforeValue, StringComparison.Ordinal);
        await _changes.FinishRollbackAsync(organizationId, row.Id, restored ? nameof(CmsChangeStatus.RolledBack) : nameof(CmsChangeStatus.RollbackFailed), Truncate(write.Summary, 500), _clock.UtcNow, ct);
        await AuditAsync(row, userId, restored ? CmsAuditActions.RollbackSucceeded : CmsAuditActions.RollbackFailed, restored ? CmsAuditActions.ResultSuccess : CmsAuditActions.ResultFailed,
            row.ApprovedValue, row.BeforeValue, write.Summary, ct);
        _logger.LogInformation("CMS change {ChangeId} rollback {Outcome}", row.Id, restored ? "succeeded" : "failed");

        var updated = await _changes.GetAsync(organizationId, row.Id, ct) ?? row;
        return ToDto(updated, connection.Provider, adapter.Capabilities.SupportsRollback);
    }
}
