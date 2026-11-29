using SpocOrbit.Platform.Application.Models.Auth;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.SelectOrganization;

/// <summary>Switches the active workspace; verifies membership and re-issues the session.</summary>
public class SelectOrganizationRequest : IRequest<ApiResponse<AuthResult>>
{
    public Guid OrganizationId { get; set; }
    public string? Ip { get; set; }
}
