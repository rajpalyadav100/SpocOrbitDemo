# FE-AUTH-FP-001 — Forgot Password page (public layout + UTH-001 API)

## What changed
- `/forgot-password` now renders inside `PublicLayout` (shared `PublicHeader` / `PublicFooter`), not the standalone `AuthShell` card.
- Sections, in the reference order: hero heading + Reset Password card beside the illustration → How It Works (`HowItWorks`) → Still Need Help (`ForgotHelpPanel` → `/contact`) → final CTA (`FeatureFinalCta` → `/register`).
- The form keeps the UTH-001 behaviour: `forgotPassword()` → `POST /v1/auth/forgot-password`, trimmed email, `inFlight` guard, `toPasswordError` mapping (429 `Retry-After`, network, 5xx).
- **Security fix:** the old success screen echoed the address ("We have sent a password reset link to {email}") and the toast said the link had been sent. Both are replaced with the generic `PASSWORD_MESSAGES.resetRequestAccepted`. The address is never rendered and stays only in component state (for Resend).
- Resend calls the same API with the last address. The cooldown is the backend's 429 + `Retry-After`; there is no client-side timer.
- No success toast: the inline `role="status"` block is the confirmation (avoids a double announcement). Error toasts remain, as in UTH-001.

## Shared, additive changes
- `Field`: optional `requiredMark` (visual `*`, `aria-hidden`; pair with `required`).
- `HowItWorksContent.description` is optional; `HowItWorks` renders the subheading only when it is set.

## Assets
- `public/marketing/auth/forgot-password-hero.webp` (464×442) was cropped from the approved screenshot. Replace it with the source asset at the same path and size when design supplies it. The crop is soft on high-DPI screens.

## Open questions / notes (not fixed here)
- Confirm with the BE owner that 429 + `Retry-After` is the full resend policy.
- `VITE_RESET_LINK_EXPIRY_MINUTES` was used only by the old success copy (not in the new design). Its declaration in `vite-env.d.ts` is now unused; it was left in place.
- `EnvelopeLockIllustration` in `AuthStatus.tsx` is now unused (its only consumer was the old page); it was left in place.
- Login, Register and Reset Password still use `AuthShell`, so they look different from this page (the story forbids combining them).
