namespace SpocOrbit.Platform.Domain.Exceptions;

/// <summary>
/// Thrown when an action would exceed the organization's plan entitlement for a feature.
/// Surfaced as HTTP 402 (Payment Required) with an "upgrade required" payload.
/// </summary>
public sealed class EntitlementException : DomainException
{
    public string FeatureCode { get; }
    public long? Limit { get; }
    public long Used { get; }

    public EntitlementException(string featureCode, long? limit, long used, string message)
        : base(message)
    {
        FeatureCode = featureCode;
        Limit = limit;
        Used = used;
    }
}
