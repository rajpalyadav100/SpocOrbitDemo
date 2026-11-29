using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Notifications;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>DG-MON-002: generates weekly reports and sends critical-alert/weekly-digest emails.
/// Duplicate protection is enforced at the data layer (report_deliveries' unique dedup_key index via
/// IReportingRepository.TryReserveDeliveryAsync) — not just an in-memory check, so it holds even
/// under concurrent crawl-completion events for the same website.</summary>
public sealed class ReportingService : IReportingService
{
    private readonly ICrawlComparisonRepository _comparisons;
    private readonly IReportingRepository _reporting;
    private readonly INotificationPreferenceRepository _preferences;
    private readonly IOrganizationRepository _organizations;
    private readonly IWebsiteRepository _websites;
    private readonly IEmailSender _email;
    private readonly ReportingOptions _options;
    private readonly ILogger<ReportingService> _logger;
    private readonly IEntitlementService _entitlements;

    public ReportingService(ICrawlComparisonRepository comparisons, IReportingRepository reporting,
        INotificationPreferenceRepository preferences, IOrganizationRepository organizations,
        IWebsiteRepository websites, IEmailSender email, ReportingOptions options, ILogger<ReportingService> logger, IEntitlementService entitlements)
    {
        _entitlements = entitlements;
        _comparisons = comparisons;
        _reporting = reporting;
        _preferences = preferences;
        _organizations = organizations;
        _websites = websites;
        _email = email;
        _options = options;
        _logger = logger;
    }

    public async Task ProcessComparisonAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default)
    {
        try
        {
            var comparison = await _comparisons.GetLatestAsync(organizationId, websiteId, ct);
            if (comparison is null) return;

            var website = await _websites.GetAsync(organizationId, websiteId, ct);
            if (website is null) return;

            // Baseline comparisons establish the starting point — nothing "changed" yet, so no alert.
            if (_options.CriticalAlertsEnabled && !comparison.IsBaseline)
            {
                var items = await _comparisons.GetItemsAsync(comparison.Id, null, ct);
                var critical = items.Where(i =>
                    (i.Classification == nameof(ComparisonClassification.New) || i.Classification == nameof(ComparisonClassification.Regressed))
                    && i.Severity == 2).ToList();

                if (critical.Count > 0)
                {
                    await SendCriticalAlertAsync(organizationId, websiteId, website.Name, comparison.Id, critical.Count, ct);
                }
            }

            if (_options.WeeklyReportsEnabled)
            {
                var last = await _reporting.GetLastReportAsync(organizationId, websiteId, ct);
                var due = last is null || (DateTimeOffset.UtcNow - last.GeneratedAt).TotalDays >= _options.WeeklyReportIntervalDays;
                if (due)
                {
                    await GenerateAndSendWeeklyReportAsync(organizationId, websiteId, website.Name, comparison, last, ct);
                }
            }
        }
        catch (Exception ex)
        {
            // Reporting must never break the crawl pipeline it's reacting to.
            _logger.LogWarning(ex, "Reporting failed for website {WebsiteId}", websiteId);
        }
    }

    private async Task GenerateAndSendWeeklyReportAsync(Guid organizationId, Guid websiteId, string websiteName,
        Models.Monitoring.ComparisonSummaryRow comparison, WeeklyReportRow? last, CancellationToken ct)
    {
        var periodStart = last?.GeneratedAt ?? comparison.CreatedAt.AddDays(-_options.WeeklyReportIntervalDays);
        var periodEnd = DateTimeOffset.UtcNow;

        var summary = comparison.IsBaseline
            ? $"Baseline established: {comparison.BaselineCount} existing problem(s) recorded."
            : $"{comparison.NewCount} new, {comparison.RegressedCount} regressed, {comparison.ResolvedCount} resolved, {comparison.UnchangedCount} unchanged.";

        var report = await _reporting.SaveReportAsync(organizationId, websiteId, comparison.Id, periodStart, periodEnd,
            comparison.NewCount, comparison.ResolvedCount, comparison.RegressedCount, comparison.UnchangedCount,
            hasCriticalIssues: false, summary, ct);

        // PLAN-FREE-001: the report stays available in the app; it is emailed only when the plan includes notification emails.
        if (!await EmailIncludedAsync(organizationId, ct)) return;

        var members = await _organizations.GetMembersAsync(organizationId, ct);
        foreach (var member in members)
        {
            var pref = await _preferences.GetAsync(organizationId, member.UserId, ct);
            if (!pref.WeeklyReportEnabled) continue;

            var dedupKey = $"Weekly:{report.Id}";
            var deliveryId = await _reporting.TryReserveDeliveryAsync(organizationId, websiteId, member.UserId,
                ReportDeliveryType.Weekly, dedupKey, report.Id, comparison.Id, ct);
            if (deliveryId is null) continue; // already sent to this user for this report

            var (subject, html, text) = EmailTemplates.WeeklyReport(websiteName, report);
            await SendAndRecordAsync(deliveryId.Value, member.Email, member.DisplayName, subject, html, text, ct);
        }
    }

    private async Task SendCriticalAlertAsync(Guid organizationId, Guid websiteId, string websiteName,
        Guid comparisonId, int criticalCount, CancellationToken ct)
    {
        if (!await EmailIncludedAsync(organizationId, ct)) return; // PLAN-FREE-001

        var members = await _organizations.GetMembersAsync(organizationId, ct);
        foreach (var member in members)
        {
            var pref = await _preferences.GetAsync(organizationId, member.UserId, ct);
            if (!pref.CriticalAlertsEnabled) continue;

            var dedupKey = $"CriticalAlert:{comparisonId}";
            var deliveryId = await _reporting.TryReserveDeliveryAsync(organizationId, websiteId, member.UserId,
                ReportDeliveryType.CriticalAlert, dedupKey, null, comparisonId, ct);
            if (deliveryId is null) continue; // already alerted this user for this comparison

            var (subject, html, text) = EmailTemplates.CriticalAlert(websiteName, criticalCount);
            await SendAndRecordAsync(deliveryId.Value, member.Email, member.DisplayName, subject, html, text, ct);
        }
    }

    /// <summary>PLAN-FREE-001: weekly report and critical alert emails use the paid email provider and are a plan feature.</summary>
    private async Task<bool> EmailIncludedAsync(Guid organizationId, CancellationToken ct)
    {
        if (await _entitlements.IsFeatureEnabledAsync(organizationId, FeatureCodes.EmailNotifications, ct)) return true;
        _logger.LogInformation("Report emails skipped for organization {OrganizationId}: not included in the plan", organizationId);
        return false;
    }

    private async Task SendAndRecordAsync(Guid deliveryId, string toEmail, string? toName, string subject,
        string html, string text, CancellationToken ct)
    {
        var result = await _email.SendAsync(new EmailMessage(toEmail, toName, subject, html, text), ct);
        if (result.Success)
            await _reporting.MarkDeliveredAsync(deliveryId, result.ProviderMessageId, ct);
        else
            await _reporting.MarkFailedAsync(deliveryId, result.Error ?? "Unknown error", ct);
    }

    public async Task<IReadOnlyList<WeeklyReportDto>> GetReportsAsync(Guid organizationId, Guid websiteId, int limit, CancellationToken ct = default)
    {
        _ = await _websites.GetAsync(organizationId, websiteId, ct) ?? throw new NotFoundException("Website", websiteId);
        var rows = await _reporting.ListReportsAsync(organizationId, websiteId, limit, ct);
        return rows.Select(ToDto).ToList();
    }

    public async Task<WeeklyReportDto> GetReportAsync(Guid organizationId, Guid reportId, CancellationToken ct = default)
    {
        var row = await _reporting.GetReportByIdAsync(organizationId, reportId, ct)
            ?? throw new NotFoundException("WeeklyReport", reportId);
        return ToDto(row);
    }

    public async Task<IReadOnlyList<DeliveryStatusDto>> GetDeliveryStatusAsync(Guid organizationId, Guid reportId, CancellationToken ct = default)
    {
        _ = await _reporting.GetReportByIdAsync(organizationId, reportId, ct)
            ?? throw new NotFoundException("WeeklyReport", reportId);
        return await _reporting.ListDeliveriesForReportAsync(organizationId, reportId, ct);
    }

    private static WeeklyReportDto ToDto(WeeklyReportRow r) => new(
        r.Id, r.WebsiteId, r.ComparisonId, r.PeriodStart, r.PeriodEnd,
        r.NewCount, r.ResolvedCount, r.RegressedCount, r.UnchangedCount, r.HasCriticalIssues, r.Summary, r.GeneratedAt);
}

