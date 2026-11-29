using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Logging;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.OnPageReports;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>
/// DG-ON-014: report-ready / export-ready emails to the requester and report sharing to teammates. Recipients are organization members; the member's own audit
/// notification preference (<c>EmailEnabled</c>) is honoured. Dedupe, delivery status and failure text reuse <c>report_deliveries</c> (the unique dedupe key is the hard guarantee
/// of one email per event); no address or error text is logged. The "finished" notifications are best effort and never throw.
/// </summary>
public sealed class OnPageReportNotifier : IOnPageReportNotifier
{
    public const int MaxShareRecipients = 10;
    public const int MaxShareMessageLength = 500;

    private readonly IReportingRepository _deliveries;
    private readonly IOrganizationRepository _organizations;
    private readonly IAuditNotificationRepository _preferences;
    private readonly IOnPageReportRepository _reports;
    private readonly IWebsiteRepository _websites;
    private readonly IEmailSender _email;
    private readonly IClock _clock;
    private readonly OnPageReportExportOptions _options;
    private readonly ILogger<OnPageReportNotifier> _logger;
    private readonly IEntitlementService _entitlements;

    public OnPageReportNotifier(IReportingRepository deliveries, IOrganizationRepository organizations, IAuditNotificationRepository preferences,
        IOnPageReportRepository reports, IWebsiteRepository websites, IEmailSender email, IClock clock, OnPageReportExportOptions options, ILogger<OnPageReportNotifier> logger,
        IEntitlementService entitlements)
    {
        _entitlements = entitlements;
        _deliveries = deliveries;
        _organizations = organizations;
        _preferences = preferences;
        _reports = reports;
        _websites = websites;
        _email = email;
        _clock = clock;
        _options = options;
        _logger = logger;
    }

    public Task NotifyReportFinishedAsync(Guid organizationId, Guid websiteId, Guid reportId, string reportName, Guid requestedBy, bool succeeded, CancellationToken ct = default) =>
        NotifyAsync(organizationId, websiteId, requestedBy, succeeded ? ReportDeliveryType.OnPageReportReady : ReportDeliveryType.OnPageReportFailed, reportId, reportName,
            ReportUrl(reportId, websiteId), ct);

    public Task NotifyExportFinishedAsync(Guid organizationId, Guid websiteId, Guid exportId, string exportName, Guid requestedBy, bool succeeded, CancellationToken ct = default) =>
        NotifyAsync(organizationId, websiteId, requestedBy, succeeded ? ReportDeliveryType.OnPageExportReady : ReportDeliveryType.OnPageExportFailed, exportId, exportName,
            ExportsUrl(websiteId), ct);

    private async Task NotifyAsync(Guid organizationId, Guid websiteId, Guid userId, ReportDeliveryType ev, Guid subjectId, string name, string? link, CancellationToken ct)
    {
        try
        {
            var member = (await _organizations.GetMembersAsync(organizationId, ct)).FirstOrDefault(m => m.UserId == userId);
            if (member is null) return;
            // PLAN-FREE-001: report-ready emails use the paid email provider; the report itself stays available in the app.
            if (!await _entitlements.IsFeatureEnabledAsync(organizationId, FeatureCodes.EmailNotifications, ct)) return;
            if (!(await _preferences.GetPreferencesAsync(organizationId, userId, ct)).EmailEnabled) return;

            var deliveryId = await _deliveries.TryReserveDeliveryAsync(organizationId, websiteId, userId, ev, $"{ev}:{subjectId}", null, null, ct);
            if (deliveryId is null) return; // already notified

            var (subject, html, text) = OnPageEmailTemplates.Finished(ev, name, link);
            await SendAndRecordAsync(deliveryId.Value, member, subject, html, text, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "On-Page {Event} notification for {SubjectId} failed", ev, subjectId);
        }
    }

