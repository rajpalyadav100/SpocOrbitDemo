# FE-MKT-003 — Public AI Growth Manager feature page

## What changed
- New public route `/features/ai-growth-manager` (`features/marketing/AiGrowthFeaturePage`) inside `PublicLayout`, outside `ProtectedRoute`. Tab title: "AI Growth Manager Features · SpocOrbit" (distinct from the in-app Growth Manager).
- Sections, in the reference order: breadcrumb + hero with an illustrative "AI Growth Manager" assistant (GPT Powered pill, robot, greeting, 4 quick actions, chat bar), "Powerful AI Capabilities for SEO Growth" (8 static cards), "Why Use the AI Growth Manager?" (laptop illustration + 6 action cards + 5 benefits), "How It Works" (Analyze / Plan / Grow), "Use Cases" (4 cards), purple CTA banner with sparkle icon and growth art. Header and footer are the shared FE-HOME-001 components.
- All copy lives in `features/marketing/aiGrowthContent.ts`. The page reuses every shared FE-MKT-002 section; new visuals are `AiGrowthPreview` (built on `MarketingPreviewFrame`) and `AiGrowthIllustration`.
- `CtaGrowthArt` moved out of `OffPageSeoFeaturePage` into its own file and is shared by both pages (no visual change).
- `publicNav.ts`: `AI_GROWTH_FEATURE_PATH`; header Features → AI Growth Manager and footer Product → AI Growth Manager now link to the new page.
- `icons.tsx`: `ChartBarsUp` (Growth Reports / Track Growth).
- Styles: `FE-MKT-003` block at the end of `styles/marketing.scss`.

## Behaviour
- Start Free Trial (header, hero, banner): `/register` signed out, `/dashboard` signed in (`useTrialPath`). Login → `/login`.
- Watch Demo: the homepage's approved `HERO.demoUrl` in a new tab; while it is empty the button goes to `/#features`.
- Breadcrumb "Features" → `/#features` (there is no `/features` index page).
- The assistant preview is static: no `<input>`/`<button>`, hidden from assistive tech, labelled as illustrative. No AI/GPT service, API key or backend call was added.
- Capability, step, use-case and quick-action cards are not links.

## Open items / blockers
- **Blocker for "no broken images":** `/brand/spocorbit-logo-white.png` (shared footer logo, FE-HOME-001) is still missing from `public/brand/`.
- Demo video URL still not supplied (`HERO.demoUrl`).
- Robot and laptop art are inline-SVG/CSS recreations of the reference raster (no source asset supplied); swap in the official illustration if brand provides one.
- Reference is a single ~1024 px raster without specs; pixel-level QA at 1440/1280/1024/768/390/360 px and PR screenshots still to do.
- Pre-existing: `PublicLayout` does not scroll to the top on route change.
- Pre-existing: at ~1024 px the shared `PublicHeader` actions overflow the viewport by ~52 px (same on `/features/off-page-seo`); not fixed here (out of scope).
- Pre-existing: repo-wide `npm run typecheck` (28 errors), `npm run lint` (9 errors) and 23 failing tests are all in files this story does not touch.
