using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Commands.RetryOnPageExport;

/// <summary>DG-ON-014 F2.10: queues a new export from a failed one.</summary>
public class RetryOnPageExportRequest : IRequest<ApiResponse<OnPageExportDto>>
{
    public Guid ExportId { get; set; }
}
