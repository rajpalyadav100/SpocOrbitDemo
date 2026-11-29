using Microsoft.AspNetCore.Mvc;
using SpocOrbit.Platform.Application.Models.Metadata;

namespace SpocOrbit.Platform.WebApi.Results;

/// <summary>DG-ON-005: streams a prepared CSV to the response body. Ownership and filters were validated before this result is created, so
/// failures surface as the normal error envelope; the rows themselves are written in batches and never buffered as one dataset.</summary>
public sealed class CsvStreamResult : IActionResult
{
    private readonly string _fileName;
    private readonly Func<Stream, CancellationToken, Task> _write;

    public CsvStreamResult(MetadataExportDto export) : this(export.FileName, export.WriteAsync)
    {
    }

    /// <summary>DG-ON-006: any prepared CSV (for example <see cref="SpocOrbit.Platform.Application.Models.Content.ContentExportDto"/>).</summary>
    public CsvStreamResult(string fileName, Func<Stream, CancellationToken, Task> write)
    {
        _fileName = fileName;
        _write = write;
    }

    public async Task ExecuteResultAsync(ActionContext context)
    {
        var response = context.HttpContext.Response;
        response.StatusCode = StatusCodes.Status200OK;
        response.ContentType = "text/csv; charset=utf-8";
        response.Headers.ContentDisposition = $"attachment; filename=\"{_fileName}\"";
        response.Headers.CacheControl = "no-store";
        await _write(response.Body, context.HttpContext.RequestAborted).ConfigureAwait(false);
    }
}
