using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Cms;

namespace SpocOrbit.Platform.Application.Commands.RollbackCmsChange;

/// <summary>BE-ON-015.12: rolls an applied change back to its recorded before value when the CMS supports it and the live value is still the one this application wrote.</summary>
public class RollbackCmsChangeRequest : IRequest<ApiResponse<CmsChangeDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid ChangeId { get; set; }
    public bool Confirmed { get; set; }
}
