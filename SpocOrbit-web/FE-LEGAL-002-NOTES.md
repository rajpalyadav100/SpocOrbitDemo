# FE-LEGAL-002 — Public Terms & Conditions page (`/terms`)

## What changed
- New public route `/terms` (`features/legal/TermsPage`) inside `PublicLayout`, replacing the `/terms` placeholder (removed from `PUBLIC_PLACEHOLDERS`). `TERMS_PATH` added to `publicNav.ts` and used by the footer, whose Legal › Terms & Conditions link gets the active purple pill (`NavLink` + `.is-active`). Register's `VITE_TERMS_URL || '/terms'` link now lands on the real page.
- Built to `17_SpocOrbit Terms & Conditions Page.png`, in order: hero (Legal pill, "Terms & **Conditions**", description, calendar + last updated, illustration); On This Page (13 items) + "Questions About These Terms?" | 13 numbered cards; purple CTA "Use SpocOrbit with Confidence" (document icon, growth art).
- All copy, icons and destinations: `features/legal/termsContent.ts` (verbatim from the approved story).
- Reuse of FE-LEGAL-001 (no duplicated markup). These were made generic and the Privacy page now passes its own content; its output is unchanged:
  - `PolicyHero`: content, date and illustration props.
  - `PolicySection`: `contactItems` / `contactLabel` props, plus optional in-text `links`.
  - `ContactInfoRow`: `ariaLabel` prop.
  - `PrivacyQueriesCard` → `LegalQueriesCard` (props).
  - `useSectionNav`: the click / scroll-spy / deep-link logic previously inline in `PrivacyPolicyPage`.
  - `legalContent.ts`: shared types plus `resolveLegalDate`, `resolveEmail`, `mailtoFor`.
  - `LegalHeroArt`: the laptop, logo, plant and checklist sheet from the Privacy SVG. Privacy adds the shield; Terms adds the gavel (`TermsHeroIllustration`).
- New icons: `Handshake`, `DatabaseLock`, `Power`, `Scale`. Styles: FE-LEGAL-002 block in `styles/privacy.scss`.
- `vite-env.d.ts`: `VITE_TERMS_SUPPORT_EMAIL`, `VITE_LEGAL_EMAIL`, `VITE_TERMS_LAST_UPDATED`.

## Behaviour
- Nav: smooth scroll (instant under reduced motion), `#hash` via `replaceState`, focus to the section heading, `aria-current="location"`. Scroll-spy updates only when the active id changes. Default: Acceptance of Terms. Below 992px: a sticky chip strip.
- Support card: `mailto:support@spocdev.com`. §13: `mailto:legal@spocdev.com`, `tel:+919876543210` and the address, which opens `CONTACT_CONFIG.mapUrl` in a new tab.
- In-text references: "Privacy Policy" (§1, §7) → `/privacy-policy`; "Pricing page" (§4) → `/pricing`. They are styled as body text (as in the reference), revealed on hover and focus.
- Start Free Trial (header, CTA): `useTrialPath` (`/register` signed out).
- Last updated: `VITE_TERMS_LAST_UPDATED` (ISO) or the approved `2026-11-19`, formatted in UTC.

## Open items / blockers
- **Hero illustration:** an inline recreation (gavel included), not pixel-identical artwork. Swap in official artwork if design supplies it.
- **In-text links:** the reference shows them as plain text. Design to confirm the hover / focus treatment.
- **Legal sign-off:** copy is verbatim from the story and reference. Change it only from an approved terms document.
- **Emails:** `support@spocdev.com` / `legal@spocdev.com` differ from `CONTACT_CONFIG.email` (`support@spocorbit.com`). Kept as designed and overridable through env. Phone and address still await sign-off (FE-CONTACT-001).
- `.env.example` was not updated (no configuration changes in this story). Add the three `VITE_*` keys there when config changes are allowed.
- Pre-existing, not fixed: `PublicHeader` overflows at about 1024px. `/cookies` and `/refund` remain placeholders.
- Not run as part of this change (per instructions): typecheck, lint, tests, build, visual comparison, PR screenshots.
