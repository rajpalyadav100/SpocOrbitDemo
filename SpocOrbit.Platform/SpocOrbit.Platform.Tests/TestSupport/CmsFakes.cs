using System.Text.Json;
using SpocOrbit.Platform.Application.Models.Cms;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Tests.TestSupport;

/// <summary>BE-ON-015: in-memory fakes for the CMS connection and change services (no DB, no network).</summary>
internal sealed class CmsTestClock : IClock
{
    public CmsTestClock(DateTimeOffset now) => UtcNow = now;
    public DateTimeOffset UtcNow { get; set; }
}

internal sealed class CmsFakeSecrets : ISecretStore
{
    public readonly Dictionary<string, string> Values = new();
    public Task<string?> GetSecretAsync(string credentialRef, CancellationToken ct = default) => Task.FromResult(Values.TryGetValue(credentialRef, out var v) ? v : null);
}

/// <summary>A scriptable CMS: field values keyed "resource|Field", optional failures, and a log of every write.</summary>
internal sealed class CmsFakeAdapter : ICmsProviderAdapter
{
    public readonly Dictionary<string, string> Fields = new();
    public readonly List<(string Resource, CmsChangeType Field, string Value)> Writes = new();
    public string ResourceId = "pages:7";
    public bool SupportsRollback = true;
    public CmsErrorKind? WriteError;
    public CmsChangeType? WriteErrorOnlyFor;
    public string? WriteEcho;
    public CmsOperationResult TestResult = CmsOperationResult.Ok("Connected.");

    public static string Key(string resource, CmsChangeType field) => $"{resource}|{field}";

    public CmsProvider Provider => CmsProvider.WordPress;
    public CmsCapabilities Capabilities => new(new[] { CmsChangeType.PageTitle, CmsChangeType.MetaDescription }, SupportsRollback);

    public Task<CmsOperationResult> TestConnectionAsync(CmsEndpoint endpoint, CancellationToken ct = default) => Task.FromResult(TestResult);

    public Task<CmsResourceResult> ResolveResourceAsync(CmsEndpoint endpoint, string pageUrl, CancellationToken ct = default) => Task.FromResult(CmsResourceResult.Found(ResourceId));

    public Task<CmsFieldResult> ReadFieldAsync(CmsEndpoint endpoint, string resourceId, CmsChangeType field, CancellationToken ct = default) =>
        Task.FromResult(Fields.TryGetValue(Key(resourceId, field), out var v) ? CmsFieldResult.Ok(v, "200 OK") : CmsFieldResult.Fail(CmsErrorKind.ResourceNotFound, "Not found."));

    public Task<CmsFieldResult> WriteFieldAsync(CmsEndpoint endpoint, string resourceId, CmsChangeType field, string value, CancellationToken ct = default)
    {
        Writes.Add((resourceId, field, value));
        if (WriteError is { } error && (WriteErrorOnlyFor is null || WriteErrorOnlyFor == field)) return Task.FromResult(CmsFieldResult.Fail(error, "The CMS failed."));

        var stored = WriteEcho ?? value;
        Fields[Key(resourceId, field)] = stored;
        return Task.FromResult(CmsFieldResult.Ok(stored, "200 OK - Updated"));
    }
}

internal sealed class CmsFakeConnections : ICmsConnectionRepository
{
    public readonly List<CmsConnectionRow> Rows = new();

    public Task<bool> TryInsertAsync(CmsConnectionRow row, CancellationToken ct = default)
    {
        if (Rows.Any(r => r.WebsiteId == row.WebsiteId && r.Name == row.Name && r.Status != nameof(CmsConnectionStatus.Disconnected))) return Task.FromResult(false);
        Rows.Add(row);
        return Task.FromResult(true);
    }

    public Task<CmsConnectionRow?> GetAsync(Guid organizationId, Guid connectionId, CancellationToken ct = default) =>
        Task.FromResult(Rows.FirstOrDefault(r => r.OrganizationId == organizationId && r.Id == connectionId));

