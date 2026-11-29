# FE-BLOG-001 — Public SEO Resources & Blog page (`/blog`)

Frontend only. No backend, API contract, type or store changes. No blog/CMS API, newsletter API or article detail
route existed when this was built (checked in both repos), so the page uses static content as agreed.

## What was built
- `src/features/blog/`:
  - **Page:** `BlogPage` (route `/blog` inside `PublicLayout`, replacing the placeholder). Category, search and page are kept in the URL (`?category=&q=&page=`).
  - **Section components:** `BlogHero`, `CategoryNav`, `FeaturedArticleCard`, `ArticleCard`, `ArticleMeta`, `CategorySidebar`, `PopularPosts`, `BlogSearch`, `BlogPagination`, `NewsletterForm`.
  - **Article route:** `BlogArticlePlaceholder` (`/blog/:slug`).
  - **Content and logic:** `blogContent.ts` (all copy and articles), `blogTypes.ts`, `blogLib.ts` (filter/search/paginate/counts/dates, newsletter seam).
- **Reused:**
  - Layout and page parts: `PublicHeader`/`PublicFooter`, `.so-home-hero__*` text styles, and `FeatureFinalCta` + `CtaGrowthArt`.
  - Images and validation: `AboutImage` (pending-image slot), and `isEmail`/`toErrorMessage`.
  - Placeholder: `PublicPlaceholderPage`.
- **Shared files changed:**
  - `publicNav.ts`: `BLOG_PATH` and `isResourcePath`; `/blog` was removed from `PUBLIC_PLACEHOLDERS`.
  - `PublicHeader`: Resources is highlighted on Blog, article and Resources pages.
  - `icons.tsx`: `BookOpen` and `Flame` added.
  - `routeTitles.ts`: `/blog/:slug` added.
- **Styles:** `styles/blog.scss` (`so-blog-*`), registered in `styles/index.scss`.

## Known differences from the reference (accepted in the story analysis)
1. **Category counts are computed from the real content:** All 7, On-Page SEO 2, and 1 for each other category. The reference shows 48/12/10/8/7/6/5.
2. **Pagination shows only existing pages.** With 7 articles that is page 1 only, with Previous and Next disabled. The reference shows 1–5.
3. **Newsletter:** the form validates and shows a sending state, but every valid submit shows "Newsletter sign-up isn't available yet." No subscription is stored and no success is faked. To go live, implement `subscribeToNewsletter` in `blogLib.ts` with an `api/*Api.ts` call once the backend endpoint exists.
4. **Article pages** (`/blog/{slug}`) show the article title on the shared "coming soon" page. An unknown slug shows "Article not found".
5. **Artwork** is taken from the approved reference image itself (see below), so it matches the design but is only reference resolution.

## Images (`public/marketing/blog/*.webp`)
All 12 images were cut from the approved reference at its native size, the same way the About page images were
(`public/marketing/about/`). Each file's size sets its slot's aspect ratio (`blogContent.ts`):
- **Hero:** `hero-blog-illustration` (544×220). It is placed on the right edge and fades into the hero background.
- **Featured:** `featured-on-page-seo-guide` (280×234).
- **Cards, row 1 (about 200×128):** `what-is-seo`, `backlink-strategies`, `on-page-seo-checklist`.
- **Cards, row 2 (about 200×105):** `ai-for-seo`, `case-study-traffic-growth`, `product-update-reports-alerts`. The reference's second row is shallower.
- **Popular posts:** `popular-backlinks`, `popular-technical-seo`, `popular-ai-seo` (82×55).
- **Author:** `author-rajpal-yadav` (30×30).

The Product Update artwork has a "New" pill painted in. The real `New` badge is laid exactly over it (percentage
position in `blog.scss`), so the label stays real text.

**Before release:** replace each file with a high-resolution export (2× the sizes above, same aspect ratio and same
name) from the design source. The reference crops look soft on high-DPI screens. Author photo: confirm approval.

**Content sign-off:** all titles, the excerpt, dates, read times, slugs and the popular-post list in `blogContent.ts`
are reference content. Popular posts are separate entries and are not in the filterable list or the counts; confirm
whether they should be full articles.

## Assumption
- When a category or search excludes the featured article, the featured card is hidden and the matching articles fill the grid.

## Not fixed (out of scope)
- The footer "Features" and "SEO Reporting" links still go to `/#features`, and the social icons still have no URLs.
