namespace SpocOrbit.Platform.Domain.Exceptions;

/// <summary>Base type for all deliberate, expected domain/application failures.</summary>
public abstract class DomainException : Exception
{
    protected DomainException(string message) : base(message) { }
    protected DomainException(string message, Exception inner) : base(message, inner) { }
}
