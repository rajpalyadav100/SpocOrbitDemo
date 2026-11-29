using SpocOrbit.Platform.Application.Models.Auth;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.ValidateResetToken;

/// <summary>UTH-001: checks a reset token before the new-password form is shown. Does not consume the token.</summary>
public class ValidateResetTokenRequest : IRequest<ApiResponse<ResetTokenStatus>>
{
    public string Token { get; set; } = string.Empty;
}
