# FE-LEGAL-003 — Public Cookie Policy page (`/cookie-policy`) + cookie preference center

## What changed
- New public route `/cookie-policy` (`features/legal/CookiePolicyPage`) inside `PublicLayout`. It replaces the `/cookies` placeholder, which now redirects with `Navigate replace`. `COOKIE_POLICY_PATH` / `LEGACY_COOKIE_PATH` are in `publicNav.ts`. The footer's Legal › Cookie Policy link now points here and shows the active purple pill. The route title is "Cookie Policy".
- Built to `18_SpocOrbit Cookie Policy Page.png`, in this order:
  - hero (Legal pill, "Cookie **Policy**", description, last updated, cookie illustration);
  - On This Page (9 items) and the "Your Choices" card, beside 9 numbered cards;
  - the purple "Set Your Cookie Preferences" CTA.
- All copy, icons and destinations are in `features/legal/cookieContent.ts`, verbatim from the approved story.
- Reused from FE-LEGAL-001/002 without changes: `PolicyHero`, `OnThisPageNav`, `useSectionNav` (scroll-spy, 96px offset, deep links), `ContactInfoRow`, `LegalHeroArt`, and `resolveLegalDate`.
- Additive, backward-compatible extensions (Privacy and Terms output is unchanged):
  - `legalContent.ts`: a bullet can be `{ lead, text }` (bold label), plus an optional `afterText`.
  - `PolicySection.tsx`: renders lead bullets, a `children` slot (§5 provider cards) and `afterText`.
  - `FeatureFinalCta.tsx`: optional `onAction`. When it is set, the CTA is a button instead of the trial link.
- New components: `CookieHeroIllustration` (shared legal art plus a bitten purple cookie), `YourChoicesCard`, `ThirdPartyProviderCards`.
- New icons: `Share2` (§5) and `SlidersHorizontal` (§6). Styles: FE-LEGAL-003 block in `styles/privacy.scss`.
- `vite-env.d.ts`: `VITE_COOKIE_LAST_UPDATED`.

## Consent (single system)
- No consent tool existed and no tracking script is loaded anywhere. `src/consent/cookieConsent.ts` is now the **only** consent store:
  - storage key `spocorbit.cookieConsent`, holding `{ version, updatedAt, performance, functional, marketing }`;
  - opt-in by default;
  - `CONSENT_VERSION` re-prompts when bumped;
  - storage errors are tolerated.
- `CookiePreferenceCenter` (on the existing `Dialog`) is mounted once in `App.tsx` through `CookiePreferenceHost`.
  - Both Manage Cookies buttons call `openCookiePreferences()`. The center is available to public and authenticated pages.
  - Essential is shown as "Always active" and cannot be changed. Performance, Functional and Marketing are switches.
  - Actions: Reject non-essential, Accept all, Save preferences. The center reopens showing the saved choices.
- **Any future GA / Google Ads / Meta / Clarity loader must check `hasConsent('performance' | 'marketing')` before it initialises.**

## Open items / blockers
- **Microsoft Clarity logo:** `public/marketing/integrations/microsoft-clarity.svg` is a simplified 24×24 mark (a two-tone blue pyramid, as in the reference), drawn in the same style as the existing GA, Google Ads and Meta files. Replace it with the official SVG when design supplies one. A logo that fails to load is still hidden, never shown broken.
- **Providers:** none of the 4 services is integrated today. The cards are shown as designed, are informational only and have no status. Legal/marketing must confirm before go-live.
- **Legal sign-off** is needed for:
  - opt-in default;
  - the "up to 12 months" retention example;
  - the preference-center intro line, "Choose which non-essential cookies you allow. You can change these choices at any time." (category text reuses §3).
- **Hero illustration** is an inline SVG recreation, not pixel-identical artwork. Swap it in if design supplies the asset.
- **No first-visit consent banner** (not in this story). Product follow-up.
- `privacy@spocdev.com` (via `VITE_PRIVACY_EMAIL`) differs from `CONTACT_CONFIG.email`. Kept as designed.
- `.env.example` is not updated (no config changes). Add `VITE_COOKIE_LAST_UPDATED` when config changes are allowed.
- Pre-existing, not fixed: `PublicHeader` overflows at about 1024px; `/refund` is still a placeholder.
- Not run as part of this change (per instructions): typecheck, lint, tests, build, visual comparison, PR screenshots.
