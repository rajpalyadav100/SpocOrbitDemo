using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Seo;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.GenerateSeoCopySuggestion;

/// <summary>User asked for an AI-written, page-specific title/meta description suggestion for a finding.</summary>
public class GenerateSeoCopySuggestionRequest : IRequest<ApiResponse<SeoCopySuggestionDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid FindingId { get; set; }
}
