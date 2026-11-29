namespace SpocOrbit.Platform.Application.Ports.Out;

public sealed record EmailMessage(string ToEmail, string? ToName, string Subject, string HtmlBody, string TextBody);

public sealed record EmailSendResult(bool Success, string? ProviderMessageId, string? Error);

/// <summary>Sends transactional email via whatever provider is configured (DG-MON-002 cloud task:
/// "Configure transactional email provider"). Implementations must never throw — failures come back
/// as a result so callers can record them (retry/failure tracking) rather than crash the caller.</summary>
public interface IEmailSender
{
    Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken ct = default);
}
