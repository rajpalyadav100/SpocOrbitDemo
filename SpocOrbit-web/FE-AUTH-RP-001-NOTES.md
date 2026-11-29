# FE-AUTH-RP-001 — Set a New Password page (public layout + UTH-001 API)

## What changed
- `/reset-password` now renders inside `PublicLayout` (shared `PublicHeader` / `PublicFooter`), not the standalone `AuthShell` card.
- Sections, in the reference order: hero heading ("Set a New **Password**") + Create New Password card beside the illustration and "You're Almost Done!" → Password Requirements (`ResetRequirements`) → Need Help? (`ForgotHelpPanel` with `RESET_HELP` → `/contact`) → final CTA (`FeatureFinalCta` → `/register`).
- `ResetPasswordCard` holds the UTH-001 state machine unchanged:
  - The token is checked with `GET /v1/auth/reset-password/validate` before the form shows.
  - The submit is `POST /v1/auth/reset-password` with `{ token, newPassword, confirmPassword }`, guarded by `inFlight`.
  - Errors are mapped by `toPasswordError`.
  - Once a final state is reached, the token is removed from memory and from the URL.
- **Result states render inside the card slot.** Checking, check failed, expired, invalid and success appear there, and the rest of the page stays visible. Success shows "Continue to Sign In" → `/login`. Expired and invalid show "Request a New Link" → `/forgot-password`.
- "You're Almost Done!" is static design copy. Confirmed success is shown only in the card, after the API resolves.
- **Checklist:** `ResetPasswordChecklist` shows the design's 4 rows over the 5 shared rules in `passwordPolicy.ts`. Row 2 is met only when both the uppercase and lowercase rules pass. The shared `PasswordPolicy` (used by Change Password) is unchanged.
- **Page title:** `routeTitles` now reads "Set a new password".

## Cross-repo contract (BE + FE)
- **Backend:** `ResetTokenStatus` gains `MaskedEmail`, returned only for a usable token. Example: `rajpal@example.com` → `ra****@example.com`. The full address is never returned. The test is `ValidateResetToken_UsableToken_ReturnsMaskedEmail_NeverTheFullAddress`.
- **Frontend:** `ValidateResetTokenResult` gains `maskedEmail?` and `expiresAt?`. The Account Email panel is hidden when `maskedEmail` is absent, so deploying the FE before the BE is safe.

## Shared, additive changes
- `PasswordField`: optional `requiredMark`, passed through to `Field`.
- `ForgotHelpPanel`: optional `content` and `id` props. The defaults keep Forgot Password's output identical.

## Assets
- `public/marketing/auth/reset-password-hero.webp` (452×468) was cropped from the approved screenshot. Replace it with the source asset at the same path and size when design supplies it. The crop is soft on high-DPI screens.

## Open questions / notes (not fixed here)
- **Unicode policy mismatch:** the FE rules are ASCII (`[A-Z]`, `[^A-Za-z0-9]`), but the BE uses `char.IsUpper` / `char.IsLetterOrDigit`. For example, "É" counts as a special character on the FE. The BE stays authoritative: a password it rejects returns a 422, which is shown on the New Password field.
- **Stale e2e steps:** in `e2e/password-flows.spec.ts`, the Forgot Password steps ("Forgot your password?", "Email address", "Check your email") were already stale after FE-AUTH-FP-001. Only the reset steps were updated here.
- **Unused exports:** `AuthShell` and `LockIllustration` are no longer used by this page. `LockIllustration` may now be unused anywhere; it was left in place.
