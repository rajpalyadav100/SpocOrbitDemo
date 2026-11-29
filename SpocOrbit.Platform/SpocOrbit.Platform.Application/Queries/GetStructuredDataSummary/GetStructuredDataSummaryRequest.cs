using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.StructuredData;

namespace SpocOrbit.Platform.Application.Queries.GetStructuredDataSummary;

/// <summary>BE-ON-009: structured data dashboard of an audit (entity and validation totals, schema type distribution, validator version summary; NotEvaluated when the audit has no analysis).</summary>
public class GetStructuredDataSummaryRequest : IRequest<ApiResponse<StructuredDataSummaryDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
}