    public Task<IReadOnlyList<CmsConnectionRow>> ListAsync(Guid organizationId, Guid? websiteId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<CmsConnectionRow>>(Rows.Where(r => r.OrganizationId == organizationId && (websiteId is null || r.WebsiteId == websiteId)).ToList());

    public Task<bool> TryUpdateMetadataAsync(Guid organizationId, Guid connectionId, string name, string siteIdentifier, DateTimeOffset now, CancellationToken ct = default)
    {
        var row = Rows.First(r => r.OrganizationId == organizationId && r.Id == connectionId);
        row.Name = name;
        row.SiteIdentifier = siteIdentifier;
        row.Status = nameof(CmsConnectionStatus.Pending);
        return Task.FromResult(true);
    }

    public Task SetTestResultAsync(Guid organizationId, Guid connectionId, string status, string? message, bool success, DateTimeOffset now, CancellationToken ct = default)
    {
        var row = Rows.First(r => r.OrganizationId == organizationId && r.Id == connectionId);
        row.Status = status;
        row.LastTestedAt = now;
        row.LastTestMessage = message;
        if (success) row.LastSuccessfulAt = now;
        return Task.CompletedTask;
    }

    public Task SetStatusAsync(Guid organizationId, Guid connectionId, string status, DateTimeOffset now, CancellationToken ct = default)
    {
        Rows.First(r => r.OrganizationId == organizationId && r.Id == connectionId).Status = status;
        return Task.CompletedTask;
    }
}

internal sealed class CmsFakeAudit : ICmsAuditRepository
{
    public readonly List<NewCmsAudit> Entries = new();

    public Task AddAsync(NewCmsAudit entry, CancellationToken ct = default)
    {
        Entries.Add(entry);
        return Task.CompletedTask;
    }

    public Task<(IReadOnlyList<CmsAuditEntryDto> Items, long Total)> ListAsync(Guid organizationId, Guid websiteId, Guid? changeId, string? action, int page, int pageSize, CancellationToken ct = default)
    {
        var items = Entries.Where(e => e.OrganizationId == organizationId && e.WebsiteId == websiteId && (changeId is null || e.ChangeId == changeId))
            .Select(e => new CmsAuditEntryDto(Guid.NewGuid(), e.WebsiteId, e.ConnectionId, e.ChangeId, e.RecommendationId, e.Action, e.BeforeValue, e.AfterValue, e.UserId, e.Result, e.CmsResponse, e.OccurredAt))
            .ToList();
        return Task.FromResult<(IReadOnlyList<CmsAuditEntryDto>, long)>((items, items.Count));
    }
}

/// <summary>In-memory change store with the same compare-and-set contract as the SQL repository (so duplicate, stale and concurrent paths behave alike).</summary>
internal sealed class CmsFakeChanges : ICmsChangeRepository
{
    private static readonly string[] Open =
    {
        nameof(CmsChangeStatus.Draft), nameof(CmsChangeStatus.PendingApproval), nameof(CmsChangeStatus.Approved), nameof(CmsChangeStatus.ConflictDetected),
        nameof(CmsChangeStatus.Queued), nameof(CmsChangeStatus.Processing), nameof(CmsChangeStatus.RollbackPending)
    };

    public readonly List<CmsChangeRow> Rows = new();

    private static CmsChangeRow Copy(CmsChangeRow r) => JsonSerializer.Deserialize<CmsChangeRow>(JsonSerializer.Serialize(r))!;

    private CmsChangeRow? Find(Guid organizationId, Guid id) => Rows.FirstOrDefault(r => r.OrganizationId == organizationId && r.Id == id);

    public Task<CmsChangeRow?> GetAsync(Guid organizationId, Guid changeId, CancellationToken ct = default) =>
        Task.FromResult(Find(organizationId, changeId) is { } r ? Copy(r) : null);

    public Task<CmsChangeRow?> FindOpenAsync(Guid organizationId, Guid recommendationId, string changeType, Guid connectionId, CancellationToken ct = default) =>
        Task.FromResult(Rows.FirstOrDefault(r => r.OrganizationId == organizationId && r.RecommendationId == recommendationId && r.ChangeType == changeType
            && r.ConnectionId == connectionId && Open.Contains(r.Status)) is { } r ? Copy(r) : null);

