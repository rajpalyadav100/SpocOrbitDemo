using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Keywords;

namespace SpocOrbit.Platform.Application.Commands.CreateKeywordMapping;

/// <summary>BE-ON-010.1: assigns a primary or secondary keyword to a page of the website. Reuses the organization's keyword library; 409 when the page already has an active primary or the same active keyword.</summary>
public class CreateKeywordMappingRequest : IRequest<ApiResponse<KeywordPageMappingDto>>
{
    public Guid WebsiteId { get; set; }
    public string PageUrl { get; set; } = string.Empty;
    public string Keyword { get; set; } = string.Empty;
    public string MappingType { get; set; } = string.Empty;
    public string? Source { get; set; }
    public string? SearchIntent { get; set; }
}
