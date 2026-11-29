namespace SpocOrbit.Platform.Domain.Exceptions;

/// <summary>Authentication failed or is required (maps to HTTP 401).</summary>
public sealed class UnauthorizedException : DomainException
{
    public UnauthorizedException(string message = "Authentication is required.") : base(message) { }
}
