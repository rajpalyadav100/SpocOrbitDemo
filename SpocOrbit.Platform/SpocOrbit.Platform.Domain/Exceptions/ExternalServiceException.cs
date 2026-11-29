namespace SpocOrbit.Platform.Domain.Exceptions;

/// <summary>A dependency this app calls out to (e.g. the AI copy assistant) failed or is
/// unavailable/misconfigured (maps to HTTP 502).</summary>
public sealed class ExternalServiceException : DomainException
{
    public ExternalServiceException(string message) : base(message) { }
}
