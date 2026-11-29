using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Websites;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetVerificationStatus;

public class GetVerificationStatusRequest : IRequest<ApiResponse<VerificationStatusDto>>
{
    public Guid WebsiteId { get; set; }
}
