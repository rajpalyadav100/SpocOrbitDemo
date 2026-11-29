using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Entities;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Domain.Entities.Websites;

/// <summary>A monitored website belonging to one organization (tenant-owned).</summary>
public sealed class Website : AuditableEntity, ITenantOwned
{
    public Guid OrganizationId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public WebsiteStatus Status { get; set; } = WebsiteStatus.Active;
    public WebsiteVerificationStatus VerificationStatus { get; set; } = WebsiteVerificationStatus.Pending;
    public WebsiteRenderMode RenderMode { get; set; } = WebsiteRenderMode.Http;
}
