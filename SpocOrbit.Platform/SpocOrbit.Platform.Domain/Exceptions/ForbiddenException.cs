namespace SpocOrbit.Platform.Domain.Exceptions;

/// <summary>Authenticated caller lacks permission for the resource (maps to HTTP 403).</summary>
public sealed class ForbiddenException : DomainException
{
    public ForbiddenException(string message = "You do not have access to this resource.")
        : base(message) { }
}
