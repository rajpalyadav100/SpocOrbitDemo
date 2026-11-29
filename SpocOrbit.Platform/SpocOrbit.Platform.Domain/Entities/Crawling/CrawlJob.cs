using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Entities;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Domain.Entities.Crawling;

public sealed class CrawlJob : AuditableEntity, ITenantOwned
{
    public Guid WebsiteId { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid? ScheduleId { get; set; }
    public CrawlJobStatus Status { get; set; } = CrawlJobStatus.Pending;
    public string? IdempotencyKey { get; set; }
    public DateTimeOffset RequestedAt { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public int PagesCrawled { get; set; }
    public string? Error { get; set; }

    // ---- DG-ON-002 run metadata ----
    public Guid? AuditConfigurationId { get; set; }
    public string? CrawlSourceSummary { get; set; }
    public string? RuleSetVersion { get; set; }
    /// <summary>JSON snapshot of the effective limits, sources and seed URLs the run was created with.</summary>
    public string? OptionsJson { get; set; }
}
