using System.Globalization;
using System.Net;
using System.Text;
using SpocOrbit.Platform.Application.Models.OnPageReports;
using SpocOrbit.Platform.Application.Seo.Recommendations;

namespace SpocOrbit.Platform.Application.Seo.Reports;

/// <summary>
/// DG-ON-014 F1.5: turns the single report data model into the file formats (CSV and a self-contained HTML document the PDF renderer prints).
/// Both formats are built from the same tables, so they can never disagree. Missing values print as "Unavailable", never 0; CSV cells reuse
/// <see cref="RecommendationContract.CsvCell"/> (quoting and formula neutralization).
/// </summary>
public static class OnPageReportWriter
{
    public const string Missing = "Unavailable";

    /// <summary>Product branding of the report templates (the app's navy / cyan tokens and "SO" mark); inline so the PDF needs no outbound request.</summary>
    internal const string BrandName = "SpocOrbit";
    private const string BrandMark =
        "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 64 64\" role=\"img\" aria-label=\"SpocOrbit\"><rect width=\"64\" height=\"64\" rx=\"14\" fill=\"#159fd8\"/>" +
        "<text x=\"32\" y=\"43\" text-anchor=\"middle\" font-family=\"Arial, sans-serif\" font-size=\"30\" font-weight=\"700\" fill=\"#ffffff\">SO</text></svg>";

    private sealed record Table(string Title, string[] Headers, List<string?[]> Rows);

    public static string ToCsv(OnPageReportDataDto report) => ToCsvCore(report, null);

    /// <summary>DG-ON-014 F2.2: one CSV dataset (the report data holds exactly that section). Same escaping, UTF-8 BOM and headers as <see cref="ToCsv"/>.</summary>
    public static string ToDatasetCsv(OnPageReportDataDto report, string datasetKey) => ToCsvCore(report, datasetKey);

    private static string ToCsvCore(OnPageReportDataDto report, string? datasetKey)
    {
        var sb = new StringBuilder();
        sb.Append('﻿');
        Line(sb, "Report", report.Name);
        if (datasetKey is not null) Line(sb, "Dataset", datasetKey);
        Line(sb, "Type", report.ReportType);
        Line(sb, "Website", report.WebsiteUrl);
        Line(sb, "Audit", report.Audit.AuditName);
        Line(sb, "Audit date", report.Audit.AuditDate.ToString("u", CultureInfo.InvariantCulture));
        Line(sb, "Crawl scope", report.Audit.CrawlScope);
        Line(sb, "Rule-set version", report.Audit.RuleSetVersion);
        Line(sb, "Partial data", report.IsPartial ? "Yes" : "No");

        foreach (var section in report.Sections)
        {
            sb.Append("\r\n");
            Line(sb, "Section", section.Name, section.Status, section.Reason);
            foreach (var table in Tables(section))
            {
                Line(sb, table.Title);
                Line(sb, table.Headers);
                foreach (var row in table.Rows) Line(sb, row.Select(c => c ?? Missing).ToArray());
            }
        }
        return sb.ToString();
    }

    public static string ToHtml(OnPageReportDataDto report) => BuildHtml(report, null, null);

    /// <summary>DG-ON-014 F2.1: the PDF executive summary: branding, audit context, every selected section with at most <paramref name="rowsPerTable"/> rows per table.</summary>
    public static string ToExecutiveSummaryHtml(OnPageReportDataDto report, int rowsPerTable) => BuildHtml(report, Math.Max(1, rowsPerTable), "Executive summary");

