using SpocOrbit.Platform.Application.Models.OnPageReports;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>DG-ON-014 F1.3/F1.4: builds the report data model from the existing On-Page services, pinned to the report's audit. Never substitutes current data for the audit.</summary>
public interface IOnPageReportDataService
{
    /// <summary>Builds every selected section (a failing section is reported as Unavailable, not thrown).</summary>
    Task<OnPageReportDataDto> BuildAsync(OnPageReportRow report, OnPageReportStoredConfig config, CancellationToken ct = default);

    Task<OnPageReportSectionDto> BuildSectionAsync(OnPageReportRow report, OnPageReportStoredConfig config, OnPageReportSection section, CancellationToken ct = default);

    /// <summary>DG-ON-014 F2: the data of one export (PDF summary over all selected sections, or exactly one CSV dataset), up to <paramref name="maxRows"/> rows per table.
    /// Defaults to unsupported so existing fakes keep compiling.</summary>
    Task<OnPageReportDataDto> BuildForExportAsync(OnPageReportRow report, OnPageReportStoredConfig config, OnPageExportDataset dataset, int maxRows, CancellationToken ct = default) =>
        throw new NotSupportedException("This data service does not build export data.");
}
