namespace SpocOrbit.Platform.Domain.Exceptions;

/// <summary>BE-FIX-BILL-001: a billing failure that needs a stable error code and its own HTTP status
/// (403 owner required, 409 not an upgrade, 422 plan not purchasable, 503 provider down, ...).
/// <c>ExceptionMiddleware</c> puts <see cref="Code"/> (and <see cref="Extra"/>) in the envelope's <c>Errors</c>.</summary>
public sealed class BillingException : DomainException
{
    public int StatusCode { get; }
    public string Code { get; }
    public IReadOnlyDictionary<string, string[]>? Extra { get; }

    public BillingException(int statusCode, string code, string message, IReadOnlyDictionary<string, string[]>? extra = null)
        : base(message)
    {
        StatusCode = statusCode;
        Code = code;
        Extra = extra;
    }
}