    private static string BuildHtml(OnPageReportDataDto report, int? maxRows, string? subtitle)
    {
        static string E(string? v) => WebUtility.HtmlEncode(v ?? string.Empty);
        var sb = new StringBuilder();
        sb.Append("<!doctype html><html><head><meta charset=\"utf-8\"><title>").Append(E(report.Name)).Append("</title><style>")
          .Append("body{font-family:Arial,Helvetica,sans-serif;font-size:11px;color:#1f2937;margin:24px}h1{font-size:20px}h2{font-size:15px;margin-top:22px;border-bottom:1px solid #d1d5db}")
          .Append("h3{font-size:12px;margin:12px 0 4px}table{border-collapse:collapse;width:100%;margin-bottom:8px}th,td{border:1px solid #d1d5db;padding:3px 5px;text-align:left;word-break:break-word}")
          .Append("th{background:#eaf4fa}.note{color:#92400e}.meta td{border:none;padding:1px 8px 1px 0}")
          .Append(".brand{display:flex;align-items:center;gap:10px;background:#133551;color:#fff;padding:10px 14px;border-radius:6px;margin-bottom:14px}")
          .Append(".brand span{color:#9fd8ef;font-size:11px}.brand svg{width:34px;height:34px}h2{border-bottom-color:#159fd8}")
          .Append("</style></head><body>");
        sb.Append("<div class=\"brand\">").Append(BrandMark).Append("<div><b>").Append(BrandName).Append("</b><br><span>On-Page SEO ")
          .Append(E(subtitle ?? "report")).Append("</span></div></div>");
        sb.Append("<h1>").Append(E(report.Name)).Append("</h1><table class=\"meta\">");
        Meta(sb, "Website", report.WebsiteUrl);
        Meta(sb, "Audit", $"{report.Audit.AuditName} ({report.Audit.AuditDate:u})");
        Meta(sb, "Crawl scope", report.Audit.CrawlScope);
        Meta(sb, "Rule-set version", report.Audit.RuleSetVersion);
        Meta(sb, "Generated", report.GeneratedAt.ToString("u", CultureInfo.InvariantCulture));
        sb.Append("</table>");
        if (report.IsPartial) sb.Append("<p class=\"note\">Some sections are partial or unavailable; see the notes below.</p>");

        foreach (var section in report.Sections)
        {
            sb.Append("<h2>").Append(E(section.Name)).Append(" &mdash; ").Append(E(section.Status)).Append("</h2>");
            if (section.Reason is not null) sb.Append("<p class=\"note\">").Append(E(section.Reason)).Append("</p>");
            foreach (var table in Tables(section))
            {
                sb.Append("<h3>").Append(E(table.Title)).Append("</h3><table><tr>");
                foreach (var h in table.Headers) sb.Append("<th>").Append(E(h)).Append("</th>");
                sb.Append("</tr>");
                foreach (var row in table.Rows.Take(maxRows ?? int.MaxValue))
                {
                    sb.Append("<tr>");
                    foreach (var cell in row) sb.Append("<td>").Append(E(cell ?? Missing)).Append("</td>");
                    sb.Append("</tr>");
                }
                sb.Append("</table>");
                if (maxRows is { } limit && table.Rows.Count > limit)
                {
                    sb.Append("<p class=\"note\">Showing ").Append(limit).Append(" of ").Append(table.Rows.Count).Append(" rows. The full data is available as a CSV export.</p>");
                }
            }
        }
        return sb.Append("</body></html>").ToString();
    }

    private static void Meta(StringBuilder sb, string label, string value) =>
        sb.Append("<tr><td><b>").Append(WebUtility.HtmlEncode(label)).Append("</b></td><td>").Append(WebUtility.HtmlEncode(value)).Append("</td></tr>");

    private static void Line(StringBuilder sb, params string?[] cells) =>
        sb.Append(string.Join(',', cells.Select(RecommendationContract.CsvCell))).Append("\r\n");

    private static string? N(decimal? v) => v?.ToString("0.##", CultureInfo.InvariantCulture);
    private static string? N(double? v) => v?.ToString("0.##", CultureInfo.InvariantCulture);
    private static string? N(int? v) => v?.ToString(CultureInfo.InvariantCulture);
    private static string? Signed(decimal? v) => v is null ? null : (v > 0 ? "+" : string.Empty) + v.Value.ToString("0.##", CultureInfo.InvariantCulture);

