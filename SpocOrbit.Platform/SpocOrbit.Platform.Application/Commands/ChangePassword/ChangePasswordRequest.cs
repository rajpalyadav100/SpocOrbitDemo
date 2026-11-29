using SpocOrbit.Platform.Application.Models.BaseResponse;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.ChangePassword;

/// <summary>UTH-001: changes the signed-in user's password. The target account always comes from the authenticated principal.</summary>
public class ChangePasswordRequest : IRequest<ApiResponse<object?>>
{
    public string CurrentPassword { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;
    public string ConfirmPassword { get; set; } = string.Empty;
}
