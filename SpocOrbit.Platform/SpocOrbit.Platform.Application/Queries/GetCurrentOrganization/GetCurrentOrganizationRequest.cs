using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Organizations;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetCurrentOrganization;

/// <summary>Returns the caller's active workspace details.</summary>
public class GetCurrentOrganizationRequest : IRequest<ApiResponse<OrganizationDetail>>
{
}
