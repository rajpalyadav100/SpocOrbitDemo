using System.Globalization;
using System.Net;
using System.Text;
using SpocOrbit.Platform.Application.Models.AuditNotifications;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>
/// DG-ON-018: the branded, responsive SpocOrbit email used for every crawl email (one consolidated email per member and crawl) and
/// for the scheduled-run notice. HTML + plain text, dependency-free, same approach as <see cref="EmailVerificationEmailTemplate"/>.
/// Table layout with inline styles for common desktop and mobile clients. Every dynamic value is HTML-encoded; metrics that were not
/// recorded are shown as "Unavailable", and the score / issue sections are left out when the crawl has no data for them. No error
/// text, tokens or internal diagnostics are included.
/// GAP-16: a "Top issues" section lists the job's top issue types (title, severity, affected pages) when its snapshot has any.
/// </summary>
public static class CrawlReportEmailTemplate
{
    public const string Tagline = "Connect Marketing. Accelerate Growth.";
    public const string Unavailable = "Unavailable";

    private const string Ink = "#1b1340";
    private const string Muted = "#5b5675";
    private const string Line = "#e5e1f2";
    private const string Brand = "#5b21d6";

    /// <summary>Builds the crawl email. <paramref name="frontendUrl"/> is the trusted, configured web app base URL (hosts the logo); empty = no logo.</summary>
    public static (string Subject, string Html, string Text) Build(CrawlReportModel m, string? frontendUrl, string? supportEmail)
    {
        string E(string v) => WebUtility.HtmlEncode(v);
        var headline = Headline(m.Outcome);
        var subject = $"{headline}: {m.WebsiteName}";
        var trigger = m.Scheduled ? "Scheduled crawl" : "Manual crawl";
        var (badgeText, badgeColor) = Badge(m.Outcome);

        var metrics = new List<(string Label, string Value)>
        {
            ("Pages discovered", Num(m.PagesDiscovered)),
            ("Unique eligible URLs", Num(m.UniqueEligibleUrls)),
            ("Pages fetched", Num(m.PagesFetched)),
            ("Failed pages", Num(m.PagesFailed)),
            ("Duplicate URLs", Num(m.DuplicateUrls)),
            ("Skipped by plan limit", Num(m.PagesSkippedByPlanLimit)),
            ("Page limit", Num(m.PageLimit))
        };

        // ---- HTML body ----
        var b = new StringBuilder();
        b.Append($"<tr><td style=\"padding:24px 32px 8px\"><span style=\"display:inline-block;background:{badgeColor};color:#ffffff;font-size:12px;font-weight:bold;padding:4px 10px;border-radius:12px\">{E(badgeText)}</span>");
        b.Append($"<h1 style=\"font-size:22px;line-height:28px;margin:12px 0 4px;color:{Ink}\">{E(headline)}</h1>");
        b.Append($"<p style=\"margin:0;font-size:15px\"><b>{E(m.WebsiteName)}</b></p>");
        b.Append($"<p style=\"margin:2px 0 0;font-size:13px;color:{Muted}\">{E(m.WebsiteUrl)}</p>");
        b.Append($"<p style=\"margin:12px 0 0;font-size:14px;line-height:21px\">{E(Detail(m.Outcome))}</p></td></tr>");

        // Run details
        b.Append($"<tr><td style=\"padding:12px 32px 0\"><table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"font-size:13px;color:{Muted}\">");
        b.Append(DetailRow("Crawl type", trigger, E));
        b.Append(DetailRow("Started", Time(m.StartedAt), E));
        b.Append(DetailRow("Finished", Time(m.CompletedAt), E));
        b.Append(DetailRow("Reference", m.CrawlJobId.ToString(), E));
        b.Append("</table></td></tr>");

        // Metric cards, two per row (stacks naturally on narrow screens)
        b.Append($"<tr><td style=\"padding:20px 32px 0\"><h2 style=\"font-size:15px;margin:0 0 10px;color:{Ink}\">Crawl summary</h2>");
        b.Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\">");
        for (var i = 0; i < metrics.Count; i += 2)
        {
            b.Append("<tr>");
            b.Append(MetricCell(metrics[i], E));
            b.Append(i + 1 < metrics.Count ? MetricCell(metrics[i + 1], E) : "<td width=\"50%\"></td>");
            b.Append("</tr>");
        }
        b.Append("</table></td></tr>");

