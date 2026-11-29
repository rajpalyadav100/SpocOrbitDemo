namespace SpocOrbit.Platform.Domain.Exceptions;

/// <summary>A read exceeded its time budget (e.g. a Problem Dashboard query hit its command timeout)
/// and the caller should retry with narrower filters later (maps to HTTP 503).</summary>
public sealed class ServiceBusyException : DomainException
{
    public ServiceBusyException(string message) : base(message) { }
}
