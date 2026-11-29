using System.Text.Json;
using Microsoft.Extensions.Logging;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditRetention;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>
/// DG-ON-013 F2.6-F2.8: audit retention policy (validated against the plan, every change logged) and the cleanup it drives.
/// Cleanup never touches active jobs, the latest audit/snapshot/comparison of a website, lifecycle history or the immutable snapshots
/// themselves (old snapshots are archived, not deleted), and a re-run of the same day's cleanup finds nothing left to do.
/// </summary>
public sealed class AuditRetentionService : IAuditRetentionService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private const int PolicyBatch = 200;

    private readonly IAuditRetentionRepository _repo;
    private readonly IWebsiteRepository _websites;
    private readonly IEntitlementService _entitlements;
    private readonly IClock _clock;
    private readonly ILogger<AuditRetentionService> _logger;

    public AuditRetentionService(IAuditRetentionRepository repo, IWebsiteRepository websites, IEntitlementService entitlements,
        IClock clock, ILogger<AuditRetentionService> logger)
    {
        _repo = repo;
        _websites = websites;
        _entitlements = entitlements;
        _clock = clock;
        _logger = logger;
    }

    public async Task<AuditRetentionPolicyDto> GetPolicyAsync(Guid organizationId, Guid? websiteId, CancellationToken ct = default)
    {
        await RequireWebsiteAsync(organizationId, websiteId, ct);
        var planMax = await PlanMaxDaysAsync(organizationId, ct);
        var (values, source, row) = await EffectiveAsync(organizationId, websiteId, planMax, ct);
        return ToDto(values, source, row, websiteId, planMax);
    }

    public async Task<AuditRetentionPolicyDto> UpdatePolicyAsync(Guid organizationId, Guid userId, Guid? websiteId, AuditRetentionInput input, CancellationToken ct = default)
    {
        await RequireWebsiteAsync(organizationId, websiteId, ct);
        var planMax = await PlanMaxDaysAsync(organizationId, ct);

        var values = new RetentionPolicyValues(input.SnapshotRetentionDays, input.PageDataRetentionDays, input.ComparisonRetentionDays, input.AutoCleanupEnabled);
        var errors = AuditRetentionRules.Validate(values, planMax);
        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }

        var previous = await _repo.GetPolicyAsync(organizationId, websiteId, ct);
        var saved = await _repo.SavePolicyAsync(organizationId, websiteId, values, userId, _clock.UtcNow,
            previous is null ? null : JsonSerializer.Serialize(previous.ToValues(), Json), JsonSerializer.Serialize(values, Json), ct);

        _logger.LogInformation("Audit retention policy {PolicyId} saved for organization {OrganizationId} (website scoped: {WebsiteScoped})",
            saved.Id, organizationId, websiteId is not null);
        return ToDto(saved.ToValues(), websiteId is null ? AuditRetentionRules.SourceOrganization : AuditRetentionRules.SourceWebsite, saved, websiteId, planMax);
    }

    public async Task<AuditCleanupStatusDto> GetCleanupStatusAsync(Guid organizationId, Guid? websiteId, CancellationToken ct = default)
    {
        await RequireWebsiteAsync(organizationId, websiteId, ct);
        var planMax = await PlanMaxDaysAsync(organizationId, ct);
        var (values, _, _) = await EffectiveAsync(organizationId, websiteId, planMax, ct);

        var eligible = await _repo.CountEligibleAsync(organizationId, websiteId, AuditRetentionRules.Cutoffs(values, _clock.UtcNow), ct);
        var last = await _repo.GetLastRunAsync(organizationId, websiteId, ct);
        DateTimeOffset? next = !values.AutoCleanupEnabled ? null : (last is null ? _clock.UtcNow : last.StartedAt + AuditRetentionRules.CleanupInterval);
        return new AuditCleanupStatusDto(values.AutoCleanupEnabled, last is null ? null : ToDto(last), next, eligible.Pages, eligible.Comparisons, eligible.Snapshots);
    }

    public async Task<PagedResult<CleanupRunDto>> ListCleanupHistoryAsync(Guid organizationId, int page, int pageSize, CancellationToken ct = default)
    {
        var rows = await _repo.ListRunsAsync(organizationId, page, pageSize, ct);
        return new PagedResult<CleanupRunDto>(rows.Items.Select(ToDto).ToList(), page, pageSize, rows.Total);
    }

    public async Task<int> RunCleanupAsync(CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var policies = await _repo.ListEnabledPoliciesAsync(PolicyBatch, ct);
        var executed = 0;

        foreach (var policy in policies)
        {
            ct.ThrowIfCancellationRequested();

            // One run per policy and day: Completed/Running runs are skipped, a Failed one is retried (bounded) and a stale Running one is taken over.
            var runId = await _repo.TryBeginRunAsync(policy.OrganizationId, policy.WebsiteId, AuditRetentionRules.RunKey(policy.WebsiteId, now), now,
                AuditRetentionRules.MaxRunAttempts, now - AuditRetentionRules.StaleRunAfter, ct);
            if (runId is not { } id)
            {
                continue;
            }
            executed++;

            try
            {
                var cutoffs = AuditRetentionRules.Cutoffs(policy.ToValues(), now);
                var batch = AuditRetentionRules.CleanupBatchSize;

                // Comparisons first so snapshots they referenced become archivable; page data last (snapshots keep their own issue copy).
                var comparisons = await DrainAsync(() => _repo.DeleteExpiredComparisonsAsync(policy.OrganizationId, policy.WebsiteId, cutoffs.Comparisons, batch, ct), batch, ct);
                var snapshots = await DrainAsync(() => _repo.ArchiveSnapshotsAsync(policy.OrganizationId, policy.WebsiteId, cutoffs.Snapshots, cutoffs.Comparisons, id, now, batch, ct), batch, ct);
                var pages = await DrainAsync(() => _repo.PurgePageDataAsync(policy.OrganizationId, policy.WebsiteId, cutoffs.PageData, batch, ct), batch, ct);

                await _repo.CompleteRunAsync(id, pages, comparisons, snapshots, _clock.UtcNow, ct);
                _logger.LogInformation("Audit cleanup run {RunId} completed: {Pages} page(s), {Comparisons} comparison(s), {Snapshots} snapshot(s)", id, pages, comparisons, snapshots);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                // Recorded as Failed so a later tick can retry; the partial progress is safe because every step is idempotent.
                _logger.LogError(ex, "Audit cleanup run {RunId} failed", id);
                await _repo.FailRunAsync(id, ex.Message.Length <= 500 ? ex.Message : ex.Message[..500], _clock.UtcNow, ct);
            }
        }
        return executed;
    }

    // ---------------- helpers ----------------

    private static async Task<int> DrainAsync(Func<Task<int>> step, int batch, CancellationToken ct)
    {
        var total = 0;
        for (var i = 0; i < AuditRetentionRules.MaxBatchesPerCategory; i++)
        {
            ct.ThrowIfCancellationRequested();
            var n = await step();
            total += n;
            if (n < batch)
            {
                break;
            }
        }
        return total;
    }

    private async Task RequireWebsiteAsync(Guid organizationId, Guid? websiteId, CancellationToken ct)
    {
        if (websiteId is { } w)
        {
            _ = await _websites.GetAsync(organizationId, w, ct) ?? throw new NotFoundException("Website", w);
        }
    }

    /// <summary>The plan's audit_retention_days limit (null = unlimited); throws when the feature is disabled on the plan.</summary>
    private async Task<long?> PlanMaxDaysAsync(Guid organizationId, CancellationToken ct)
    {
        var snapshot = await _entitlements.GetSnapshotAsync(organizationId, ct);
        var item = snapshot.Items.FirstOrDefault(i => string.Equals(i.FeatureCode, FeatureCodes.AuditRetentionDays, StringComparison.OrdinalIgnoreCase));
        if (item is { Enabled: false })
        {
            throw new EntitlementException(FeatureCodes.AuditRetentionDays, null, 0, "Audit retention settings are not included in your plan.");
        }
        return item?.Limit;
    }

    private async Task<(RetentionPolicyValues Values, string Source, RetentionPolicyRow? Row)> EffectiveAsync(Guid organizationId, Guid? websiteId, long? planMax, CancellationToken ct)
    {
        if (websiteId is not null)
        {
            var own = await _repo.GetPolicyAsync(organizationId, websiteId, ct);
            if (own is not null)
            {
                return (own.ToValues(), AuditRetentionRules.SourceWebsite, own);
            }
        }

        var org = await _repo.GetPolicyAsync(organizationId, null, ct);
        if (org is not null)
        {
            return (org.ToValues(), AuditRetentionRules.SourceOrganization, org);
        }

        // Plan default: keep as long as the plan allows (capped), page data for a month; nothing is deleted until cleanup is enabled.
        var days = (int)Math.Min(planMax ?? 365, 365);
        return (new RetentionPolicyValues(days, Math.Min(AuditRetentionRules.DefaultPageDataDays, days), days, false), AuditRetentionRules.SourcePlanDefault, null);
    }

    private static AuditRetentionPolicyDto ToDto(RetentionPolicyValues v, string source, RetentionPolicyRow? row, Guid? websiteId, long? planMax) => new(
        row?.Id, websiteId, source, v.SnapshotRetentionDays, v.PageDataRetentionDays, v.ComparisonRetentionDays, v.AutoCleanupEnabled, planMax,
        AuditRetentionRules.MinSnapshotDays, AuditRetentionRules.MinPageDataDays, AuditRetentionRules.MinComparisonDays, row?.UpdatedAt, row?.UpdatedBy);

    private static CleanupRunDto ToDto(CleanupRunRow r) => new(r.Id, r.WebsiteId, r.Status, r.AttemptCount, r.StartedAt, r.CompletedAt,
        r.PagePurged, r.ComparisonsDeleted, r.SnapshotsArchived, r.Error);
}
