namespace SpocOrbit.Platform.Domain.Abstractions;

/// <summary>Marker for a persistable aggregate/entity with a strongly typed key.</summary>
public interface IEntity<TKey>
{
    TKey Id { get; }
}
