using System.Net;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>AUTH-002: dependency-free email verification email (HTML + plain text), same approach as <see cref="PasswordResetEmailTemplate"/>.
/// Every dynamic value is HTML-encoded. Never contains the stored token hash; the support line is shown only when configured.</summary>
internal static class EmailVerificationEmailTemplate
{
    public const string Subject = "Verify your SpocOrbit email address";
    public const string Tagline = "Connect Marketing. Accelerate Growth.";

    /// <summary>Builds the email. <paramref name="frontendUrl"/> is the trusted, configured web app base URL (also hosts the logo).</summary>
    public static (string Subject, string Html, string Text) Build(string? displayName, string verifyLink, int expiryHours, string frontendUrl, string? supportEmail)
    {
        string E(string v) => WebUtility.HtmlEncode(v);
        var name = string.IsNullOrWhiteSpace(displayName) ? "there" : displayName.Trim();
        var expiry = expiryHours == 1 ? "1 hour" : $"{expiryHours} hours";
        var logo = $"{frontendUrl.TrimEnd('/')}/brand/spocorbit-logo.png";
        var hasSupport = !string.IsNullOrWhiteSpace(supportEmail);

        var html =
            "<div style=\"font-family:Arial,sans-serif;color:#1b1340;max-width:560px;margin:0 auto;padding:24px\">" +
            $"<div style=\"text-align:center\"><img src=\"{E(logo)}\" alt=\"SpocOrbit\" width=\"180\" style=\"height:auto;border:0\" />" +
            $"<div style=\"font-size:12px;color:#5b5675\">{E(Tagline)}</div></div>" +
            "<h1 style=\"font-size:22px\">Verify your email address</h1>" +
            $"<p>Hi {E(name)},</p>" +
            "<p>Thank you for creating an account with SpocOrbit. Please verify your email address to activate your account.</p>" +
            $"<p><a href=\"{E(verifyLink)}\" style=\"display:inline-block;background:#5b21d6;color:#ffffff;padding:12px 28px;border-radius:6px;text-decoration:none;font-weight:bold\">Verify My Email</a></p>" +
            $"<p>This link will expire in <b>{E(expiry)}</b> and can be used only once.</p>" +
            "<p>If you didn't create this account, you can safely ignore this email.</p>" +
            (hasSupport ? $"<hr style=\"border:0;border-top:1px solid #e5e1f2\" /><p style=\"text-align:center\">Need help? Contact <a href=\"mailto:{E(supportEmail!.Trim())}\">{E(supportEmail.Trim())}</a></p>" : string.Empty) +
            "</div>";

        var text =
            $"SpocOrbit - {Tagline}\n\nVerify your email address\n\nHi {name},\n\n" +
            "Thank you for creating an account with SpocOrbit. Please verify your email address to activate your account.\n\n" +
            $"Verify My Email: {verifyLink}\n\n" +
            $"This link will expire in {expiry} and can be used only once.\n" +
            "If you didn't create this account, you can safely ignore this email." +
            (hasSupport ? $"\n\nNeed help? Contact {supportEmail!.Trim()}" : string.Empty);

        return (Subject, html, text);
    }
}
