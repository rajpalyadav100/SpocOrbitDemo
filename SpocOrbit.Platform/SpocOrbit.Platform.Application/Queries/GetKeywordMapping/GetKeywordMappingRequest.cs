using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Keywords;

namespace SpocOrbit.Platform.Application.Queries.GetKeywordMapping;

/// <summary>BE-ON-010.1: the page (primary and secondary keywords, metrics) that a mapping belongs to. 404 for another tenant's or website's mapping.</summary>
public class GetKeywordMappingRequest : IRequest<ApiResponse<KeywordPageMappingDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid MappingId { get; set; }
}