    public async Task<OnPageReportShareResultDto> ShareAsync(Guid organizationId, Guid userId, Guid reportId, OnPageReportShareInput input, CancellationToken ct = default)
    {
        var report = await _reports.GetAsync(organizationId, reportId, ct) ?? throw new NotFoundException("OnPageReport", reportId);
        // PLAN-FREE-001: sharing sends emails through the paid email provider (402 on plans without notification emails).
        if (!await _entitlements.IsFeatureEnabledAsync(organizationId, FeatureCodes.EmailNotifications, ct))
        {
            throw new EntitlementException(FeatureCodes.EmailNotifications, null, 0, "Sharing reports by email is not included in your plan. Upgrade to a paid plan to share reports.");
        }
        if (!string.Equals(report.Status, nameof(OnPageReportStatus.Completed), StringComparison.Ordinal))
        {
            throw new ConflictException("Only a completed report can be shared.");
        }

        var recipients = (input.Recipients ?? Array.Empty<string>()).Select(e => e?.Trim() ?? string.Empty).Where(e => e.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (recipients.Count == 0) throw Invalid("recipients", "Choose at least one teammate.");
        if (recipients.Count > MaxShareRecipients) throw Invalid("recipients", $"You can share with up to {MaxShareRecipients} teammates at once.");
        if (recipients.Any(e => !IsEmail(e))) throw Invalid("recipients", "Enter valid email addresses.");

        var message = string.IsNullOrWhiteSpace(input.Message) ? null : input.Message.Trim();
        if (message is { Length: > MaxShareMessageLength }) throw Invalid("message", $"The message can have at most {MaxShareMessageLength} characters.");

        var members = await _organizations.GetMembersAsync(organizationId, ct);
        var sender = members.FirstOrDefault(m => m.UserId == userId) ?? throw new ForbiddenException();

        // Only teammates: the report is private to the organization, so an outside address is never accepted (and never confirmed to exist).
        var targets = new List<Models.Organizations.MemberRow>();
        foreach (var email in recipients)
        {
            var member = members.FirstOrDefault(m => string.Equals(m.Email, email, StringComparison.OrdinalIgnoreCase))
                         ?? throw Invalid("recipients", "Recipients must be members of your organization.");
            if (member.UserId != userId) targets.Add(member);
        }
        if (targets.Count == 0) throw Invalid("recipients", "Choose at least one teammate other than yourself.");

        var website = await _websites.GetAsync(organizationId, report.WebsiteId, ct) ?? throw new NotFoundException("Website", report.WebsiteId);
        var senderName = string.IsNullOrWhiteSpace(sender.DisplayName) ? sender.Email : sender.DisplayName!;
        var key = $"{ReportDeliveryType.OnPageReportShared}:{reportId:N}:{userId:N}:{_clock.UtcNow:yyyyMMdd}";

        int sent = 0, skipped = 0;
        foreach (var target in targets)
        {
            if (!(await _preferences.GetPreferencesAsync(organizationId, target.UserId, ct)).EmailEnabled) { skipped++; continue; }

            // One share per sender, recipient and report per day (the unique dedupe key); a repeat the same day is skipped, not an error.
            var deliveryId = await _deliveries.TryReserveDeliveryAsync(organizationId, report.WebsiteId, target.UserId, ReportDeliveryType.OnPageReportShared, key, null, null, ct);
            if (deliveryId is null) { skipped++; continue; }

            var (subject, html, text) = OnPageEmailTemplates.Shared(senderName, report.Name, website.Name, message, ReportUrl(report.Id, report.WebsiteId));
            if (await SendAndRecordAsync(deliveryId.Value, target, subject, html, text, ct)) sent++; else skipped++;
        }

        _logger.LogInformation("On-Page report {ReportId} shared with {Sent} teammate(s), {Skipped} skipped", reportId, sent, skipped);
        return new OnPageReportShareResultDto(sent, skipped);
    }

    private async Task<bool> SendAndRecordAsync(Guid deliveryId, Models.Organizations.MemberRow member, string subject, string html, string text, CancellationToken ct)
    {
        var result = await _email.SendAsync(new EmailMessage(member.Email, member.DisplayName, subject, html, text), ct);
        if (result.Success)
        {
            await _deliveries.MarkDeliveredAsync(deliveryId, result.ProviderMessageId, ct);
            return true;
        }

        // The failure is stored on the delivery; the recipient address is never logged.
        await _deliveries.MarkFailedAsync(deliveryId, result.Error ?? "Unknown error", ct);
        _logger.LogWarning("On-Page notification delivery {DeliveryId} failed", deliveryId);
        return false;
    }

    private static ValidationException Invalid(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = new[] { message } });

