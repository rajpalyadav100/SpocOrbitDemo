# FE-SEC-001 — Public Security & Trust page (`/security`)

## What changed
- New public route `/security` (`features/security/SecurityTrustPage`) inside `PublicLayout`. It replaces the `/security` placeholder (removed from `PUBLIC_PLACEHOLDERS`). Tab title stays "Security & Trust" (`routeTitles.ts`).
- Built to the **revised full-page reference**, which supersedes the original story layout. Sections, in order:
  1. Hero: Security & Trust pill; "Your Data is Safe with / SpocOrbit"; Start Free Trial / Watch Security Overview; laptop with the SpocOrbit mark, shield and lock, plant, and five tiles on a dashed orbit.
  2. "Our Security Commitment": 6 horizontal cards, 3×2.
  3. "Compliance & Standards": one lavender panel holding ISO 27001, SOC 2, GDPR and Privacy First.
  4. "Data Privacy & Protection": folder illustration and four ticked statements.
  5. "Uptime & Reliability": four cards.
  6. Purple CTA "Experience a Secure & Trusted Platform".
- Compared with the original story, the revised reference **removes** the four-item benefits strip and the "Read Privacy Policy" button, and changes the feature cards (6 instead of 8) and the CTA copy.
- All copy, icons, destinations and claim settings live in `features/security/securityContent.ts`.
- New components: `SecurityHeroIllustration`, `ComplianceSection`, `ComplianceCard`, `PrivacySection`, `ReliabilitySection`.
- Reused: `FeatureHero`, `FeatureGrid` / `MarketingFeatureCard` (horizontal layout via `.so-mkt--security` styles), `FeatureFinalCta`, `CtaGrowthArt`, `Plant`, `.so-pricing-laptop`.
- Shared changes:
  - `components/icons.tsx`: new `Cloud`, `Fingerprint`, `ShieldUser`, `UserShield`, `DatabaseBackup`, `MonitorActivity`, `ServerStack`.
  - `PublicFooter`: links are `NavLink`s. The current page gets `aria-current="page"` and a purple pill (`.is-active`, `home.scss`), as in the reference. This applies on every public page.
  - `publicNav.ts`: `SECURITY_PATH`, `PRIVACY_PATH`.
  - `vite-env.d.ts` / `.env.example`: `VITE_PUBLIC_UPTIME_SLA`, `VITE_SECURITY_OVERVIEW_URL`.
- Styles: `styles/security.scss` (registered in `styles/index.scss`), kept out of `marketing.scss` to avoid colliding with the in-progress FE-INT-001 block there.

## Behaviour
- Start Free Trial (header, hero, banner): `/register` signed out, `/dashboard` signed in (`useTrialPath`).
- Watch Security Overview: `VITE_SECURITY_OVERVIEW_URL` opens in a new tab when set. Otherwise the button goes to `/contact` (no video supplied; no URL invented).
- Commitment, compliance and reliability cards are informational (no links, no controls).
- **Claim gating:**
  - Uptime card: shows `VITE_PUBLIC_UPTIME_SLA` (e.g. `99.9%`) above "Platform Uptime (Target)". When it is unset, it shows "High Uptime". Set `VITE_PUBLIC_UPTIME_SLA=99.9%` only once that target is approved; the page then matches the reference exactly.
  - Compliance logos: each item has a `logo` path in `securityContent.ts`. Until an approved official file is configured, a **neutral emblem** in the reference colours is drawn. These are not the official ISO, AICPA SOC or EU marks, and "AICPA" is deliberately not shown. A configured logo that fails to load falls back to the emblem.

## Open items / blockers
- **Product/legal sign-off: these claims are shown as designed but not evidenced in the product or backend:**
  - MFA and "configurable access policies": the backend has no MFA/2FA implementation.
  - SSO (OAuth 2.0), encryption at rest, encrypted regular backups, disaster recovery, continuous threat monitoring and alerts, a "complete" audit trail, redundant/fault-tolerant infrastructure.
  - "You stay in control of your data with export and deletion options" (no self-service export/delete flow).
  - ISO 27001 / SOC 2 / GDPR presentation: any certification, and use of official logos.
  - Uptime target value (`VITE_PUBLIC_UPTIME_SLA`).
- The revised reference has no "Read Privacy Policy" button (the original story required one). Removed to match the design; the Privacy Policy stays reachable from the footer (`/privacy`).
- Security Overview video URL not supplied.
- Illustrations (hero, folder, emblems) are inline SVG recreations of the reference raster; swap in official artwork when brand provides it.
- Pre-existing, not fixed: the shared `PublicHeader` actions overflow horizontally at ~1024 px on every public page (`/about`, `/features/*` too). This is the only horizontal scroll at 1024 px; 768 and 390 px have none.
- Pre-existing, not fixed: 28 `tsc` errors and ~24 failing tests in unrelated authenticated-app areas, plus the Pricing mock-rejection tests.
- PR screenshots: dev screenshots taken at 1024 / 768 / 390 px.
