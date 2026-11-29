using MediatR;
using SpocOrbit.Platform.Application.Models.Recommendations;

namespace SpocOrbit.Platform.Application.Queries.ExportRecommendations;

/// <summary>BE-ON-011.2: CSV of the recommendations matching the list filters (capped at 5,000 rows). Text cells are neutralized against spreadsheet formula injection.</summary>
public class ExportRecommendationsRequest : IRequest<RecommendationExportDto>
{
    public Guid WebsiteId { get; set; }
    public Guid? AuditId { get; set; }
    public string? Search { get; set; }
    public string? Type { get; set; }
    public string? Priority { get; set; }
    public string? Status { get; set; }
    public string? Source { get; set; }
    public DateTimeOffset? DateFrom { get; set; }
    public DateTimeOffset? DateTo { get; set; }
    /// <summary>GAP-31: only recommendations carrying this tag (case-insensitive exact match).</summary>
    public string? Tag { get; set; }
}
