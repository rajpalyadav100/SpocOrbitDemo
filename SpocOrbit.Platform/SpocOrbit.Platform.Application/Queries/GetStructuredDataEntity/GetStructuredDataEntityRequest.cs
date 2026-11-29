using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.StructuredData;

namespace SpocOrbit.Platform.Application.Queries.GetStructuredDataEntity;

/// <summary>BE-ON-009: one detected schema entity with normalized and raw data, parsing result, property-level validation and validator version.</summary>
public class GetStructuredDataEntityRequest : IRequest<ApiResponse<StructuredDataEntityDetailDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
    public Guid EntityId { get; set; }
}
