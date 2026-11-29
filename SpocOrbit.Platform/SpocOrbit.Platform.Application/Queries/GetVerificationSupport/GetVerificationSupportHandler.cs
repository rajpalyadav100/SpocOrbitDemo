using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Verification;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetVerificationSupport;

public class GetVerificationSupportHandler : IRequestHandler<GetVerificationSupportRequest, ApiResponse<VerificationSupportDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetVerificationSupportHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<VerificationSupportDto>> Handle(GetVerificationSupportRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.VerificationService
            .GetSupportAsync(_currentUser.OrganizationId, request.Source, request.FindingId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<VerificationSupportDto>.Ok(result);
    }
}
