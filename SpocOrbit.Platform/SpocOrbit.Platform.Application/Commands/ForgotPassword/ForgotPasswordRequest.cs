using SpocOrbit.Platform.Application.Models.BaseResponse;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.ForgotPassword;

/// <summary>UTH-001: requests a password reset link for an email address. The response is identical whether or not the account exists.</summary>
public class ForgotPasswordRequest : IRequest<ApiResponse<object?>>
{
    public string Email { get; set; } = string.Empty;
}