    public Task<bool> TryInsertAsync(CmsChangeRow row, CancellationToken ct = default)
    {
        if (Rows.Any(r => r.RecommendationId == row.RecommendationId && r.ChangeType == row.ChangeType && r.ConnectionId == row.ConnectionId && Open.Contains(r.Status))) return Task.FromResult(false);
        Rows.Add(Copy(row));
        return Task.FromResult(true);
    }

    public Task<bool> RefreshPreviewAsync(CmsChangeRow row, CancellationToken ct = default)
    {
        var stored = Find(row.OrganizationId, row.Id);
        if (stored is null || stored.Status is not (nameof(CmsChangeStatus.Draft) or nameof(CmsChangeStatus.PendingApproval) or nameof(CmsChangeStatus.Approved) or nameof(CmsChangeStatus.ConflictDetected))) return Task.FromResult(false);

        stored.ResourceId = row.ResourceId;
        stored.PageUrl = row.PageUrl;
        stored.BeforeValue = row.BeforeValue;
        stored.ProposedValue = row.ProposedValue;
        stored.ChangeHash = row.ChangeHash;
        stored.ApprovedValue = null;
        stored.ApprovalId = null;
        stored.ApprovedBy = null;
        stored.ApprovedAt = null;
        stored.FailureDetails = null;
        stored.ErrorKind = null;
        stored.Status = nameof(CmsChangeStatus.PendingApproval);
        stored.RequestedBy = row.RequestedBy;
        stored.PreviewExpiresAt = row.PreviewExpiresAt;
        stored.UpdatedAt = row.UpdatedAt;
        return Task.FromResult(true);
    }

    public Task<bool> TryApproveAsync(Guid organizationId, Guid changeId, string expectedHash, Guid approvalId, string approvedValue, Guid approvedBy, DateTimeOffset now, CancellationToken ct = default)
    {
        var r = Find(organizationId, changeId);
        if (r is null || r.Status != nameof(CmsChangeStatus.PendingApproval) || r.ChangeHash != expectedHash) return Task.FromResult(false);
        r.Status = nameof(CmsChangeStatus.Approved);
        r.ApprovalId = approvalId;
        r.ApprovedValue = approvedValue;
        r.ApprovedBy = approvedBy;
        r.ApprovedAt = now;
        return Task.FromResult(true);
    }

    public Task<bool> TryQueueAsync(Guid organizationId, Guid changeId, Guid approvalId, string? idempotencyKey, DateTimeOffset now, CancellationToken ct = default)
    {
        var r = Find(organizationId, changeId);
        if (r is null || r.Status != nameof(CmsChangeStatus.Approved) || r.ApprovalId != approvalId) return Task.FromResult(false);
        r.Status = nameof(CmsChangeStatus.Queued);
        r.IdempotencyKey = idempotencyKey;
        r.AttemptCount = 0;
        r.FailureDetails = null;
        r.ErrorKind = null;
        return Task.FromResult(true);
    }

    public Task<bool> TryRequeueFailedAsync(Guid organizationId, Guid changeId, DateTimeOffset now, CancellationToken ct = default)
    {
        var r = Find(organizationId, changeId);
        if (r is null || r.Status != nameof(CmsChangeStatus.Failed) || r.ApprovedValue is null) return Task.FromResult(false);
        r.Status = nameof(CmsChangeStatus.Queued);
        r.AttemptCount = 0;
        r.FailureDetails = null;
        r.ErrorKind = null;
        return Task.FromResult(true);
    }

    public Task<CmsChangeRow?> TryClaimNextAsync(DateTimeOffset now, TimeSpan lease, int maxAttempts, CancellationToken ct = default)
    {
        var r = Rows.FirstOrDefault(x => x.Status == nameof(CmsChangeStatus.Queued));
        if (r is null) return Task.FromResult<CmsChangeRow?>(null);
        r.Status = nameof(CmsChangeStatus.Processing);
        r.AttemptCount++;
        r.LeaseExpiresAt = now + lease;
        return Task.FromResult<CmsChangeRow?>(Copy(r));
    }

