# FE-MKT-004 — Public Platform Features page (`/features`)

## What changed
- New public route `/features` (`features/marketing/PlatformFeaturesPage`) inside `PublicLayout`, outside `ProtectedRoute`. Tab title: "Platform Features · SpocOrbit".
- Sections, in the reference order: hero (Platform Features pill, heading, Start Free Trial / Book a Demo, laptop "SEO Dashboard" illustration with plant), "Powerful Features for End-to-End Growth" (8 cards with Learn More), "Why Choose SpocOrbit?" (Website Health laptop + 5 benefits), "Seamless Integrations" (7 logo cards + More Integrations), purple CTA banner (rocket icon, growth art). Header and footer are the shared FE-HOME-001 components.
- All copy, icons and destinations live in `features/marketing/platformFeaturesContent.ts`.
- New visuals: `PlatformDashboardPreview`, `WebsiteHealthIllustration` (both on `MarketingPreviewFrame` inside the FE-PRICE-001 `.so-pricing-laptop`), shared helpers `PreviewLineChart` and `PreviewStatTile`, and `IntegrationsSection` / `IntegrationCard`.
- Shared components extended with optional props only (existing pages render unchanged):
  - `MarketingFeature.link` → `MarketingFeatureCard` renders "Learn More" as a link, or as text when there is no destination.
  - `FeatureHero`: optional `breadcrumb` and `trust`; `titleAccentTail`, `secondaryIcon`, `secondaryFallback`.
  - `MarketingPreviewFrame`: optional `site` and `headAction`.
- `publicNav.ts`: `FEATURES_PATH`, `isFeaturePath()`; footer Product → Features now goes to `/features`. `PublicHeader` highlights Features on `/features` and `/features/*`.
- Breadcrumb "Features" on the On-Page, Off-Page and AI Growth Manager feature pages now goes to `/features` (was `/#features`).
- `icons.tsx`: `Puzzle` (Integrations card).
- Styles: `FE-MKT-004` block at the end of `styles/marketing.scss`.

## Behaviour
- Start Free Trial (header, hero, banner): `/register` signed out, `/dashboard` signed in (`useTrialPath`).
- Book a Demo: `VITE_CONTACT_BOOKING_URL` in a new tab when set; otherwise `/contact` (no invented URL).
- Learn More: Website Audit and On-Page SEO → `/features/on-page-seo`, Off-Page SEO → `/features/off-page-seo`, AI Growth Manager → `/features/ai-growth-manager`. Scheduled Reports, Team Collaboration, Monitoring & Alerts and Integrations show "Learn More" as non-interactive text until a feature page ships.
- Integration cards are display-only (no link, no "connected/available" claim). More Integrations → `/contact`.
- Dashboard figures (92/100, 1.2M, 3.4K, +320%, 0/12/28/6) are illustrative; the figures carry an "Illustrative …" accessible label and the inner markup is hidden from assistive tech.

## Open items / blockers
- **Integration logos — pending brand sign-off:** `public/marketing/integrations/{google-search-console,google-analytics,google-ads,wordpress,shopify,meta,bing-webmaster}.svg` (24×24 viewBox, brand colours). Google G uses the same paths as `GoogleMark` in `icons.tsx`; Google Analytics / Google Ads are drawn from the official shapes; WordPress, Shopify, Meta and Bing use the CC0 Simple Icons (v11.0.0) paths filled with the brand colours. Replace with the brand-approved files (same names) when supplied; brand must confirm trademark usage. A missing file hides the image and keeps the name.
- Local dev: if Learn More or other edits don't appear, the Vite watcher missed a change on Windows — restart `npm run dev`.
- Booking URL not supplied (`VITE_CONTACT_BOOKING_URL`).
- Laptop, plant, rocket and growth art are inline SVG/CSS recreations of the reference raster; swap in official illustrations if brand provides them.
- Benefit lines follow the reference image (no trailing full stops); the feature subtitle uses "build" (the reference raster reads "buiid").
- Reference is a single ~1024 px raster without specs; pixel-level QA at 1440/1280/1024/768/390/360 px and PR screenshots still to do.
- Header Features dropdown has no "All Features" entry (not in the story).
- Pre-existing, not fixed: `PublicHeader` actions overflow at ~1024 px; `PublicLayout` does not scroll to top on route change.
