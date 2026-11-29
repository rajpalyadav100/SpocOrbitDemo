using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Ports.Out;
using Microsoft.Extensions.Logging;

namespace SpocOrbit.Platform.Infrastructure.ExternalServices.Email;

/// <summary>UTH-001: sends transactional email through an SMTP server (Email:Provider = "Smtp") using the in-box System.Net.Mail client.
/// Same contract as <see cref="PostmarkEmailSender"/>: off until Email:Enabled is true, never throws, and reports failures as
/// <see cref="EmailSendResult"/>. Sends multipart (plain text + HTML). Never logs the recipient address, credentials or message body.</summary>
public sealed class SmtpEmailSender : IEmailSender
{
    private readonly EmailOptions _options;
    private readonly ILogger<SmtpEmailSender> _logger;

    public SmtpEmailSender(EmailOptions options, ILogger<SmtpEmailSender> logger)
    {
        _options = options;
        _logger = logger;
    }

    public async Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        if (!_options.Enabled)
            return new EmailSendResult(false, null, "Email sending is not configured (Email:Enabled is false).");
        if (string.IsNullOrWhiteSpace(_options.Host) || string.IsNullOrWhiteSpace(_options.FromEmail))
            return new EmailSendResult(false, null, "Email:Host and Email:FromEmail must be set.");
        if (!string.IsNullOrWhiteSpace(_options.User) && string.IsNullOrEmpty(_options.Password))
            return new EmailSendResult(false, null, "Email:Password must be supplied (user-secrets or Email__Password) when Email:User is set.");

        try
        {
            using var mail = new MailMessage
            {
                From = new MailAddress(_options.FromEmail, string.IsNullOrWhiteSpace(_options.FromName) ? null : _options.FromName),
                Subject = message.Subject,
                SubjectEncoding = Encoding.UTF8
            };
            mail.To.Add(string.IsNullOrWhiteSpace(message.ToName) ? new MailAddress(message.ToEmail) : new MailAddress(message.ToEmail, message.ToName));
            mail.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(message.TextBody, Encoding.UTF8, MediaTypeNames.Text.Plain));
            mail.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(message.HtmlBody, Encoding.UTF8, MediaTypeNames.Text.Html));

            using var client = new SmtpClient(_options.Host, _options.Port)
            {
                EnableSsl = _options.EnableSsl,
                DeliveryMethod = SmtpDeliveryMethod.Network,
                Timeout = Math.Max(1, _options.TimeoutSeconds) * 1000
            };
            if (!string.IsNullOrWhiteSpace(_options.User))
            {
                client.UseDefaultCredentials = false;
                client.Credentials = new NetworkCredential(_options.User, _options.Password);
            }

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(Math.Max(1, _options.TimeoutSeconds)));
            await client.SendMailAsync(mail, timeout.Token).ConfigureAwait(false);
            return new EmailSendResult(true, null, null);
        }
        catch (Exception ex)
        {
            // Log only the failure kind and SMTP status: exception messages can echo the recipient address.
            var status = ex is SmtpException smtp ? smtp.StatusCode.ToString() : ex.GetType().Name;
            _logger.LogWarning("SMTP email send via {SmtpHost}:{SmtpPort} failed: {SmtpStatus}", _options.Host, _options.Port, status);
            return new EmailSendResult(false, null, $"SMTP send failed ({status}).");
        }
    }
}