    public Task<bool> CompleteAsync(Guid changeId, string fromStatus, string toStatus, DateTimeOffset? appliedAt, string? cmsResponse, string? failure, string? errorKind, bool clearApproval, DateTimeOffset now, CancellationToken ct = default)
    {
        var r = Rows.FirstOrDefault(x => x.Id == changeId);
        if (r is null || r.Status != fromStatus) return Task.FromResult(false);
        r.Status = toStatus;
        r.AppliedAt = appliedAt ?? r.AppliedAt;
        r.CmsResponse = cmsResponse ?? r.CmsResponse;
        r.FailureDetails = failure;
        r.ErrorKind = errorKind;
        r.LeaseExpiresAt = null;
        if (clearApproval) { r.ApprovedValue = null; r.ApprovalId = null; }
        return Task.FromResult(true);
    }

    public Task<bool> MarkConflictAsync(Guid organizationId, Guid changeId, string fromStatus, string? failure, DateTimeOffset now, CancellationToken ct = default)
    {
        var r = Find(organizationId, changeId);
        if (r is null || r.Status != fromStatus) return Task.FromResult(false);
        r.Status = nameof(CmsChangeStatus.ConflictDetected);
        r.FailureDetails = failure;
        r.ApprovedValue = null;
        r.ApprovalId = null;
        return Task.FromResult(true);
    }

    public Task<bool> TryBeginRollbackAsync(Guid organizationId, Guid changeId, Guid requestedBy, string currentValue, DateTimeOffset now, CancellationToken ct = default)
    {
        var r = Find(organizationId, changeId);
        if (r is null || r.Status != nameof(CmsChangeStatus.Applied)) return Task.FromResult(false);
        r.Status = nameof(CmsChangeStatus.RollbackPending);
        r.RollbackRequestedBy = requestedBy;
        r.RollbackRequestedAt = now;
        r.RollbackCurrentValue = currentValue;
        return Task.FromResult(true);
    }

    public Task<bool> FinishRollbackAsync(Guid organizationId, Guid changeId, string toStatus, string? response, DateTimeOffset now, CancellationToken ct = default)
    {
        var r = Find(organizationId, changeId);
        if (r is null || r.Status != nameof(CmsChangeStatus.RollbackPending)) return Task.FromResult(false);
        r.Status = toStatus;
        r.RollbackResponse = response;
        if (toStatus == nameof(CmsChangeStatus.RolledBack)) r.RolledBackAt = now;
        return Task.FromResult(true);
    }

    public Task<(IReadOnlyList<CmsChangeRow> Items, long Total)> ListAsync(Guid organizationId, CmsChangeFilter filter, CancellationToken ct = default)
    {
        var items = Rows.Where(r => r.OrganizationId == organizationId && r.WebsiteId == filter.WebsiteId && (filter.Status is null || r.Status == filter.Status)).Select(Copy).ToList();
        return Task.FromResult<(IReadOnlyList<CmsChangeRow>, long)>((items, items.Count));
    }

    public Task<IReadOnlyList<CmsChangeRow>> ListByApprovalAsync(Guid organizationId, Guid approvalId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<CmsChangeRow>>(Rows.Where(r => r.OrganizationId == organizationId && r.ApprovalId == approvalId).Select(Copy).ToList());

    public Task<IReadOnlyList<CmsChangeRow>> ListByIdempotencyKeyAsync(Guid organizationId, Guid requestedBy, string idempotencyKey, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<CmsChangeRow>>(Rows.Where(r => r.OrganizationId == organizationId && r.RequestedBy == requestedBy && r.IdempotencyKey == idempotencyKey).Select(Copy).ToList());

    public Task<int> CountUnfinishedForRecommendationAsync(Guid organizationId, Guid recommendationId, CancellationToken ct = default)
    {
        var groups = Rows.Where(r => r.OrganizationId == organizationId && r.RecommendationId == recommendationId).GroupBy(r => r.ChangeType);
        var unfinished = groups.Count(g => !g.Any(r => r.Status == nameof(CmsChangeStatus.Applied))
            && g.Count(r => r.Status is nameof(CmsChangeStatus.Cancelled) or nameof(CmsChangeStatus.RolledBack)) < g.Count());
        return Task.FromResult(unfinished);
    }
}
