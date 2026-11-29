using SpocOrbit.Platform.Domain.Entities;

namespace SpocOrbit.Platform.Domain.Entities.Identity;

/// <summary>A tenant workspace. Root of tenant isolation across the whole platform.</summary>
public sealed class Organization : AuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
}
