using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Cms;

namespace SpocOrbit.Platform.Application.Queries.ListCmsProviders;

/// <summary>BE-ON-015.1: lists the CMS providers registered in the integration framework with their capabilities.</summary>
public class ListCmsProvidersRequest : IRequest<ApiResponse<IReadOnlyList<CmsProviderDto>>>
{

}
