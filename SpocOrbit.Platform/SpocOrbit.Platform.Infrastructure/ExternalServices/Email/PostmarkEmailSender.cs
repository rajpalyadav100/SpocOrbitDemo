using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Ports.Out;
using Microsoft.Extensions.Logging;

namespace SpocOrbit.Platform.Infrastructure.ExternalServices.Email;

/// <summary>DG-MON-002: sends transactional email via Postmark's HTTP API. Off by default
/// (EmailOptions.Enabled=false) — never attempts a send until deliberately configured. Never throws:
/// every failure mode comes back as EmailSendResult.Success=false so ReportingService can record it
/// (DG-MON-002 testing task: "Email failure/retry tests").</summary>
public sealed class PostmarkEmailSender : IEmailSender
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _client;
    private readonly EmailOptions _options;
    private readonly ILogger<PostmarkEmailSender> _logger;

    public PostmarkEmailSender(HttpClient client, EmailOptions options, ILogger<PostmarkEmailSender> logger)
    {
        _client = client;
        _options = options;
        _logger = logger;
    }

    public async Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        if (!_options.Enabled)
            return new EmailSendResult(false, null, "Email sending is not configured (Email:Enabled is false).");
        if (string.IsNullOrWhiteSpace(_options.ApiKey) || string.IsNullOrWhiteSpace(_options.FromEmail))
            return new EmailSendResult(false, null, "Email:ApiKey and Email:FromEmail must be set.");

        try
        {
            var payload = new PostmarkRequest
            {
                From = string.IsNullOrWhiteSpace(_options.FromName) ? _options.FromEmail : $"{_options.FromName} <{_options.FromEmail}>",
                To = string.IsNullOrWhiteSpace(message.ToName) ? message.ToEmail : $"{message.ToName} <{message.ToEmail}>",
                Subject = message.Subject,
                HtmlBody = message.HtmlBody,
                TextBody = message.TextBody,
                MessageStream = "outbound"
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, "email")
            {
                Content = JsonContent.Create(payload, options: JsonOptions)
            };
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            request.Headers.Add("X-Postmark-Server-Token", _options.ApiKey);

            using var response = await _client.SendAsync(request, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                _logger.LogWarning("Email send failed with {Status}: {Body}", response.StatusCode, body);
                return new EmailSendResult(false, null, $"Provider returned {(int)response.StatusCode}");
            }

            var result = await response.Content.ReadFromJsonAsync<PostmarkResponse>(JsonOptions, ct).ConfigureAwait(false);
            return new EmailSendResult(true, result?.MessageID, null);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Email send threw for {ToEmail}", message.ToEmail);
            return new EmailSendResult(false, null, ex.Message);
        }
    }

    private sealed class PostmarkRequest
    {
        [JsonPropertyName("From")] public string From { get; set; } = string.Empty;
        [JsonPropertyName("To")] public string To { get; set; } = string.Empty;
        [JsonPropertyName("Subject")] public string Subject { get; set; } = string.Empty;
        [JsonPropertyName("HtmlBody")] public string HtmlBody { get; set; } = string.Empty;
        [JsonPropertyName("TextBody")] public string TextBody { get; set; } = string.Empty;
        [JsonPropertyName("MessageStream")] public string MessageStream { get; set; } = "outbound";
    }

    private sealed class PostmarkResponse
    {
        public string? MessageID { get; set; }
    }
}
