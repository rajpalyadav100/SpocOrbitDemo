# FE-404-001 — Branded 404 / Page Not Found

## What changed
- `src/routes/NotFoundPage.tsx` rewritten as the branded 404 (hero art, "Page Not Found", four quick-navigation cards,
  Go to Home / Search the Site, "Explore SpocOrbit" CTA via `FeatureFinalCta` + `CtaGrowthArt`).
- `src/routes/AppRoutes.tsx`: the `*` route moved inside the `PublicLayout` group, so every unmatched URL (signed in or
  not, public or app prefix) renders with the shared public header and footer. Declared routes always rank above `*`;
  the requested URL is kept (no redirect).
- `src/features/notfound/`: `notFoundContent.ts` (copy, card routes from `publicNav.ts`), `NotFoundHero.tsx`, `NotFoundCards.tsx`.
- `src/features/sitemap/SitemapPage.tsx`: opening `/sitemap#so-sitemap-search-input` scrolls to and focuses the
  existing search field ("Search the Site"). No new search.
- `src/styles/notfound.scss` (imported from `index.scss`).
- `public/marketing/notfound/not-found-hero.webp`: 784×392, ~30 KB.

## Decisions (agreed at planning)
1. **Illustration** cropped from `marketScreen/22_SpocOrbit 404 Page Not Found.png` (1024 px wide reference), edges
   feathered into the page background `#fcfbfe`. It is soft on 2× screens. **Open item:** replace with the designer's
   source asset at the same path and size ratio (no code change).
2. **Public 404 everywhere**, including unknown URLs under app prefixes such as `/off-page-seo/nope`.
3. **Search the Site** → `/sitemap#so-sitemap-search-input` (FE-SITEMAP-001 search).
4. **Start Free Trial** uses the existing `useTrialPath()`: `/register` when signed out, `/dashboard` when signed in.

## HTTP status / hosting (open item for DevOps)
The repo has no hosting configuration and the backend does not serve the SPA, so a real HTTP 404 cannot be set here.
Client side: the page adds `<meta name="robots" content="noindex">` while mounted and the title is
"Page not found · SpocOrbit" (`routeTitles.ts`). Vite dev/preview already serve `index.html` for every path, so
direct navigation and refresh work locally. When hosting is chosen, configure:
- **SPA fallback:** serve `/index.html` for any path that is not a file (nginx `try_files $uri /index.html;`,
  IIS URL Rewrite, Azure SWA `navigationFallback`, etc.).
- **404 status (optional, preferred for SEO):** answer known public routes (`publicNav.ts`, app prefixes) with 200 and
  everything else with **404 + the same `index.html` body** (nginx: `error_page 404 /index.html;` with an allow-list
  `location` block; Azure SWA: `responseOverrides["404"]`). The React fallback then renders this page.

## Dependency
Builds on FE-SITEMAP-001 (`SITEMAP_PATH`, footer Sitemap link, `LayoutGrid` icon), which is uncommitted in the working
tree; merge it first or together. Its sitemap entry `/404` now shows this page.

## Not changed (out of scope)
Shared header/footer are reused as-is; any difference from the screenshot there is pre-existing. Social links have
empty hrefs by design.
