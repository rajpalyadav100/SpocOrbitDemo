namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>DG-ON-014: renders a self-contained HTML document (no external resources) to PDF bytes. May throw on browser failure; the report service marks the report Failed.</summary>
public interface IReportPdfRenderer
{
    Task<byte[]> RenderAsync(string html, CancellationToken ct = default);
}