    private static bool IsEmail(string value) => MailAddress.TryCreate(value, out var address) && string.Equals(address.Address, value, StringComparison.OrdinalIgnoreCase);

    private string? ReportUrl(Guid reportId, Guid websiteId) =>
        string.IsNullOrWhiteSpace(_options.FrontendUrl) ? null : $"{_options.FrontendUrl.TrimEnd('/')}/on-page-seo/reports/{reportId}?websiteId={websiteId}";

    private string? ExportsUrl(Guid websiteId) =>
        string.IsNullOrWhiteSpace(_options.FrontendUrl) ? null : $"{_options.FrontendUrl.TrimEnd('/')}/on-page-seo/reports/exports?websiteId={websiteId}";
}

/// <summary>Dependency-free email bodies for On-Page report events (names are HTML-encoded; no secrets, error text or addresses).</summary>
internal static class OnPageEmailTemplates
{
    public static (string Subject, string Html, string Text) Finished(ReportDeliveryType ev, string name, string? link)
    {
        var (what, ok) = ev switch
        {
            ReportDeliveryType.OnPageReportReady => ("report", true),
            ReportDeliveryType.OnPageReportFailed => ("report", false),
            ReportDeliveryType.OnPageExportReady => ("export", true),
            _ => ("export", false)
        };
        var headline = ok ? $"Your On-Page SEO {what} is ready" : $"Your On-Page SEO {what} could not be generated";
        var detail = ok ? "It is ready to view and download." : "Open the report center to try again.";
        return (headline + ": " + name, Html(headline, name, detail, link, null, null), Text(headline, name, detail, link, null, null));
    }

    public static (string Subject, string Html, string Text) Shared(string senderName, string reportName, string websiteName, string? message, string? link)
    {
        var headline = $"{senderName} shared an On-Page SEO report with you";
        var detail = $"Website: {websiteName}";
        return (headline + ": " + reportName, Html(headline, reportName, detail, link, message, "Message"), Text(headline, reportName, detail, link, message, "Message"));
    }

    private static string Html(string headline, string name, string detail, string? link, string? extra, string? extraLabel)
    {
        string E(string v) => WebUtility.HtmlEncode(v);
        var body = $"<div style=\"font-family:Arial,sans-serif;color:#133551\"><div style=\"background:#133551;color:#fff;padding:10px 14px;border-radius:6px\"><b>SpocOrbit</b></div>" +
                   $"<h2 style=\"font-size:18px\">{E(headline)}</h2><p><b>{E(name)}</b></p><p>{E(detail)}</p>";
        if (extra is not null) body += $"<p>{E(extraLabel ?? string.Empty)}: <i>{E(extra)}</i></p>";
        if (link is not null) body += $"<p><a href=\"{E(link)}\">Open in SpocOrbit</a></p>";
        return body + "</div>";
    }

    private static string Text(string headline, string name, string detail, string? link, string? extra, string? extraLabel) =>
        $"{headline}\n\n{name}\n{detail}" + (extra is null ? string.Empty : $"\n{extraLabel}: {extra}") + (link is null ? string.Empty : $"\n\nOpen in SpocOrbit: {link}");
}
