namespace SpocOrbit.Platform.Domain.Exceptions;

/// <summary>Request conflicts with current state, e.g. duplicate (maps to HTTP 409).</summary>
public sealed class ConflictException : DomainException
{
    public ConflictException(string message) : base(message) { }
}
