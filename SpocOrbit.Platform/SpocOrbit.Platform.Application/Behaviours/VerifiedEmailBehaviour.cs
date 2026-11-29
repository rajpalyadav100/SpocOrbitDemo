using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Exceptions;
using MediatR;

namespace SpocOrbit.Platform.Application.Behaviours;

/// <summary>
/// AUTH-002: central verified-email policy. For requests marked <see cref="IRequiresVerifiedEmail"/> the caller's verification state is read
/// from the database (not the JWT), so a fresh verification takes effect immediately. Unverified callers get
/// <see cref="EmailVerificationRequiredException"/> (HTTP 403, <c>AUTH.EMAIL_NOT_VERIFIED</c>). Unmarked requests pass straight through.
/// </summary>
public sealed class VerifiedEmailBehaviour<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly ICurrentUser _currentUser;
    private readonly IAuthService _authService;

    public VerifiedEmailBehaviour(ICurrentUser currentUser, IAuthService authService)
    {
        _currentUser = currentUser;
        _authService = authService;
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        // Unauthenticated callers are rejected by [Authorize] before reaching the pipeline; nothing to decide here.
        if (request is IRequiresVerifiedEmail && _currentUser.IsAuthenticated &&
            !await _authService.IsEmailVerifiedAsync(_currentUser.UserId, cancellationToken).ConfigureAwait(false))
        {
            throw new EmailVerificationRequiredException();
        }

        return await next().ConfigureAwait(false);
    }
}
