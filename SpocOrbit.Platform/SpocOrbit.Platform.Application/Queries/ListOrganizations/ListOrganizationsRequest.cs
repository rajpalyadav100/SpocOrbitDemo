using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Organizations;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.ListOrganizations;

/// <summary>Lists the workspaces the current user belongs to.</summary>
public class ListOrganizationsRequest : IRequest<ApiResponse<IReadOnlyList<OrganizationSummary>>>
{
}
