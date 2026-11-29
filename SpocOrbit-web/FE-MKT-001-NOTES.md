# FE-MKT-001 — Public On-Page SEO feature page

## What changed
- New public route `/features/on-page-seo` (`features/marketing/OnPageSeoFeaturePage`) inside `PublicLayout`, outside `ProtectedRoute`. Tab title: "On-Page SEO Features · SpocOrbit" (distinct from the in-app `/on-page-seo`).
- Sections, in the reference order: breadcrumb + hero with an illustrative audit dashboard, "Complete On-Page SEO Analysis" (8 static cards), "Why Use SpocOrbit On-Page SEO?" (illustration + benefits), "How It Works" (3 steps), purple CTA banner. Header and footer are the shared FE-HOME-001 components.
- All copy and illustrative figures live in `features/marketing/onPageSeoContent.ts`.
- Styles: `styles/marketing.scss` (registered in `styles/index.scss`), building on the `so-home-*` classes from `home.scss`.
- Shared changes: `PublicHeader` highlights "Features" on any `/features/*` page; `publicNav.ts` points the header Features → On-Page SEO item and the footer Product → On-Page SEO link to the new page (`ONPAGE_FEATURE_PATH`). `icons.tsx` gains `AppWindow`.

## Behaviour
- Start Free Audit (hero and banner): `/register` signed out, `/dashboard` signed in (`useTrialPath`, same as the homepage).
- Watch Demo: opens the homepage's approved `HERO.demoUrl` in a new tab; while it is empty the button goes to `/#features`.
- Breadcrumb "Features" → `/#features` (there is no `/features` index page).
- Feature cards are not links. "Run New Audit" in the preview is a non-interactive label; the preview and the "Why" illustration are hidden from assistive tech and labelled as illustrative sample data.

## Open items / blockers
- Demo video URL still not supplied (`HERO.demoUrl`).
- `/brand/spocorbit-logo-white.png` (footer logo, FE-HOME-001) is still missing from `public/brand/`, so the footer logo is a broken image on every public page.
- Reference data is inconsistent: severity counts total 49 while the tile says "12 Issues Found". Rendered exactly as designed; confirm with design.
- The reference is a single raster image without specs; sizes were sampled from it. Pixel-level QA at 1440/1280/1024/768/390/360 px and PR screenshots still to do.
- `PublicLayout` does not scroll to the top on route change (pre-existing; arriving from the footer may land mid-page).
