using SpocOrbit.Platform.Application.Models.BaseResponse;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.DeleteWebsite;

public class DeleteWebsiteRequest : IRequest<ApiResponse<object?>>
{
    public Guid WebsiteId { get; set; }
}
