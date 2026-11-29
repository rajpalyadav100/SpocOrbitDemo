# AUTH-002-FE — Account email verification screens

## Screens → code
| # | Screen | Where |
|---|---|---|
| 1 | Registration / Sign Up | `features/auth/RegisterPage.tsx` — matched to Figma (see "Register form" below) and routes to Screen 2 when pending |
| 2 | Check Your Email | `features/auth/CheckEmailPage.tsx` (`/verify-email/sent`) |
| 3 | Email link target | `features/auth/VerifyEmailPage.tsx` (`/verify-email?token=…`) |
| 4, 5, 7, 8 | Verified / Already verified / Expired / Invalid | States of `VerifyEmailPage` (not routes), rendered with `AuthStatus` |
| 6 | Resend (rate limit) | `features/auth/ResendVerificationPage.tsx` (`/verify-email/resend`) |
| 9 | Access restriction | `components/VerificationRequiredDialog.tsx`, mounted by `AppShell` on `EMAIL_VERIFICATION_REQUIRED_EVENT` |
| 10 | Status indicators | `components/VerificationStatusBadge.tsx` (shown in `UserMenu`, plus a "Verify email" item while unverified) |
| 11 | Toasts / messages | `features/auth/verificationMessages.ts` + existing `components/Toast.tsx` |

Shared: `features/auth/useResendVerification.ts` (single request, cooldown, toasts) used by Screens 2, 6 and 9;
`refreshCurrentUser` thunk in `authSlice` (re-reads `/me` without ending the session on failure).

## Backend contract (aligned with `../SpocOrbit.Platform/AUTH-002-BE-NOTES.md`)
- `UserProfile.emailVerified: boolean` on register / login / refresh / me / OAuth. Missing field still reads as verified.
- `POST /v1/auth/verify-email { token }` → 200 `{ status: 'verified' | 'alreadyVerified' }`; failures are 422 with
  `errors.code` `AUTH.VERIFY_TOKEN_EXPIRED` (→ Screen 7) or `AUTH.VERIFY_TOKEN_INVALID` / `AUTH.VERIFY_TOKEN_USED` / malformed (→ Screen 8); 429.
- `POST /v1/auth/resend-verification { email }` → always 200 (generic); 422 malformed email; 429 with `Retry-After`.
  Server cooldown 60 s (matches the UI default).
- Restricted capabilities (product-approved): **create website** (`POST /v1/websites`) and **start a crawl**. They answer
  403 with `errors.code = AUTH.EMAIL_NOT_VERIFIED`, which opens the Screen 9 dialog. All reads, sign-out, verify and
  resend stay allowed.
- **Frontend block (PO decision, 2026-11-21):** while `emailVerified` is false the whole app shell is covered by the
  Screen 9 dialog. It has no close button and ignores Escape, and offers Resend, Go to Verification and Sign out only. It lifts
  as soon as the account state reads verified (re-read on tab focus and on any 403 `AUTH.EMAIL_NOT_VERIFIED`).
  While blocked, `AppShell` renders **no page** (the `<Outlet/>` is withheld) and the frame behind the dialog is `inert` +
  `aria-hidden`. Deleting the dialog in devtools therefore shows an empty frame and no page loads data.
  This is still a browser-side control: someone who edits the JavaScript state or calls the API directly can get past it.
  Real enforcement must be in the backend. Today the API restricts only create-website and start-crawl; read APIs stay open.

## Security notes
- POST (not GET) consumes the token, so mail scanners that prefetch the page cannot use it up.
- The token lives only in component state; it is never stored, logged or put in Redux, is sent once (ref guard, safe
  under StrictMode), and is removed from the URL when the outcome is final. Malformed tokens never reach the API.
- Success is shown only after the backend confirms and `/me` has been re-read.
- The UI countdown is advisory; the backend rate limit is authoritative. Anonymous resend feedback is generic.
- Both endpoints are in the client's `NO_REFRESH` list.

## Register form (Figma Screen 1)
- Design-only change: all existing fields and validation are kept (Full name, Email, Organization name, Password,
  Confirm password; social sign-in buttons stay). Restyled to Figma: icon inputs with hidden labels, show/hide on both
  passwords (`PasswordField`), subtitle "Get started with SpocOrbit.", "Create Account", "Already have an account? Sign In".
- Terms/Privacy checkbox from the Figma is required client-side. Consent is not sent to the backend (no field in the
  contract); if it must be recorded, AUTH-002-BE needs `acceptedTerms`.
- Password uses the shared UTH-001 policy (`passwordPolicy.ts`) with the live `PasswordPolicy` checklist under the
  password fields (8+ chars, upper, lower, number, special); the backend must enforce the same rules on register. Terms/Privacy links use `VITE_TERMS_URL` / `VITE_PRIVACY_URL`
  (default `/terms`, `/privacy`, which have no pages yet).

## Config
`VITE_VERIFY_LINK_EXPIRY_HOURS` (default 24) and `VITE_RESEND_COOLDOWN_SECONDS` (default 60), typed in `vite-env.d.ts`.
Not added to `.env.example` in this change because the story asked for no config edits.

## Review follow-up (story gap check)
- A 429 from verify-email now shows `VERIFY_MESSAGES.verifyRateLimited` (it used to show the resend wording). The retry view is
  covered for 429 and network failure in `VerifyEmailPage.test.tsx`.
- `.env.example` is still not updated (no config edits in scope).
- Still waiting on PO: (1) AC10 text vs the whole-app block; (2) whether the backend must protect more endpoints (reads are open);
  (3) whether unverified users may sign in (the two open items below disagree).

## Open items
- [x] AUTH-002-BE contract aligned (verify statuses, token codes incl. USED, 403 policy: create website + start crawl).
- [ ] BE: the UI blocks the whole app for unverified users, but the API only restricts create-website / start-crawl. Decide whether more endpoints need `IRequiresVerifiedEmail`. Crawl schedules are already an open question.
- [x] Unverified users can sign in (BE signs them in as pending); no LoginPage change needed.
- [ ] PO: can unverified users sign in? If not, LoginPage needs a branch for the login error code.
- [ ] Backend exposes only verified/pending, so the `Unverified` indicator is not shown yet.
- [ ] Visual review of every screen against Figma; E2E scenarios 1–13 against the real API.
- [ ] BE: confirm `POST /v1/auth/register` enforces the same password policy as reset/change password.
