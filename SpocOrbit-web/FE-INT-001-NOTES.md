# FE-INT-001 — Public Integrations page (`/integrations`)

## What changed
- New public route `/integrations` (`features/integrations/IntegrationsPage`) inside `PublicLayout`, outside `ProtectedRoute`. Tab title: "Integrations · SpocOrbit". `INTEGRATIONS_PATH` in `publicNav.ts`. No header/footer entry (the reference has none).
- Sections, in the reference order: hero (Integrations label, heading, Start Free Trial / Watch Integrations Demo, laptop + six logo tiles with dotted connectors), highlights strip (4), Popular Integrations (9 provider cards + More Integrations), How Integrations Work? (orbit illustration + 4 steps), Benefits of Integrating with SpocOrbit (4), purple CTA banner (puzzle icon, growth art). Header and footer are the shared FE-HOME-001 components.
- All copy, logos, order and destinations live in `features/integrations/integrationsContent.ts`.
- New components: `IntegrationConnectCard`, `ConnectionStatusPill`, `PopularIntegrations`, `IntegrationSteps`, `IntegrationsHeroArt` (+ shared `LogoTile`, `HubTile`), `IntegrationsOrbitArt`.
- Reused: `FeatureHero`, `FeatureFinalCta`, `CtaGrowthArt`, `.so-pricing-laptop`, and `StatsStrip` with the FE-MKT-005 `.so-mkt-benefits` strip for both benefit rows. `StatsStrip` gained optional `title` / `titleId` (visible h2); existing callers render unchanged.
- `icons.tsx`: `MousePointerClick` (step 1).
- Styles: `FE-INT-001` block at the end of `styles/marketing.scss` (`so-int-*`).

## Behaviour
- Start Free Trial (header, hero, banner): `/register` signed out, `/dashboard` signed in (`useTrialPath`).
- Watch Integrations Demo: `INTEGRATIONS_HERO.demoUrl` in a new tab when set; empty today, so it scrolls to `#how-integrations-work`.
- Connect, by provider:
  - Google Analytics → `/off-page-seo/roi/integrations`; WordPress, Shopify → `/on-page-seo/cms/connect` (existing per-website connection flows). Signed out, the link goes to `/login` with `state.from` = that path, so login returns there.
  - Google Search Console, Google Ads, Meta Ads, Bing Webmaster, Ahrefs, SEMrush → `/contact`. No connection flow exists for them.
- View All → `/contact` (no integrations listing exists; same as FE-MKT-004).
- The page makes no API calls. No card ever shows "Connected".

## Deviations from the reference / story (approved)
- **Google Search Console shows "+ Connect", not "Connected".** No integration-status source exists for the public page. `ConnectionStatusPill` supports `connected` for when one exists.
- **Story §9 not implementable in this release:** live OAuth/API-key connection, Connecting / Connection Failed / Reauthorization Required states. The backend has no provider connector (`OffPageRoiController` "no provider connector exists in this release") and no org-level integration catalog or status API. Those states live in the in-app ROI and CMS screens. Needs a backend story.
- Benefit strips reuse the FE-MKT-005 strip instead of a new component.

## Open items / blockers
- **Logos pending brand sign-off:** `public/marketing/integrations/ahrefs.svg` and `semrush.svg` are placeholder marks. Replace them with the brand-approved files (same names). The other seven are still pending sign-off (FE-MKT-004 notes). Brand must confirm trademark use.
- Hero and orbit illustrations are inline recreations of the reference raster. Swap in official assets if brand supplies them.
- Demo video URL not supplied.
- Pixel-level QA at 1440/1280/1024/768/390/360 px and PR screenshots still to do.
- Pre-existing, not fixed: `PublicHeader` actions overflow at ~1024 px.
