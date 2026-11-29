# UTH-001-BE — Password Reset / Forgot Password & Change Password

## Endpoints (`/api/v1/auth`)
| Method | Route | Auth | Rate limit | Success | Failures |
|---|---|---|---|---|---|
| POST | `forgot-password` `{ email }` | anonymous | `password-reset` (10 / 15 min / IP, shared with validate + reset) | 200, always: "If an account exists for this email, a password reset link has been sent." | 422 malformed email, 429 |
| GET | `reset-password/validate?token=` | anonymous | `password-reset` | 200 `payload: { status: "valid", expiresAt }` | 422 `errors.code` = `AUTH.RESET_TOKEN_INVALID` / `AUTH.RESET_TOKEN_EXPIRED` / `AUTH.RESET_TOKEN_USED`, 429 |
| POST | `reset-password` `{ token, newPassword, confirmPassword }` | anonymous | `password-reset` | 200 | 422 policy / mismatch (field errors) or token code (as above), 429 |
| POST | `change-password` `{ currentPassword, newPassword, confirmPassword }` | **required** | `password-change` (10 / 15 min / user) | 200 | 401 not signed in; 422 policy / mismatch / `AUTH.CURRENT_PASSWORD_INCORRECT` / `AUTH.PASSWORD_NOT_SET`, 429 |

Unexpected failures go to the standard 500 envelope ("An unexpected error occurred."). No internal details, account existence, passwords or tokens are returned.

**Breaking change for the web app:** `reset-password` now requires `confirmPassword` and enforces the password policy. Ship UTH-001-FE (`authApi.resetPassword`) together with this backend.

## Behaviour
- **Eligibility (updated by AUTH-002):** `PendingVerification` accounts now also get an email; the reset does not verify the email address. See `AUTH-002-BE-NOTES.md`.
- **Original eligibility:** only `Active` users get an email. That includes OAuth-only users (null `password_hash`), who can set a first password this way. Unknown, pending, suspended and disabled accounts are skipped silently.
- **Token:** 32 random bytes (base64url). Only the SHA-256 hash is stored, in the existing `password_reset_tokens` table (V003; no migration).
  - It expires after `Auth:PasswordResetMinutes` (default 30).
  - A new request marks the user's older active tokens as used.
  - There is a per-account cooldown of `Auth:PasswordResetCooldownSeconds` (default 60).
- **Reset is atomic:** one transaction (`PasswordResetTokenRepository.ConsumeAndSetPasswordAsync`) does all of the following:
  1. A conditional `UPDATE … WHERE used_at IS NULL AND expires_at > now` consumes the token.
  2. The password hash is set.
  3. The user's other reset tokens are invalidated.
  4. All of the user's refresh tokens are revoked.

  A concurrent request for the same token gets `RESET_TOKEN_USED`.
- **Change Password:** the account comes from the JWT principal only. **Existing sessions are kept** (product decision): no refresh tokens are revoked and the cookies are untouched.
- **Password policy:** `Application/Validators/PasswordPolicy.cs` is the single authoritative policy used by Reset and Change: 8–128 characters, plus at least one uppercase letter, one lowercase letter, one digit and one special character. Validation failures return one message per failed rule, keyed by `NewPassword`.
- **Email:** `PasswordResetEmailTemplate` (HTML + text) is sent through the existing `IEmailSender`. It contains:
  - the logo from `{Auth:FrontendUrl}/brand/spocorbit-logo.png` and the tagline
  - a "Hi {name}" greeting, the CTA, the expiry and a single-use line
  - the support line, only when `Email:SupportEmail` is set

  Delivery failures are logged (user id + provider error) and never change the API response.

## Configuration (no secrets; all have in-code defaults)
- `Auth:FrontendUrl` (already present). If it is empty, no link is sent and a warning is logged.
- `Auth:PasswordResetMinutes` = 30. Replaces the old `Auth:PasswordResetHours`, which was not set in any appsettings.
- `Auth:PasswordResetCooldownSeconds` = 60.
- `Email:SupportEmail` (empty means the line is hidden).
- **Transport:** `Email:Provider` = `Smtp` (configured), using `SmtpEmailSender` with the in-box `System.Net.Mail`.
  - Settings: `Host` smtpout.secureserver.net, `Port` 587, `EnableSsl` true (STARTTLS), `User`/`FromEmail` info@spocdev.com.
  - `Email:Password` is a secret. It lives in WebApi user-secrets for Development; set the `Email__Password` environment variable elsewhere. It is never put in appsettings.
  - Any other `Provider` value keeps the Postmark HTTP sender (`ApiKey` via user-secrets/env).

## Accepted risks / known limits
- **Timing:** sending the email inline makes requests for registered addresses slower. This is mitigated by the per-IP limit, and there is no queue/outbox by design.
- **Delivery failures cannot be surfaced** to the caller without revealing that the account exists.
- **Access JWTs** (15 min) stay valid after a reset or change, because there is no security stamp. Refresh tokens are revoked on reset only.
- **Change Password keeps other sessions**, so a hijacked session is not evicted.
- **Validate takes the token in the query string,** as the story specifies. App request logging omits query strings, but proxy logs may capture it. Short TTL and single use limit the exposure.
- **The rate limiter is in-memory**, i.e. per instance.
- **Registration does not apply the policy yet** (follow-up).

## Noted, not fixed (out of scope)
- CLAUDE.md lists the cookie names as `dg_access/dg_refresh`, but appsettings uses `so_*`.
- The other `AuthController` actions still call `IAuthService` directly rather than going through MediatR.
- `PostmarkEmailSender` logs the recipient address when a send throws (pre-existing).
