namespace SpocOrbit.Platform.Application.Configuration;

/// <summary>Settings for outbound transactional email (bound from the "Email" config section).
/// Off by default — no email is ever attempted until deliberately configured, same pattern as
/// SeoAiOptions. In production the ApiKey should come from Key Vault (or the platform's secret
/// store), never committed to source — see DG-MON-002 cloud task "Store credentials in Key Vault".</summary>
public sealed class EmailOptions
{
    public const string SectionName = "Email";

    public bool Enabled { get; set; } = false;

    /// <summary>UTH-001: which transport sends mail: "Postmark" (HTTP API, default) or "Smtp".</summary>
    public string Provider { get; set; } = "Postmark";

    /// <summary>UTH-001: SMTP server host (Provider = "Smtp").</summary>
    public string Host { get; set; } = string.Empty;

    /// <summary>UTH-001: SMTP port; 587 uses STARTTLS when <see cref="EnableSsl"/> is true.</summary>
    public int Port { get; set; } = 587;

    /// <summary>UTH-001: require TLS for the SMTP connection.</summary>
    public bool EnableSsl { get; set; } = true;

    /// <summary>UTH-001: SMTP login name. Empty means no authentication.</summary>
    public string User { get; set; } = string.Empty;

    /// <summary>UTH-001: SMTP password. Secret: supply via user-secrets or the Email__Password environment variable, never appsettings.</summary>
    public string Password { get; set; } = string.Empty;

    /// <summary>Implemented against Postmark's API (https://api.postmarkapp.com/email) by default —
    /// swap PostmarkEmailSender's request body if using a different provider's API shape.</summary>
    public string ApiUrl { get; set; } = "https://api.postmarkapp.com/email";

    public string ApiKey { get; set; } = string.Empty;

    public string FromEmail { get; set; } = string.Empty;

    public string FromName { get; set; } = "SpocOrbit";

    public int TimeoutSeconds { get; set; } = 15;

    /// <summary>UTH-001: support contact shown in account emails (e.g. password reset). Empty hides the "Need help?" line; never hard-coded.</summary>
    public string SupportEmail { get; set; } = string.Empty;
}

/// <summary>How often a website gets a weekly report, and the minimum severity that triggers an
/// immediate critical alert outside the weekly cadence.</summary>
public sealed class ReportingOptions
{
    public const string SectionName = "Reporting";

    public bool WeeklyReportsEnabled { get; set; } = true;

    public bool CriticalAlertsEnabled { get; set; } = true;

    public int WeeklyReportIntervalDays { get; set; } = 7;
}
