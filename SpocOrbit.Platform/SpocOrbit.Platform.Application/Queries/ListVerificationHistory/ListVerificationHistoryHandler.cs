using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Verification;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.ListVerificationHistory;

public class ListVerificationHistoryHandler : IRequestHandler<ListVerificationHistoryRequest, ApiResponse<PagedResult<VerificationRunDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListVerificationHistoryHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<VerificationRunDto>>> Handle(ListVerificationHistoryRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.VerificationService
            .ListHistoryAsync(_currentUser.OrganizationId, request.Source, request.FindingId,
                new PageRequest { Page = request.Page, PageSize = request.PageSize }, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PagedResult<VerificationRunDto>>.Ok(result);
    }
}