        if (m.Summary is { } s)
        {
            b.Append($"<tr><td style=\"padding:20px 32px 0\"><h2 style=\"font-size:15px;margin:0 0 10px;color:{Ink}\">SEO summary</h2>");
            if (s.OverallScore is { } score)
            {
                b.Append($"<p style=\"margin:0 0 10px;font-size:14px\">SEO health score: <b style=\"font-size:18px;color:{Brand}\">{E(score.ToString("0.#", CultureInfo.InvariantCulture))}</b></p>");
            }
            b.Append($"<p style=\"margin:0 0 8px;font-size:14px\">Issues detected: <b>{E(Num(s.TotalIssues))}</b></p>");
            b.Append("<table role=\"presentation\" cellpadding=\"0\" cellspacing=\"0\"><tr>");
            b.Append(Chip("Critical", s.CriticalIssues, "#b42318", E));
            b.Append(Chip("High", s.HighIssues, "#c4320a", E));
            b.Append(Chip("Medium", s.MediumIssues, "#b54708", E));
            b.Append(Chip("Low", s.LowIssues, "#475467", E));
            b.Append("</tr></table></td></tr>");
        }

        // GAP-16: the job's top issue types (aggregates only: no finding text or page URLs).
        if (m.TopIssues is { Count: > 0 } top)
        {
            b.Append($"<tr><td style=\"padding:20px 32px 0\"><h2 style=\"font-size:15px;margin:0 0 10px;color:{Ink}\">Top issues</h2>");
            b.Append($"<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"font-size:14px;border:1px solid {Line};border-radius:6px\">");
            foreach (var issue in top)
            {
                b.Append($"<tr><td valign=\"top\" style=\"padding:10px 12px;border-bottom:1px solid {Line}\"><b>{E(issue.Title)}</b></td>" +
                         $"<td align=\"right\" valign=\"top\" style=\"padding:10px 12px;border-bottom:1px solid {Line};white-space:nowrap\">" +
                         $"<span style=\"color:{SeverityColor(issue.Severity)};font-weight:bold\">{E(issue.Severity)}</span>" +
                         $"<span style=\"color:{Muted}\"> &middot; {E(Pages(issue.AffectedPages))}</span></td></tr>");
            }
            b.Append("</table></td></tr>");
        }

        if (m.Lifecycle is { } lc && lc.NewIssues + lc.ResolvedIssues + lc.RegressedIssues > 0)
        {
            b.Append($"<tr><td style=\"padding:20px 32px 0\"><h2 style=\"font-size:15px;margin:0 0 10px;color:{Ink}\">Changes since the previous crawl</h2>");
            b.Append("<table role=\"presentation\" cellpadding=\"0\" cellspacing=\"0\"><tr>");
            b.Append(Chip("New", lc.NewIssues, "#b42318", E));
            b.Append(Chip("Resolved", lc.ResolvedIssues, "#067647", E));
            b.Append(Chip("Regressed", lc.RegressedIssues, "#b54708", E));
            b.Append("</tr></table></td></tr>");
        }

        if (m.Modules.Count > 0)
        {
            b.Append($"<tr><td style=\"padding:20px 32px 0\"><h2 style=\"font-size:15px;margin:0 0 4px;color:{Ink}\">Audit modules</h2>");
            b.Append($"<p style=\"margin:0 0 10px;font-size:12px;color:{Muted}\">The modules selected to run automatically after this crawl and their results.</p>");
            b.Append($"<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"font-size:14px;border:1px solid {Line};border-radius:6px\">");
            foreach (var line in m.Modules)
            {
                var detail = line.Detail is null ? string.Empty : $"<div style=\"font-size:12px;color:{Muted};padding-top:3px\">{E(line.Detail)}</div>";
                b.Append($"<tr><td valign=\"top\" style=\"padding:10px 12px;border-bottom:1px solid {Line}\"><b>{E(line.Name)}</b>{detail}</td>" +
                         $"<td align=\"right\" valign=\"top\" style=\"padding:10px 12px;border-bottom:1px solid {Line};color:{ModuleColor(line.Status)};font-weight:bold;white-space:nowrap\">{E(line.Status)}</td></tr>");
            }
            b.Append("</table></td></tr>");
        }

        if (m.ReportUrl is not null)
        {
            b.Append(Cta("View Crawl Report", m.ReportUrl, E));
        }

        // ---- plain text ----
        var t = new StringBuilder();
        t.Append($"{headline}\n{m.WebsiteName} ({m.WebsiteUrl})\n\n{Detail(m.Outcome)}\n\n");
        t.Append($"Crawl type: {trigger}\nStarted: {Time(m.StartedAt)}\nFinished: {Time(m.CompletedAt)}\nReference: {m.CrawlJobId}\n\nCrawl summary\n");
        foreach (var (label, value) in metrics)
        {
            t.Append($"{label}: {value}\n");
        }
        if (m.Summary is { } ts)
        {
            t.Append("\nSEO summary\n");
            if (ts.OverallScore is { } score) t.Append($"SEO health score: {score.ToString("0.#", CultureInfo.InvariantCulture)}\n");
            t.Append($"Issues detected: {ts.TotalIssues} (Critical {ts.CriticalIssues}, High {ts.HighIssues}, Medium {ts.MediumIssues}, Low {ts.LowIssues})\n");
        }
        if (m.TopIssues is { Count: > 0 } tt)
        {
            t.Append("\nTop issues\n");
            for (var i = 0; i < tt.Count; i++) t.Append($"{i + 1}. {tt[i].Title} ({tt[i].Severity}) - {Pages(tt[i].AffectedPages)}\n");
        }
        if (m.Lifecycle is { } tl &&tl.NewIssues + tl.ResolvedIssues + tl.RegressedIssues > 0)
        {
            t.Append($"\nChanges since the previous crawl: {tl.NewIssues} new, {tl.ResolvedIssues} resolved, {tl.RegressedIssues} regressed\n");
        }
        if (m.Modules.Count > 0)
        {
            t.Append("\nAudit modules\n");
            foreach (var line in m.Modules) t.Append($"{line.Name}: {line.Status}" + (line.Detail is null ? "\n" : $" - {line.Detail}\n"));
        }
        if (m.ReportUrl is not null) t.Append($"\nView Crawl Report: {m.ReportUrl}\n");

        return (subject, Shell(subject, b.ToString(), m.SettingsUrl, frontendUrl, supportEmail),
            TextShell(t.ToString(), m.SettingsUrl, supportEmail));
    }

    /// <summary>A short branded notice (e.g. a scheduled crawl was queued) in the same layout as the crawl emails.</summary>
    public static (string Subject, string Html, string Text) BuildNotice(string headline, string websiteName, string websiteUrl, string message,
        string? linkUrl, string? settingsUrl, string? frontendUrl, string? supportEmail)
    {
        string E(string v) => WebUtility.HtmlEncode(v);
        var subject = $"{headline}: {websiteName}";
        var body =
            $"<tr><td style=\"padding:24px 32px 8px\"><h1 style=\"font-size:22px;line-height:28px;margin:0 0 4px;color:{Ink}\">{E(headline)}</h1>" +
            $"<p style=\"margin:0;font-size:15px\"><b>{E(websiteName)}</b></p>" +
            $"<p style=\"margin:2px 0 0;font-size:13px;color:{Muted}\">{E(websiteUrl)}</p>" +
            $"<p style=\"margin:12px 0 0;font-size:14px;line-height:21px\">{E(message)}</p></td></tr>" +
            (linkUrl is null ? string.Empty : Cta("Open in SpocOrbit", linkUrl, E));
        var text = $"{headline}\n{websiteName} ({websiteUrl})\n\n{message}\n" + (linkUrl is null ? string.Empty : $"\nOpen in SpocOrbit: {linkUrl}\n");
        return (subject, Shell(subject, body, settingsUrl, frontendUrl, supportEmail), TextShell(text, settingsUrl, supportEmail));
    }

    public static string Headline(CrawlReportOutcome outcome) => outcome switch
    {
        CrawlReportOutcome.Completed => "Crawl completed",
        CrawlReportOutcome.Partial => "Crawl partially completed",
        CrawlReportOutcome.Stopped => "Crawl stopped at its configured limit",
        CrawlReportOutcome.StoppedAtPlanLimit => "Crawl stopped at your plan's page limit",
        _ => "Crawl failed"
    };

    // ---------------- layout ----------------

    /// <summary>Outer branded frame: header band with logo and tagline, white card, footer with settings link and support contact.</summary>
    private static string Shell(string title, string bodyRows, string? settingsUrl, string? frontendUrl, string? supportEmail)
    {
        string E(string v) => WebUtility.HtmlEncode(v);
        var logo = string.IsNullOrWhiteSpace(frontendUrl) ? null : $"{frontendUrl.TrimEnd('/')}/brand/spocorbit-logo.png";
        var h = new StringBuilder();
        h.Append($"<!DOCTYPE html><html lang=\"en\"><head><meta charset=\"utf-8\" /><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\" /><title>{E(title)}</title></head>");
        h.Append($"<body style=\"margin:0;padding:0;background:#f5f4fa\">");
        h.Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"background:#f5f4fa\"><tr><td align=\"center\" style=\"padding:24px 12px\">");
        h.Append($"<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"max-width:600px;background:#ffffff;border:1px solid {Line};border-radius:10px;font-family:Arial,Helvetica,sans-serif;color:{Ink}\">");
        h.Append($"<tr><td align=\"center\" style=\"padding:24px 32px 16px;border-bottom:3px solid {Brand}\">");
        h.Append(logo is null
            ? $"<div style=\"font-size:24px;font-weight:bold;color:{Brand}\">SpocOrbit</div>"
            : $"<img src=\"{E(logo)}\" alt=\"SpocOrbit\" width=\"180\" style=\"height:auto;border:0;display:block;margin:0 auto\" />");
        h.Append($"<div style=\"font-size:12px;color:{Muted};padding-top:6px\">{E(Tagline)}</div></td></tr>");
        h.Append(bodyRows);
        h.Append($"<tr><td style=\"padding:24px 32px;font-size:12px;line-height:18px;color:{Muted};border-top:1px solid {Line}\">");
        h.Append("You are receiving this email because crawl notifications are enabled for your SpocOrbit account.");
        if (settingsUrl is not null)
        {
            h.Append($" <a href=\"{E(settingsUrl)}\" style=\"color:{Brand}\">Manage notification settings</a>.");
        }
        if (!string.IsNullOrWhiteSpace(supportEmail))
        {
            var support = supportEmail.Trim();
            h.Append($"<br />Need help? Contact <a href=\"mailto:{E(support)}\" style=\"color:{Brand}\">{E(support)}</a>.");
        }
        h.Append("<br />&copy; SpocOrbit</td></tr></table></td></tr></table></body></html>");
        return h.ToString();
    }

    private static string TextShell(string body, string? settingsUrl, string? supportEmail) =>
        $"SpocOrbit - {Tagline}\n\n{body}\n" +
        "You are receiving this email because crawl notifications are enabled for your SpocOrbit account.\n" +
        (settingsUrl is null ? string.Empty : $"Manage notification settings: {settingsUrl}\n") +
        (string.IsNullOrWhiteSpace(supportEmail) ? string.Empty : $"Need help? Contact {supportEmail.Trim()}\n");

    private static string Cta(string label, string url, Func<string, string> e) =>
        $"<tr><td align=\"center\" style=\"padding:28px 32px 8px\"><a href=\"{e(url)}\" style=\"display:inline-block;background:{Brand};color:#ffffff;" +
        $"padding:13px 30px;border-radius:6px;text-decoration:none;font-weight:bold;font-size:15px\">{e(label)}</a></td></tr>";

    private static string DetailRow(string label, string value, Func<string, string> e) =>
        $"<tr><td style=\"padding:3px 0;width:110px\">{e(label)}</td><td style=\"padding:3px 0;color:{Ink}\">{e(value)}</td></tr>";

    private static string MetricCell((string Label, string Value) metric, Func<string, string> e) =>
        $"<td width=\"50%\" style=\"padding:4px\"><div style=\"border:1px solid {Line};border-radius:6px;padding:10px 12px\">" +
        $"<div style=\"font-size:12px;color:{Muted}\">{e(metric.Label)}</div><div style=\"font-size:18px;font-weight:bold;color:{Ink};padding-top:2px\">{e(metric.Value)}</div></div></td>";

    private static string Chip(string label, int value, string color, Func<string, string> e) =>
        $"<td style=\"padding:0 6px 6px 0\"><span style=\"display:inline-block;border:1px solid {color};color:{color};border-radius:12px;padding:3px 10px;font-size:13px\">" +
        $"{e(label)} <b>{e(Num(value))}</b></span></td>";

    private static (string Text, string Color) Badge(CrawlReportOutcome outcome) => outcome switch
    {
        CrawlReportOutcome.Completed => ("COMPLETED", "#067647"),
        CrawlReportOutcome.Partial => ("PARTIALLY COMPLETED", "#b54708"),
        CrawlReportOutcome.Stopped => ("STOPPED", "#475467"),
        CrawlReportOutcome.StoppedAtPlanLimit => ("PLAN LIMIT REACHED", "#b54708"),
        _ => ("FAILED", "#b42318")
    };

    private static string ModuleColor(string status) => status switch
    {
        CrawlReportModuleLine.Completed => "#067647",
        CrawlReportModuleLine.CompletedWithErrors => "#b54708",
        CrawlReportModuleLine.Failed => "#b42318",
        _ => Muted
    };

    private static string Detail(CrawlReportOutcome outcome) => outcome switch
    {
        CrawlReportOutcome.Completed => "Your crawl finished successfully and every eligible page was processed.",
        CrawlReportOutcome.Partial => "Your crawl finished, but some pages or audit modules did not complete. Open the crawl report for details.",
        CrawlReportOutcome.Stopped => "Your crawl stopped at its configured time or page cap; the remaining pages were not crawled.",
        CrawlReportOutcome.StoppedAtPlanLimit => "Your plan's pages-per-website limit was reached, so the remaining pages were not crawled. Upgrade your plan to crawl more pages.",
        _ => "Your crawl could not be completed. Open SpocOrbit for details and run it again."
    };

    /// <summary>GAP-16: same colours as the severity chips.</summary>
    private static string SeverityColor(string severity) => severity switch
    {
        "High" => "#c4320a",
        "Medium" => "#b54708",
        _ => "#475467"
    };

    /// <summary>GAP-16: affected pages; findings without a page URL are site-wide.</summary>
    private static string Pages(int pages) => pages switch
    {
        0 => "Site-wide",
        1 => "1 page",
        _ => $"{Num(pages)} pages"
    };

    private static string Num(int? value) => value?.ToString("N0", CultureInfo.InvariantCulture) ?? Unavailable;

    private static string Time(DateTimeOffset? value) =>
        value is { } v ? v.ToUniversalTime().ToString("dd MMM yyyy, HH:mm 'UTC'", CultureInfo.InvariantCulture) : Unavailable;
}
