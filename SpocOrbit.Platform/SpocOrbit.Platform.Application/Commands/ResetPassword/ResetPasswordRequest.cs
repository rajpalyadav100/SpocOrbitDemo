using SpocOrbit.Platform.Application.Models.BaseResponse;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.ResetPassword;

/// <summary>UTH-001: sets a new password using the single-use token from the reset email.</summary>
public class ResetPasswordRequest : IRequest<ApiResponse<object?>>
{
    public string Token { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;
    public string ConfirmPassword { get; set; } = string.Empty;
}
