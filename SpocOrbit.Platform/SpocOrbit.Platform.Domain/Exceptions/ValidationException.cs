namespace SpocOrbit.Platform.Domain.Exceptions;

/// <summary>One or more validation rules failed (maps to HTTP 422).</summary>
public sealed class ValidationException : DomainException
{
    public IReadOnlyDictionary<string, string[]> Errors { get; }

    public ValidationException(IReadOnlyDictionary<string, string[]> errors)
        : base("One or more validation errors occurred.")
    {
        Errors = errors;
    }
}
