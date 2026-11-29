using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Websites;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.IssueVerificationToken;

public class IssueVerificationTokenHandler : IRequestHandler<IssueVerificationTokenRequest, ApiResponse<VerificationChallenge>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public IssueVerificationTokenHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<VerificationChallenge>> Handle(IssueVerificationTokenRequest request, CancellationToken cancellationToken)
    {
        var challenge = await _serviceContainer.WebsiteVerificationService
            .IssueTokenAsync(_currentUser.OrganizationId, request.WebsiteId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<VerificationChallenge>.Ok(challenge, "Verification token issued.");
    }
}
