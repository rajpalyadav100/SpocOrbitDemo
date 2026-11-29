using SpocOrbit.Platform.Application.Models.BaseResponse;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.ResendVerification;

/// <summary>AUTH-002: requests a new verification link for an email address. The response is identical whether or not the account exists or is verified.</summary>
public class ResendVerificationRequest : IRequest<ApiResponse<object?>>
{
    public string Email { get; set; } = string.Empty;
}
