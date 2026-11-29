using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Websites;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.VerifyWebsite;

public class VerifyWebsiteRequest : IRequest<ApiResponse<VerificationStatusDto>>
{
    public Guid WebsiteId { get; set; }
}
