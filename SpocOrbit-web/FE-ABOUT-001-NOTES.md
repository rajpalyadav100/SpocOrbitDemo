# FE-ABOUT-001 — Public About SpocOrbit page (`/about`)

Frontend only. No backend, API contract, type or store changes.

## What was built
- `src/features/about/`: `AboutPage` (route `/about` inside `PublicLayout`, replacing the placeholder), `AboutHero`,
  `MissionVision` + `AboutDashboardIllustration` (laptop "Website Health", sample values), `CoreValues`, `TeamSection`,
  `AboutTrusted`, `AboutImage` (approved image with a tinted placeholder slot while the file is missing),
  `aboutContent.ts` (all copy, figures and asset paths).
- Reused: `PublicHeader`/`PublicFooter` (About is highlighted by the existing `NavLink`), `StatsStrip` (now takes
  `items`/`label`/`className`; homepage unchanged), `MarketingFeatureCard`, `MarketingPreviewFrame`, `ScoreRing`,
  `.so-pricing-laptop`, `FeatureFinalCta` + `CtaGrowthArt` + `Rocket`, `useTrialPath`.
- Partner logos moved to `src/features/marketing/partners.ts`, shared by the homepage and About.
- `publicNav.ts`: `ABOUT_PATH`; `/about` removed from `PUBLIC_PLACEHOLDERS`.
- `styles/about.scss` (`so-about-*`), registered in `styles/index.scss`.

## Required before release (blocked on business assets)
- `public/marketing/about/hero-team.webp` (approx. 1040×640, the approved team/office photo with the SpocOrbit logo).
- `public/marketing/about/team-{1..4}.webp` (4:5), **real, approved team photographs**; add each person's approved
  name/role as `alt` in `TEAM.portraits`. Until then the four tiles show the tinted placeholder (no invented people).
- `public/marketing/partners/*.png` and `public/brand/spocorbit-logo-white.png` (already required by DG-HOME-001).
- Cropping images from the reference mock-up is not acceptable (low resolution; people not confirmed as employees).

## Open items for product / marketing
1. **Statistics** 10,000+ / 2,500+ / 1M+ / 98% are reference values, not verified. Confirm in `ABOUT_STATS`.
   (The homepage's 4th stat is "48% Average Traffic Growth".)
2. **Watch Our Story**: no approved URL exists. It scrolls to Our Mission until `ABOUT_HERO.storyUrl` is set
   (then it opens in a new tab).
3. Dashboard tile values in the illustration are illegible in the reference; sample values are used (illustrative only).
4. Illustrations (laptop, plant, background shape, CTA art) are drawn in CSS/SVG; a pixel-exact match needs the
   Figma source and exports.
5. Page title stays "About Us · SpocOrbit" (`routeTitles.ts`); change if product prefers "About SpocOrbit".

## Not fixed (out of scope)
- Footer "Features"/"SEO Reporting" link to `/#features`; social icons have no URLs (`SOCIAL_LINKS`).
- Homepage partner logos still render as broken images until the files are supplied.
