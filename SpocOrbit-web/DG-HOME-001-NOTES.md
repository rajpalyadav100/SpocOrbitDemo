# FE-HOME-001 — SpocOrbit public homepage

## What changed
- `/` is the public homepage (`features/home/HomePage`) inside a new `components/PublicLayout` (header, `<main>`, footer). It sits outside `ProtectedRoute`, so it renders without waiting for `/v1/auth/me`.
- The Dashboard moved to `/dashboard` (`routes/paths.ts` → `DASHBOARD_PATH`). Every signed-in "home" target now uses the constant: login/register/verify redirects, change password, create organization, 404, the sidebar and breadcrumbs. `ErrorBoundary` still reloads to `/`, which is the public homepage.
- Public "coming soon" pages: /about, /contact, /resources, /blog, /case-studies, /help, /faqs, /security, /privacy, /terms, /cookies, /refund (`routes/PublicPlaceholderPage`). They are listed in `components/publicNav.ts`.
- Pricing reads `GET /v1/plans`, which is now `[AllowAnonymous]` (backend `PlanController.List` only; `/plans/current` stays protected). `client.ts` skips the 401 refresh for that exact path.
- All copy is in `features/home/homeContent.ts` (sections) and `components/publicNav.ts` (header/footer links).

## Behaviour
- Signed out: Start Free Trial → `/register`; Login → `/login`; feature cards → `/register`; paid plans → `/register?plan=<CODE>`.
- Signed in: those CTAs go to `/dashboard`, feature cards go to their module page, and plan buttons go to `/settings/billing` (existing upgrade/checkout flow). Button labels stay as designed.
- Pricing: the API price is used when the plan code matches (case-insensitive). While loading or on error, the approved prices are shown.
- Watch Demo: opens `HERO.demoUrl` when set; until then it scrolls to `#features`.

## Required before release (blocked on business assets)
Put these files under `public/`:
- `brand/spocorbit-logo-white.png`: reversed official logo for the footer
- `marketing/partners/{koenig,roadmech,skillupwork,carenexus,devgrowth}.png`, with permission to use each logo. Must be raster (the legacy-brand scan reads `.svg`). Adjust `width`/`height` in `homeContent.ts` to each file's real ratio.
- `marketing/rating-laurel.png`
- `marketing/testimonials/{amit-sharma,priya-verma,rahul-mehta}.webp` (128×128), with written consent
- `marketing/growth-illustration.png`

Content to confirm:
- Stats (10,000+ / 2,500+ / 1M+ / 48%), the 4.8/5 rating and the testimonial quotes are placeholders from the reference. Replace them with verified figures and approved quotes in `homeContent.ts`.
- Social URLs (`SOCIAL_LINKS` in `publicNav.ts`) are empty: icons show but aren't links until set.
- Demo video URL (`HERO.demoUrl`).

## Open questions (from the analysis)
- Plan subtitles and "Popular" are frontend copy (`PLAN_DISPLAY`), not backend fields.
- Prices are formatted in the plan's `currency`, so an INR catalog shows ₹.
- `LoginPage` does not redirect an already signed-in user; the header sends signed-in users to `/dashboard` instead.
- The trusted-by partner "DevGrowth" is allowed only through `compat/legacyBrand.ts` (`LEGACY_NAMED_PARTNER`).

## Not done here
- Backend test for the anonymous plan list (backend repo).
- Visual QA against the reference at 1440/1280/1024/768/390/360 px, with screenshots in the PR.
- `CLAUDE.md` still says no `<main>`/skip link exists; `PublicLayout` now has both.
