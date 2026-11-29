using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>
/// DG-ON-014: "notify me when ready" for reports and exports, and sharing a report with teammates. Emails reuse <c>IEmailSender</c> and the existing
/// <c>report_deliveries</c> records (dedupe + delivery status). The finished-notifications never throw into report generation.
/// </summary>
public interface IOnPageReportNotifier
{
    /// <summary>Tells the requester that the report is ready (or failed), when their email preference allows it. One email per report.</summary>
    Task NotifyReportFinishedAsync(Guid organizationId, Guid websiteId, Guid reportId, string reportName, Guid requestedBy, bool succeeded, CancellationToken ct = default);

    /// <summary>Tells the requester that the export is ready (or failed). One email per export.</summary>
    Task NotifyExportFinishedAsync(Guid organizationId, Guid websiteId, Guid exportId, string exportName, Guid requestedBy, bool succeeded, CancellationToken ct = default);

    /// <summary>Emails a link to a completed report to teammates. Recipients must be members of the caller's organization; there is no public link.</summary>
    Task<OnPageReportShareResultDto> ShareAsync(Guid organizationId, Guid userId, Guid reportId, OnPageReportShareInput input, CancellationToken ct = default);
}