/// <summary>Minimal, dependency-free HTML/text email bodies. Kept in Application (not Infrastructure)
/// since content is business logic, not a delivery-mechanism concern.</summary>
internal static class EmailTemplates
{
    public static (string Subject, string Html, string Text) WeeklyReport(string websiteName, WeeklyReportRow r)
    {
        var subject = $"Weekly report for {websiteName}: {r.Summary}";
        var html = $"""
                    <h2>Weekly report for {websiteName}</h2>
                    <p>{System.Net.WebUtility.HtmlEncode(r.Summary)}</p>
                    <ul>
                      <li>New: {r.NewCount}</li>
                      <li>Regressed: {r.RegressedCount}</li>
                      <li>Resolved: {r.ResolvedCount}</li>
                      <li>Unchanged: {r.UnchangedCount}</li>
                    </ul>
                    <p>Period: {r.PeriodStart:yyyy-MM-dd} to {r.PeriodEnd:yyyy-MM-dd}</p>
                    """;
        var text = $"Weekly report for {websiteName}\n{r.Summary}\n\nNew: {r.NewCount}\nRegressed: {r.RegressedCount}\n" +
                   $"Resolved: {r.ResolvedCount}\nUnchanged: {r.UnchangedCount}\n\nPeriod: {r.PeriodStart:yyyy-MM-dd} to {r.PeriodEnd:yyyy-MM-dd}";
        return (subject, html, text);
    }

    public static (string Subject, string Html, string Text) CriticalAlert(string websiteName, int criticalCount)
    {
        var subject = $"⚠ Critical: {criticalCount} new problem(s) on {websiteName}";
        var html = $"""
                    <h2>Critical alert for {websiteName}</h2>
                    <p>{criticalCount} new or regressed high-severity problem(s) were detected on the latest crawl.</p>
                    <p>Review them in the Problem Dashboard.</p>
                    """;
        var text = $"Critical alert for {websiteName}\n{criticalCount} new or regressed high-severity problem(s) " +
                   "were detected on the latest crawl. Review them in the Problem Dashboard.";
        return (subject, html, text);
    }
}