    private static IEnumerable<Table> Tables(OnPageReportSectionDto section)
    {
        switch (section.Data)
        {
            case ReportSummaryDto s:
                yield return new Table("Audit summary", new[] { "Measure", "Value" }, new List<string?[]>
                {
                    new[] { "Website", s.WebsiteUrl }, new[] { "Audit ID", s.AuditRunId.ToString() }, new[] { "Audit date", s.AuditDate.ToString("u", CultureInfo.InvariantCulture) },
                    new[] { "Crawl scope", s.CrawlScope }, new[] { "Pages crawled", N(s.PagesCrawled) }, new[] { "Total issues", N(s.TotalIssues) },
                    new[] { "Critical", N(s.Severity.Critical) }, new[] { "High", N(s.Severity.High) }, new[] { "Medium", N(s.Severity.Medium) },
                    new[] { "Low", N(s.Severity.Low) }, new[] { "Overall score", N(s.OverallScore) },
                    new[] { "Previous audit score", N(s.PreviousOverallScore) }, new[] { "Change vs previous audit", Signed(s.ScoreChange) },
                    new[] { "Score method", s.ScoreMethod }
                });
                if (s.SectionScores is { Count: > 0 })
                {
                    yield return new Table("Section scores", new[] { "Section", "Score", "Basis" },
                        s.SectionScores.Select(x => new[] { x.Name, N(x.Score), x.Basis }).ToList());
                }
                yield return new Table("Issues by category", new[] { "Category", "Score", "Issues" },
                    s.CategoryScores.Select(c => new[] { c.Category, N(c.Score), N(c.IssueCount) }).ToList());
                yield return new Table("Key recommendations", new[] { "Rule", "Fix type", "Confidence" },
                    s.KeyRecommendations.Select(r => new[] { r.RuleCode, r.FixType, r.Confidence }).ToList());
                yield return new Table("Audit limitations", new[] { "Limitation" }, s.Limitations.Select(l => new[] { (string?)l }).ToList());
                break;
            case List<ReportTechnicalIssueDto> issues:
                yield return new Table("Technical issues", new[] { "Issue ID", "Rule", "Title", "Category", "Severity", "Affected page", "Description", "Evidence", "Recommended action", "Status" },
                    issues.Select(i => new[] { i.IssueId.ToString(), i.RuleCode, i.Title, i.Category, i.Severity, i.AffectedPage, i.Description, i.Evidence, i.RecommendedAction, i.Status }).ToList());
                break;
            case ReportMetadataDto m:
                yield return new Table("Metadata overview", new[] { "Pages analyzed", "With title", "With meta description", "With H1", "Issues" },
                    new List<string?[]> { new[] { N(m.PagesAnalyzed), N(m.PagesWithTitle), N(m.PagesWithMetaDescription), N(m.PagesWithH1), N(m.TotalIssues) } });
                yield return new Table("Pages", new[] { "Page URL", "Title", "Meta description", "Canonical URL", "Indexability", "H1 count", "Missing metadata", "Issues" },
                    m.Pages.Select(p => new[] { p.PageUrl, p.Title, p.MetaDescription, p.CanonicalUrl, p.Indexability, N(p.H1Count), p.MissingMetadata, N(p.IssueCount) }).ToList());
                yield return IssueTable("Metadata issues", m.Issues);
                break;
            case ReportContentDto c:
                yield return new Table("Content overview", new[] { "Pages analyzed", "Thin content pages", "Content quality score" },
                    new List<string?[]> { new[] { N(c.PagesAnalyzed), N(c.ThinContentPages), N(c.ContentQualityScore) } });
                yield return new Table("Pages", new[] { "Page URL", "Word count", "H1 count", "Quality score", "Page type", "Issues" },
                    c.Pages.Select(p => new[] { p.PageUrl, N(p.WordCount), N(p.H1Count), N(p.QualityScore), p.PageType, N(p.IssueCount) }).ToList());
                yield return IssueTable("Content issues", c.Issues);
                break;
            case ReportLinksDto l:
                yield return new Table("Links overview", new[] { "Internal links", "External links", "Broken internal", "Redirecting internal", "Orphan candidates" },
                    new List<string?[]> { new[] { N(l.InternalLinks), N(l.ExternalLinks), N(l.BrokenInternalLinks), N(l.RedirectingInternalLinks), N(l.OrphanPageCandidates) } });
                yield return new Table("Links", new[] { "Source URL", "Destination URL", "Type", "HTTP status", "Broken", "Redirect", "Final URL" },
                    l.Links.Select(x => new[] { x.SourceUrl, x.TargetUrl, x.LinkType, N(x.HttpStatusCode), x.IsBroken?.ToString(), x.IsRedirect.ToString(), x.FinalUrl }).ToList());
                yield return IssueTable("Link issues", l.Issues);
                yield return new Table("External link checks", new[] { "Broken external links", "External links not checked" },
                    new List<string?[]> { new[] { N(l.BrokenExternalLinks), N(l.ExternalLinksNotChecked) } });
                if (l.BrokenExternal is not null)
                {
                    yield return new Table("Broken external links", new[] { "Source URL", "Destination URL", "Type", "HTTP status", "Broken", "Redirect", "Final URL" },
                        l.BrokenExternal.Select(x => new[] { x.SourceUrl, x.TargetUrl, x.LinkType, N(x.HttpStatusCode), x.IsBroken?.ToString(), x.IsRedirect.ToString(), x.FinalUrl }).ToList());
                }
                if (l.OrphanPages is not null)
                {
                    yield return new Table("Orphan page candidates", new[] { "Page URL", "Evidence" }, l.OrphanPages.Select(x => new[] { x.PageUrl, x.Evidence }).ToList());
                }
                break;
            case ReportSitemapDto sm:
                yield return new Table("Sitemap overview", new[] { "Discovery", "Sitemaps", "URLs", "Error URLs", "Comparison", "Crawl-only URLs", "Sitemap-only URLs" },
                    new List<string?[]> { new[] { sm.DiscoveryStatus, N(sm.SitemapCount), N(sm.TotalUrls), N(sm.ErrorUrls), sm.ComparisonState, N(sm.CrawlOnlyUrls), N(sm.SitemapOnlyUrls) } });
                yield return new Table("Sitemaps", new[] { "Sitemap URL", "Type", "URLs", "Validation" },
                    sm.Sitemaps.Select(f => new[] { f.SitemapUrl, f.SitemapType, N(f.UrlCount), f.ValidationStatus }).ToList());
                yield return IssueTable("Sitemap issues", sm.Issues);
                break;
            case ReportPageDataDto pd:
                yield return new Table("Detailed page data", new[] { "Page URL", "HTTP status", "Title", "Canonical URL", "Indexability", "Word count", "Quality score", "Page type", "Metadata issues", "Content issues" },
                    pd.Pages.Select(x => new[] { x.PageUrl, N(x.StatusCode), x.Title, x.CanonicalUrl, x.Indexability, N(x.WordCount), N(x.QualityScore), x.PageType,
                        N(x.MetadataIssues), N(x.ContentIssues) }).ToList());
                break;
            case ReportPerformanceDto p:
                yield return new Table("Performance measurements", new[] { "Page URL", "Device", "Lab/Field", "Source", "Measured at", "Score", "LCP", "INP", "CLS", "FCP", "TTFB", "Speed Index" },
                    p.Pages.Select(x => new[] { x.PageUrl, x.Device, x.MeasurementType, x.Source, x.MeasuredAt.ToString("u", CultureInfo.InvariantCulture),
                        N(x.Score), N(x.Lcp), N(x.Inp), N(x.Cls), N(x.Fcp), N(x.Ttfb), N(x.SpeedIndex) }).ToList());
                yield return new Table("Average performance score", new[] { "Mobile", "Desktop" },
                    new List<string?[]> { new[] { N(p.AverageScoreMobile), N(p.AverageScoreDesktop) } });
                if (p.MetricSummary is { Count: > 0 })
                {
                    yield return new Table("Core Web Vitals summary", new[] { "Lab/Field", "Device", "Metric", "Average", "Unit", "Samples", "Good", "Needs improvement", "Poor" },
                        p.MetricSummary.Select(x => new[] { x.MeasurementType, x.Device, x.MetricCode, N(x.Average), x.Unit, N(x.Samples), N(x.Good), N(x.NeedsImprovement), N(x.Poor) }).ToList());
                }
                if (p.Trend is { Count: > 0 })
                {
                    yield return new Table("Performance score trend", new[] { "Measured at", "Device", "Average score" },
                        p.Trend.Select(x => new[] { x.MeasuredAt.ToString("u", CultureInfo.InvariantCulture), x.Device, N(x.AverageScore) }).ToList());
                }
                break;
        }
    }

    private static Table IssueTable(string title, IReadOnlyList<ReportIssueRowDto> issues) =>
        new(title, new[] { "Rule", "Issue", "Category", "Severity", "Affected", "Evidence", "Recommendation" },
            issues.Select(i => new[] { i.RuleCode, i.Title, i.Category, i.Severity, N(i.AffectedPages), i.Evidence, i.Recommendation }).ToList());
}
