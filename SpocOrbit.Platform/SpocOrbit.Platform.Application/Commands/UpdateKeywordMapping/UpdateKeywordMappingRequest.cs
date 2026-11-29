using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Keywords;

namespace SpocOrbit.Platform.Application.Commands.UpdateKeywordMapping;

/// <summary>BE-ON-010.1: changes the keyword, role (primary/secondary) and/or search intent of a mapping. Omitted fields are unchanged; the change is audited in the mapping history.</summary>
public class UpdateKeywordMappingRequest : IRequest<ApiResponse<KeywordPageMappingDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid MappingId { get; set; }
    public string? Keyword { get; set; }
    public string? MappingType { get; set; }
    public string? SearchIntent { get; set; }
}
