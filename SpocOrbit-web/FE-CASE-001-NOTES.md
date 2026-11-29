# FE-CASE-001 — Public Case Studies page (`/case-studies`)

Frontend only. No backend, API contract, type or store changes. No case-study API, CMS, content model or detail route
existed when this was built (checked in both repos), so the page uses static content behind `caseStudyLib.ts`.

## What was built
- `src/features/casestudies/`:
  - `CaseStudiesPage`: the route `/case-studies` inside `PublicLayout`, replacing the placeholder.
  - `CaseStudiesHero` + `CaseStudiesHeroIllustration`: the reference artwork, with its edges faded into the hero background.
  - `FeaturedCaseStudy`.
  - `MoreSuccessStories`: the filters (with the active filter in `?category=`), the grid, a live result count and an empty state.
  - `CaseStudyFilters`, `CaseStudyCard`, `CaseStudyMetric`: the shared metric with its green arrow.
  - `CaseStudyDetailPlaceholder` (`/case-studies/:slug`).
  - `caseStudyTypes.ts`, `caseStudyContent.ts` (all copy, figures and asset paths), `caseStudyLib.ts`.
- Reused:
  - `PublicHeader` / `PublicFooter`, unchanged. Resources is highlighted via `isResourcePath`.
  - `StatsStrip` with `.so-about-stats` (vertical separators).
  - `FeatureFinalCta` + `CtaGrowthArt` + `Target`.
  - `AboutImage` (lazy loading, pending-asset slot), `useTrialPath`.
  - `.so-pricing-laptop`; the FE-BLOG-001 `.so-blog-cats` pills and `.so-blog-linkcard` whole-card link.
- `publicNav.ts`: added `CASE_STUDIES_PATH`; removed `/case-studies` from `PUBLIC_PLACEHOLDERS`; `isResourcePath` covers `/case-studies/*`.
- `routeTitles.ts`: added `/case-studies/:slug`.
- `icons.tsx`: added `GraduationCap`, `Heart`.
- `styles/casestudies.scss` (`so-case-*`), registered in `styles/index.scss`.

## Required before release (blocked on business assets)
- **The images in `public/marketing/case-studies/` are TEMPORARY 2× crops of the approved reference design**, the same approach as FE-ABOUT-001's `hero-team.webp`. Replace each file with the business-supplied original at the same aspect ratio:
  - `hero-growth-dashboard.webp` (1108×592): hero artwork, including the illustrative metric chips.
  - `skillupwork-featured.webp` (712×368).
  - `carenexus-office.webp`, `roadmech-office.webp`, `agency-office.webp` (590×230 each): approved customer photographs with official branding.
- If a file is missing, its slot shows a tinted placeholder (`AboutImage`), never a broken image.

## Open items for product / marketing
1. **All figures are reference values, not verified**: hero chips, the 50+ / 20+ / 3.2x / 96% statistics, and the featured and card metrics. Confirm them in `caseStudyContent.ts` with customer approval before release.
2. **Detail pages**: `/case-studies/{slug}` shows the "coming soon" placeholder with the study title until a detail story ships.
3. **Filter mapping**:
   - CareNexus → Healthcare; the agency study → Agency; SkillUpWork → Education (the featured card is never filtered).
   - RoadMech (Automotive) has no matching filter, so it shows under All only.
   - SaaS and eCommerce show the empty state until matching studies exist.
4. **Watch Success Stories**: no approved URL exists. It scrolls to More Success Stories until `CASE_HERO.storyUrl` is set; it then opens in a new tab.
5. **Agency name**: it is the FE-REN-001 legacy name, so it comes from `LEGACY_NAMED_PARTNER` in `src/compat/legacyBrand.ts`. The slug and image file name avoid it, so the no-legacy-brand scan stays strict.
6. **Pixel-exact match**: the page was compared with the reference at 1024px (the reference's width) and at 375px. Exact spacing and font values need the Figma source.

## Found during review (not part of this story)
- The shared `PublicHeader` makes every public page (`/`, `/about`, `/blog`, `/case-studies`) about 52px wider than a 1024px viewport. The header nav and action buttons overflow, causing a horizontal scroll. This needs a header fix in its own ticket.

## Not fixed (out of scope)
- Footer "Features" / "SEO Reporting" still link to `/#features`.
- The social icons have no URLs (`SOCIAL_LINKS`).
