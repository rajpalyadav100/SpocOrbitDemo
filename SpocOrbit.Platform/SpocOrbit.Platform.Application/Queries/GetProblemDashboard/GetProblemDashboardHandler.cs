using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Problems;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetProblemDashboard;

public class GetProblemDashboardHandler : IRequestHandler<GetProblemDashboardRequest, ApiResponse<ProblemDashboardResponse>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetProblemDashboardHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<ProblemDashboardResponse>> Handle(GetProblemDashboardRequest request, CancellationToken cancellationToken)
    {
        var filters = request.ToFilters(request.Sort);
        var page = new PageRequest { Page = request.Page, PageSize = request.PageSize };

        // OrganizationId always comes from the authenticated caller, never from the request body/query —
        // a client can't ask for another tenant's dashboard by changing a parameter.
        var result = await _serviceContainer.ProblemService
            .GetDashboardAsync(_currentUser.OrganizationId, filters, page, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<ProblemDashboardResponse>.Ok(result);
    }
}
