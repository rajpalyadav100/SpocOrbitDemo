# FE-LEGAL-001 — Public Privacy Policy page (`/privacy-policy`)

## What changed
- New public route `/privacy-policy` (`features/legal/PrivacyPolicyPage`) inside `PublicLayout`. It replaces the `/privacy` placeholder (removed from `PUBLIC_PLACEHOLDERS`). `/privacy` now redirects (`<Navigate replace>`) so old links, including Register's default `VITE_PRIVACY_URL` fallback, keep working.
- `PRIVACY_PATH` (publicNav.ts) is now `/privacy-policy`, so the footer's Legal › Privacy Policy link gets the active purple pill (`NavLink` + `.is-active`, from FE-SEC-001) on this page.
- Built to the approved reference. Sections, in order:
  1. Hero: Legal pill, "Privacy **Policy**", description, calendar + "Last updated: Nov 19, 2026", inline illustration (`PrivacyHeroIllustration`: plant, laptop with the official logo, shield and lock, Privacy Policy checklist card). No raster image is added; it reuses the shared laptop styles, `Plant` and `ShieldLock` (now exported from `security/SecurityHeroIllustration.tsx`, with an optional `className`).
  2. Two-column body: sticky "On This Page" card (11 items) and "Privacy Queries?" card | 11 numbered policy cards.
  3. Purple CTA "Your Privacy Matters" (shared `FeatureFinalCta` + `CtaGrowthArt`).
- All copy, icons and destinations live in `features/legal/privacyContent.ts`; the nav is derived from the same section list.
- New components: `PolicyHero`, `PrivacyHeroIllustration`, `OnThisPageNav`, `PrivacyQueriesCard`, `PolicySection`, `ContactInfoRow`, hook `useActiveSection`.
- Shared changes: `components/icons.tsx` (`Cookie`, `UserShare`, `UserCog`, `DatabaseClock`); `routeTitles.ts`; `vite-env.d.ts` / `.env.example` (`VITE_PRIVACY_EMAIL`, `VITE_PRIVACY_LAST_UPDATED`); `styles/privacy.scss` registered in `styles/index.scss`.
- Existing tests updated for the new path: `HomePage.test.tsx` (footer href), `routeTitles.test.ts`.

## Behaviour
- Nav click: smooth scroll (instant under `prefers-reduced-motion`) to the section, hash updated with `replaceState` (router state kept), focus moved to the section heading, item marked `aria-current="location"`.
- Scroll-spy: one `IntersectionObserver` (band below the 76px sticky header); updates only when the active id changes. Without the observer, the initial item (Overview, or the deep-linked `#id`) stays active.
- Below 992px the nav becomes a sticky, horizontally scrollable chip strip under the header; the active chip is kept in view. Order: nav, Privacy Queries, policy cards.
- Email: `mailto:` (`VITE_PRIVACY_EMAIL`, default `privacy@spocdev.com`). Phone: `CONTACT_CONFIG.phone` / `tel:+919876543210`. Address: `CONTACT_CONFIG.mapUrl` (approved Google Maps destination), new tab.
- Start Free Trial (header, CTA): `useTrialPath` (`/register` signed out, `/dashboard` signed in).
- Last updated: `VITE_PRIVACY_LAST_UPDATED` (ISO) or the approved `2026-11-19`; formatted in UTC. Change it only together with approved policy text.

## Open items / blockers
- **Hero illustration:** an inline recreation of the reference, not pixel-identical artwork. Swap in official artwork if brand later supplies it.
- **Legal sign-off:** copy is verbatim from the reference. Section 2 bullets have no trailing period in the reference (sections 3, 4 and 7 do); the reference was followed over the story text. Claims needing confirmation: encryption, access controls and regular monitoring (§5); notification of significant changes (§10); not selling personal information (§4).
- Contact phone and address reuse the Contact page defaults, still awaiting business sign-off (FE-CONTACT-001-NOTES). The privacy mailbox uses `spocdev.com`, unlike `support@spocorbit.com`; kept as designed.
- `/privacy` redirect is client-side only (SPA); no server 301.
- Pre-existing, not fixed: `PublicHeader` overflows at ~1024px on every public page; `/terms`, `/cookies`, `/refund` remain placeholders.
- Not run as part of this change (per instructions): typecheck, lint, tests, build, visual comparison, PR screenshots.
