namespace SpocOrbit.Platform.Domain.Abstractions;

/// <summary>Standard audit columns applied to every foundation table.</summary>
public interface IAuditableEntity
{
    DateTimeOffset CreatedAt { get; set; }
    DateTimeOffset UpdatedAt { get; set; }
}
