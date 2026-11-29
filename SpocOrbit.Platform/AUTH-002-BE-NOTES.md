# AUTH-002-BE — Account Email Verification

## Endpoints (`/api/v1/auth`)
| Method | Route | Auth | Rate limit | Success | Failures |
|---|---|---|---|---|---|
| POST | `verify-email` `{ token }` | anonymous | `email-verification` (10 / 15 min / IP, shared with resend) | 200 `payload: { status: "verified" \| "alreadyVerified" }` | 422 malformed token, or `errors.code` = `AUTH.VERIFY_TOKEN_INVALID` / `AUTH.VERIFY_TOKEN_EXPIRED` / `AUTH.VERIFY_TOKEN_USED`; 429 |
| POST | `resend-verification` `{ email }` | anonymous | `email-verification` | 200, always: "If an account needs verification, a new verification link has been sent." | 422 malformed email, 429 (`Retry-After`) |

No validate (GET) endpoint: the web app's `/verify-email?token=` page POSTs on load, which covers every state. Link-prefetching mail scanners only GET the SPA route and cannot consume the token.

**Contract changes:**
- `UserProfile` gains `emailVerified` (additive). It is returned by register, login, refresh, `me` and OAuth.
- The `register` message is now "Account created. Please check your email to verify your address."
- Ship AUTH-002-FE together with this backend, because restricted actions now return 403 for pending users.

## Behaviour
- **Status:** the existing `users.status` column is reused.
  - Register now creates `PendingVerification` (0). Verification moves it to `Active` (1) and sets the new `users.email_verified_at`.
  - The update is conditional on `status = 0`, so Suspended/Disabled accounts are never re-activated.
  - Accounts created before AUTH-002 are `Active` and treated as verified. Their `email_verified_at` stays NULL.
- **Token:** 32 random bytes (base64url). Only the SHA-256 hash is stored, in the new `email_verification_tokens` table (V081).
  - It expires after `Auth:EmailVerificationHours` (default 24).
  - It is single use.
  - Issuing a new link marks all older active links as used, so only the newest link works.
- **Verify is atomic.** `EmailVerificationTokenRepository.ConsumeAndVerifyAsync` runs one transaction:
  1. A conditional token update consumes the token.
  2. The user status changes from pending to active.
  3. The user's other links are invalidated.

  A concurrent request that loses the race gets `alreadyVerified`. An already-verified account gets `alreadyVerified` with no token change.
- **Registration:** the email is sent after the user, organization and membership rows are persisted. Any failure is logged by user id and never fails registration; the user can resend. The user is signed in as pending.
- **Resend:** silent (same 200) for an unknown or already-verified account and for per-account throttling. Per-account limits are DB-based, so they hold across instances:
  - cooldown `Auth:EmailVerificationCooldownSeconds` (60)
  - rolling limit `Auth:EmailVerificationMaxPerWindow` (5) per `Auth:EmailVerificationWindowMinutes` (60)
- **OAuth:** signing in with a provider whose email matches a pending account marks that account verified and invalidates its links. New OAuth accounts are created `Active`, as before.
- **Forgot password (changes UTH-001):** `PendingVerification` accounts are now eligible. A reset does not mark the email verified.

## Verified-email access policy
- **Mechanism:** MediatR requests that implement `IRequiresVerifiedEmail` are checked by `VerifiedEmailBehaviour`.
  - The check reads the stored status, not the JWT, so a new verification takes effect immediately with no new sign-in.
  - Unverified callers get **403** with `errors.code = AUTH.EMAIL_NOT_VERIFIED`.
- **Restricted capabilities (product-approved, 2026-11-21):**
  - `CreateWebsiteRequest`: `POST /api/v1/websites`
  - `CreateCrawlJobRequest`: start a crawl
- **Never restricted:** sign-in, refresh, sign-out, `me`, verify, resend, forgot/reset/change password and all reads.
- **Open question for the reviewer:** whether `SetCrawlScheduleRequest` should also be restricted. It currently is not.

## Configuration (no secrets; all have in-code defaults, so appsettings is unchanged)
- `Auth:FrontendUrl` already exists and is the trusted base for links. If it is empty, no link is sent and a warning is logged.
- New settings:
  - `Auth:EmailVerificationHours` = 24
  - `Auth:EmailVerificationCooldownSeconds` = 60
  - `Auth:EmailVerificationMaxPerWindow` = 5
  - `Auth:EmailVerificationWindowMinutes` = 60
- `Email:SupportEmail` (optional support line in the email).

## Logging
Events log `{UserId}` only:
- verification email sent / not delivered (`{EmailError}`)
- email verified, including via external sign-in
- resend suppressed (`cooldown` / `window`)

The raw token, the link and the email address are never logged.

## Database
`V081__email_verification.sql` is forward-only, additive and idempotent:
- nullable `users.email_verified_at`
- table `email_verification_tokens`, with a unique index on `token_hash` and an index on `(user_id, created_at)`

## Accepted risks / known limits
- The email is sent inline (no queue/outbox), so registration and resend take longer for real accounts. Delivery failures cannot be shown to the user without revealing that the account exists.
- The per-IP limiter is in-memory (per instance). The per-account limits are DB-backed.
- The token is in the SPA query string. The web app should replace its history entry after the POST.
- Registration inserts are not one transaction (pre-existing).

## Noted, not fixed (out of scope)
- CLAUDE.md names the frontend `devgrowth-web/`, but the folder is `SpocOrbit-web/`.
- The `register`, `login`, `refresh`, `logout` and `me` actions still call `IAuthService` directly instead of through MediatR (pre-existing).

## Email-verified page fields (AUTH-002 FE `/email-verified`)
`UserProfile` (every profile response: register, login, refresh, OAuth, `GET /v1/auth/me`) gains two additive, optional fields:
- `emailVerifiedAt` (ISO 8601, nullable): the stored `users.email_verified_at`. Null for grandfathered accounts.
- `accountStatus` (string): `pendingVerification` | `active` | `suspended` | `disabled`, mapped from `UserStatus` by `AccountStatuses.From`.

There is no new endpoint, table or migration. Existing clients ignore the new fields. A single private `AuthService.ToProfile` now builds every profile.
