using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;

namespace SpocOrbit.Platform.Application.Commands.ArchiveKeywordMapping;

/// <summary>BE-ON-010.1: archives a mapping (kept for history, never hard-deleted). Idempotent.</summary>
public class ArchiveKeywordMappingRequest : IRequest<ApiResponse<bool>>
{
    public Guid WebsiteId { get; set; }
    public Guid MappingId { get; set; }
}
