using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Domain.Entities;

/// <summary>Base class supplying an Id and audit timestamps for foundation entities.</summary>
public abstract class AuditableEntity : IEntity<Guid>, IAuditableEntity
{
    public Guid Id { get; protected set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
