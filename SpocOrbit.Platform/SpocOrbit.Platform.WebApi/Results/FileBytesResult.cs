using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.WebApi.Results;

/// <summary>
/// DG-ON-014 F2.7: returns an already-authorized stored file as an attachment. Authorization and expiry were checked before this result is created; the response is never
/// cached, never sniffed and never exposes a storage path (the name is the generated file name, sent as ASCII plus the RFC 5987 form).
/// </summary>
public sealed class FileBytesResult : IActionResult
{
    private readonly OnPageExportDownload _file;

    public FileBytesResult(OnPageExportDownload file) => _file = file;

    public async Task ExecuteResultAsync(ActionContext context)
    {
        var response = context.HttpContext.Response;
        var ascii = new string(_file.FileName.Select(c => c is >= ' ' and <= '~' and not '"' and not '\\' ? c : '_').ToArray());
        response.StatusCode = StatusCodes.Status200OK;
        response.ContentType = _file.ContentType;
        response.ContentLength = _file.Bytes.LongLength;
        response.Headers.ContentDisposition = new ContentDispositionHeaderValue("attachment") { FileName = ascii, FileNameStar = _file.FileName }.ToString();
        response.Headers.CacheControl = "no-store";
        response.Headers["X-Content-Type-Options"] = "nosniff";
        await response.Body.WriteAsync(_file.Bytes, context.HttpContext.RequestAborted).ConfigureAwait(false);
    }
}
