using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Seo.Reports;

/// <summary>DG-ON-014: rough generation times shown while a report or export is queued ("estimated time"). A heuristic on what is generated, not a promise.</summary>
public static class OnPageReportEstimates
{
    /// <summary>Each selected section is aggregated from its analysis; a PDF adds the browser rendering.</summary>
    public static int ReportSeconds(int sectionCount, bool pdf) => 15 + 10 * Math.Max(1, sectionCount) + (pdf ? 20 : 0);

    public static int ExportSeconds(OnPageExportDataset dataset, bool pdf) => pdf ? 45 : dataset == OnPageExportDataset.IssuesAndPages ? 25 : 15;
}
