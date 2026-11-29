namespace SpocOrbit.Platform.Domain.Exceptions;

/// <summary>Requested resource does not exist (maps to HTTP 404).</summary>
public sealed class NotFoundException : DomainException
{
    public NotFoundException(string message) : base(message) { }

    public NotFoundException(string entity, object key)
        : base($"{entity} with key '{key}' was not found.") { }
}
