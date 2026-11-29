namespace SpocOrbit.Platform.Domain.Enum;

public enum VerificationOutcome
{
    Success = 0,
    TokenNotFound = 1,
    Expired = 2,
    FetchError = 3
}
