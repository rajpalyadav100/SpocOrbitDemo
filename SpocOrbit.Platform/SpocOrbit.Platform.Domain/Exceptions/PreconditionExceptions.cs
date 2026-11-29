namespace SpocOrbit.Platform.Domain.Exceptions;

/// <summary>The caller's <c>If-Match</c> value no longer matches the stored version — someone else changed the
/// resource first (maps to HTTP 412).</summary>
public sealed class PreconditionFailedException : DomainException
{
    public PreconditionFailedException(string message) : base(message) { }
}

/// <summary>An update was attempted without the required <c>If-Match</c> header (maps to HTTP 428).</summary>
public sealed class PreconditionRequiredException : DomainException
{
    public PreconditionRequiredException(string message) : base(message) { }
}
