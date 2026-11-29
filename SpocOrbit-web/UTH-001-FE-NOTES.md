# UTH-001-FE — Password management screens

## Screens → code
| # | Screen | Where |
|---|---|---|
| 1 | Login with Forgot Password | `features/auth/LoginPage.tsx` (`/login`) |
| 2–3 | Forgot request / Request sent | `features/auth/ForgotPasswordPage.tsx` (`/forgot-password`; Screen 3 is a state shown only after the API accepts) |
| 4–8 | Email link / New password / Success / Expired / Invalid | `features/auth/ResetPasswordPage.tsx` (`/reset-password?token=…`; states, not routes) |
| 9–10 | Change password / Success | `features/auth/ChangePasswordPage.tsx` (`/settings/password`, protected, in AppShell) |
| 11 | Password policy | `features/auth/passwordPolicy.ts` + `components/PasswordPolicy.tsx` |
| 12 | Toasts / messages | `features/auth/passwordMessages.ts` + existing `components/Toast.tsx` |

Shared: `components/PasswordField.tsx` (show/hide toggle), `features/auth/AuthStatus.tsx` (result screens),
`Field` gained optional `icon`, `labelHidden`, `endAdornment` and `describedBy`.

## Assumed backend contract (UTH-001-BE must confirm)
- `GET /v1/auth/reset-password/validate?token=` → 200 `{ status: 'valid' | 'expired' | 'invalid' }` (used → `invalid`).
  4xx with `errors.code` `AUTH.RESET_TOKEN_EXPIRED` / `AUTH.RESET_TOKEN_INVALID` (or 410) is also understood.
- `POST /v1/auth/forgot-password { email }` → always 200 (generic); 429 when rate limited (`Retry-After` shown if sent).
- `POST /v1/auth/reset-password { token, newPassword }` → 200; failures use the codes above or `errors.newPassword`.
- `POST /v1/auth/change-password { currentPassword, newPassword }` → 200 `{ sessionRevoked: boolean }`.
  A wrong current password must be **422** (`errors.currentPassword` / `AUTH.CURRENT_PASSWORD_INCORRECT`), not 401,
  because a 401 triggers the client's refresh/session-expired path.
- Policy: ≥ 8 chars, upper, lower, digit, a character outside `[A-Za-z0-9]`.
- Reset link format `{frontend}/reset-password?token={base64url}`; token TTL should be 30 min (backend default is 2 h today).

## Security notes
- The reset token lives only in component state; it is never stored, logged or put in Redux, and is removed from the
  URL once the flow is final (expired, invalid or success). Malformed tokens never reach the API.
- Public reset endpoints are in the client's `NO_REFRESH` list.
- "Remember me" stores only the email (`spocorbit.auth.rememberedEmail`); no tokens in JS.

## Config
`VITE_RESET_LINK_EXPIRY_MINUTES` (default 30) sets the expiry text on "Check your email".
Not added to `.env.example` in this change because the story asked for no config edits.

## Open items
- [ ] UTH-001-BE endpoints, codes, policy, rate limiting, email sending, 30-min TTL.
- [ ] PO: Screen 3 copy "We have sent…" vs "don't claim the account exists".
- [ ] PO: GitHub sign-in removed from Login per Figma (still on Register).
- [ ] Designer: exported envelope/lock illustration (composed from icons for now) and exact Figma specs.
- [ ] Visual review of every screen against Figma; E2E scenarios 1–10 against the real API.
