using MediatR;
using SpocOrbit.Platform.Application.Models.LinksImages;

namespace SpocOrbit.Platform.Application.Queries.ExportLinksImages;

/// <summary>DG-ON-007: streams a CSV of the audit's issues (<c>scope=issues</c>, default), links (<c>links</c>) or images (<c>images</c>) with the same filters as the lists.</summary>
public class ExportLinksImagesRequest : IRequest<LinksImagesExportDto>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
    public string Scope { get; set; } = LinksImagesExportScopes.Issues;

    // shared / issue filters
    public string? Search { get; set; }
    public string? Type { get; set; }
    public string? Status { get; set; }
    public string? Severity { get; set; }
    public string? Category { get; set; }
    public string? RuleCode { get; set; }

    // link filters (Status above doubles as the HTTP status filter for scope=links)
    public string? LinkType { get; set; }
    public bool? Redirecting { get; set; }

    // image filters
    public string? AltStatus { get; set; }
    public string? Format { get; set; }
    public long? MinBytes { get; set; }
    public long? MaxBytes { get; set; }
    public string? ValidationStatus { get; set; }
    public string? Issue { get; set; }
}
