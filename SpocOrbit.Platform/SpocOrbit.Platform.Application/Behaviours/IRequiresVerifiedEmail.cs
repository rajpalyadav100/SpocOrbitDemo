namespace SpocOrbit.Platform.Application.Behaviours;

/// <summary>AUTH-002: marker for MediatR requests that only a verified-email account may send. The product-approved list is kept in
/// AUTH-002-BE-NOTES.md (currently CreateWebsite and CreateCrawlJob); enforcement is in <see cref="VerifiedEmailBehaviour{TRequest,TResponse}"/>.</summary>
public interface IRequiresVerifiedEmail
{
}
