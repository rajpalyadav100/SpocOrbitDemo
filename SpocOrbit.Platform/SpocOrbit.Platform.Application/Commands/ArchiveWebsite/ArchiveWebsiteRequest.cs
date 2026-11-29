using SpocOrbit.Platform.Application.Models.BaseResponse;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.ArchiveWebsite;

public class ArchiveWebsiteRequest : IRequest<ApiResponse<object?>>
{
    public Guid WebsiteId { get; set; }
}
