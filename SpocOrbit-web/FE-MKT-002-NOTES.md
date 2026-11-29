# FE-MKT-002 — Public Off-Page SEO feature page

## What changed
- New public route `/features/off-page-seo` (`features/marketing/OffPageSeoFeaturePage`) inside `PublicLayout`, outside `ProtectedRoute`. Tab title: "Off-Page SEO Features · SpocOrbit" (distinct from the in-app `/off-page-seo`).
- Sections, in the reference order: breadcrumb + hero with an illustrative "Off-Page SEO Overview" dashboard (4 stats + Referring Domains Growth chart, inline SVG), "Complete Off-Page SEO Toolkit" (8 static cards), "Why Focus on Off-Page SEO?" (backlink network illustration + benefits), "How It Works" (3 steps), "Ideal For" (4 cards), purple CTA banner with growth art. Header and footer are the shared FE-HOME-001 components.
- All copy and illustrative figures live in `features/marketing/offPageSeoContent.ts`.
- **Shared sections (refactor of FE-MKT-001):** the On-Page sections now take content as props and are used by both pages: `FeatureHero` (was `OnPageSeoHero`), `FeatureGrid` (was `AnalysisGrid`), `WhySection` (was `WhyOnPageSeo`), `HowItWorks`, `FeatureFinalCta` (was `OnPageFinalCta`), and `MarketingPreviewFrame` (sidebar + header extracted from `OnPageAuditPreview`). Content shapes are in `marketingTypes.ts`. On-Page markup is unchanged.
- `MarketingFeatureCard` gains `plainIcon` (no tinted tile, Off-Page reference) and `compact` (Ideal For).
- `publicNav.ts`: `OFFPAGE_FEATURE_PATH`; header Features → Off-Page SEO and footer Product → Off-Page SEO now link to the new page.
- `icons.tsx`: `Trophy`, `Anchor`, `Store`, `Rocket`.
- Styles: `FE-MKT-002` block at the end of `styles/marketing.scss`.

## Behaviour
- Start Free Trial (header, hero, banner): `/register` signed out, `/dashboard` signed in (`useTrialPath`).
- Watch Demo: the homepage's approved `HERO.demoUrl` in a new tab; while it is empty the button goes to `/#features`.
- Breadcrumb "Features" → `/#features` (there is no `/features` index page).
- Feature, step and audience cards are not links. "Last 30 Days" is a non-interactive label. The preview and the network illustration are hidden from assistive tech and labelled as illustrative.

## Open items / blockers
- **Blocker for "no broken images":** `/brand/spocorbit-logo-white.png` (shared footer logo, FE-HOME-001) is still missing from `public/brand/`. Needs the official asset from brand.
- Demo video URL still not supplied (`HERO.demoUrl`).
- Reference is a single ~1024 px raster without specs; sizes and chart values were sampled from it. Pixel-level QA at 1440/1280/1024/768/390/360 px and PR screenshots still to do.
- Third-party names (Forbes, TechCrunch, HubSpot, Medium, Moz, Ahrefs) render as plain text chips as designed; marketing/legal to confirm.
- The reference's Agencies card text is garbled ("high‑mυality"); the story text "high-quality" is used.
- Pre-existing: `PublicLayout` does not scroll to the top on route change.
