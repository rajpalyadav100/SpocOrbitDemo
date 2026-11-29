using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Entities;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Domain.Entities.Crawling;

public sealed class CrawlSchedule : AuditableEntity, ITenantOwned
{
    public Guid WebsiteId { get; set; }
    public Guid OrganizationId { get; set; }
    public CrawlFrequency Frequency { get; set; } = CrawlFrequency.Manual;
    public bool Enabled { get; set; } = true;
    public DateTimeOffset? NextRunAt { get; set; }
    public DateTimeOffset? LastRunAt { get; set; }
}
