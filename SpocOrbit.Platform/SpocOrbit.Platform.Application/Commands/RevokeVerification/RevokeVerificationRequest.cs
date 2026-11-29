using SpocOrbit.Platform.Application.Models.BaseResponse;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.RevokeVerification;

public class RevokeVerificationRequest : IRequest<ApiResponse<object?>>
{
    public Guid WebsiteId { get; set; }
}
