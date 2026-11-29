using SpocOrbit.Platform.Application.Models.Auth;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.CreateOrganization;

/// <summary>Creates a workspace (caller becomes Owner) and issues a session scoped to it.</summary>
public class CreateOrganizationRequest : IRequest<ApiResponse<AuthResult>>
{
    public string Name { get; set; } = string.Empty;
    public string? Ip { get; set; }
}
