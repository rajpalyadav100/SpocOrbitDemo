# AUTH-002 — Verify Your Email page (public layout + existing AUTH-002 API)

## What changed
- `/verify-email` now renders inside `PublicLayout` (shared `PublicHeader` / `PublicFooter`), not the standalone `AuthShell` card.
- Sections, in the reference order: hero heading ("Verify Your **Email**") + Check Your Inbox card beside the illustration →
  Next Steps After Verification (`HowItWorks`) → Need Help? (`ForgotHelpPanel` with `VERIFY_HELP` → `/contact`) →
  final CTA (`FeatureFinalCta` → `useTrialPath()`, so signed-in users go to the dashboard, not a second sign-up).
- One page, two entries:
  - **No token** → pending state for the signed-in account. The address comes from `auth.user` (`/v1/auth/me`) and is read-only text, never an input. An account the backend reports as verified is redirected to the dashboard (FE-01). Signed-out visitors see generic copy, and Resend goes to `/verify-email/resend`.
  - **`?token=…`** → the existing AUTH-002 state machine, unchanged (`verifyEmail` once, ref guard, `refreshCurrentUser`, token stripped from the URL). It now lives in `VerifyEmailCard` and renders its result states inside the card slot (FE-AUTH-RP-001 precedent).
  - **Behaviour change:** a missing token used to show "Invalid link"; it now shows the pending state.
- Expired/invalid: "Send a New Verification Link" resends directly when signed in; when signed out it links to `/verify-email/resend`.
- Resend uses `useResendVerification` unchanged: one request at a time, cooldown from `cooldownSeconds` or 429 `Retry-After` (60 s fallback), toasts, plus an inline error/sent note.
- **Open My Email** (`openInbox.ts`): Gmail/Googlemail, Outlook/Hotmail/Live/MSN, Yahoo/Ymail and iCloud/me/mac open the webmail inbox in a new tab. Any other domain uses `mailto:` with a hint. Only the domain is inspected.
- **Routes:** `/verify-email/sent` redirects to `/verify-email`. Register, the UserMenu "Verify email" item and the blocking `VerificationRequiredDialog` now go to `/verify-email`. `CheckEmailPage` was removed (its behaviour lives in the card). `routeTitles`: "Verify your email".

## Assets
- `public/marketing/auth/verify-email-hero.webp` (465×476) was cropped from the approved screenshot. Replace it with the source asset at the same path and size when design supplies it. The crop is soft on high-DPI screens.
- The envelope + green check art in the card is inline SVG (`EnvelopeCheckArt` in `VerifyEmailCard.tsx`).

## Open questions / notes (not fixed here)
- **No status endpoint:** the story's suggested `GET /api/v1/auth/verification-status` does not exist. Status comes from `/me` (`emailVerified` / `emailVerificationStatus`). No duplicate API was added.
- **Resend response:** `POST /v1/auth/resend-verification` returns a generic 200 and may omit `cooldownSeconds`. The UI then uses the 60 s default, which matches the server's per-account cooldown. The backend stays authoritative.
- **Already verified, no token:** the account is redirected to the dashboard. The "Email already verified" message appears only as a link outcome.
- `AuthShell` / `EnvelopeBadgeIllustration` are still used by `/verify-email/resend` and the dialog. Left as is.
- **Still to do:** visual pixel comparison at 1440 / 768 / 375 against the reference, and attaching the PR screenshots.
