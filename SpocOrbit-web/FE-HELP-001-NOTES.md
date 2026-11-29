# FE-HELP-001 — Public Help Center (`/help`)

Frontend only. No backend, API contract, type or store changes. When this was built, neither repo had a help-content API
(no Help/Article/FAQ/Ticket controller in `SpocOrbit.Platform`), a chat widget, a ticket flow, an onboarding page or an
approved demo-booking URL. The page therefore uses static content and links to existing destinations, as agreed in the
story analysis.

## What was built
- **Page:** `HelpCenterPage` (route `/help` inside `PublicLayout`, replacing the placeholder). Its filters live in the URL
  (`?q=&category=&topic=&type=`), so the back button restores them.
  - With no filter set, the page is exactly the reference layout.
  - With a filter set, a **results panel** renders under the hero. It shows the filter label, an announced count, result
    rows, an empty state and a "Clear search" button.
- **Section components** (all in `src/features/help/`):
  - Hero and search: `HelpHero`, `HelpSearch`, `PopularTopics`.
  - Cards: `QuickAccessCards`/`QuickAccessCard`, `CategoryGrid`/`HelpCategoryCard`.
  - Guides and results: `FeaturedGuides`/`FeaturedGuideRow`, `HelpResults` (reuses the guide row).
  - Support and CTA: `NeedMoreHelp`/`SupportOptions`, `HelpCta`, `DemoLink`.
- **Article route:** `HelpArticlePlaceholder` (`/help/articles/:slug`). It shows the title for a known slug and "Article not found" otherwise.
- **Content and logic:**
  - `helpContent.ts` holds all copy and the seed articles. `helpTypes.ts` holds the types.
  - `helpLib.ts` holds URL parsing, search over title/description/category/keywords, counts, featured order and links.
    It is the seam a future help API replaces.
- **Reused:**
  - Layout and styles: `PublicHeader`/`PublicFooter`, the `.so-home-hero__*` text styles, `.so-home-btn` and `.so-home-cta.so-mkt-cta`.
  - Components: `StatsStrip` (via its `items`/`className` props), `CtaGrowthArt`, `AboutImage` (pending-image slot, lazy loading)
    and `PublicPlaceholderPage`.
  - Config: `CONTACT_CONFIG.bookingUrl`.
- **Shared files changed:**
  - `publicNav.ts`: added `HELP_PATH`; `/help` was removed from `PUBLIC_PLACEHOLDERS`; `isResourcePath` now matches `/help/…`.
  - `AppRoutes.tsx`: the two routes.
  - `routeTitles.ts`: `/help/articles/:slug`.
  - `icons.tsx`: added `Laptop` and `PresentationChart`.
  - `styles/index.scss`: imports `help`.
- **Styles:** `styles/help.scss` (`so-help-*`).

## Destinations
| Element | Destination |
|---|---|
| Popular Topics | Getting Started → `?topic=getting-started`, Website Audit → `?topic=website-audit`, On-Page SEO → `?category=on-page-seo`, Reporting → `?category=seo-reporting`, Integrations → `?category=integrations` |
| Quick cards | Getting Started → `?topic=getting-started`, User Guides → `?type=guide`, Video Tutorials → `?type=video`, Contact Support → `/contact` |
| Category cards | `/help?category={key}` |
| Featured guides and result rows | `/help/articles/{slug}` (placeholder) |
| Chat, Raise a support ticket, Onboarding assistance, Contact Support | `/contact` (no chat, ticket or onboarding feature exists) |
| Request a demo, Book a Demo | `VITE_CONTACT_BOOKING_URL` (new tab); **disabled with a note while it is empty**, as on `/contact` |

## Known differences from the reference (accepted in the story analysis)
1. **Category counts are computed from the seed content.** Today they are Account & Setup 3, On-Page SEO 3, Off-Page SEO 2,
   AI Growth Manager 2, SEO Reporting 2, Integrations 2, Team 1 and Billing 1. The reference shows 12/18/10/14/11/9/7/6.
2. **Demo actions are disabled** until an approved booking URL is configured. The reference shows them as active.
3. **No video tutorials exist,** so the Video Tutorials card leads to the empty state.
4. **The results panel is extra.** It appears only while a search or filter is active; the default view has no extra section.

## Awaiting business / product sign-off
- **Stats** (`HELP_STATS`): the reference values 10,000+, 200+, 50+ and 24×7 are shown. All four are unverified:
  - "200+ Help Articles" and "50+ Video Tutorials" disagree with the seed content.
  - "24×7 Support (Business Hours)" conflicts with the Mon–Sat 10:00–19:00 IST hours on `/contact`.
- **Seed articles:** every title, description, slug and keyword in `helpContent.ts` needs approval. The three featured
  guides use the reference copy.
- **Booking URL:** `VITE_CONTACT_BOOKING_URL`.

## Images (`public/marketing/help/*.webp`)
All images were cut from the approved reference (`marketScreen/13_SpocOrbit Help Center Dashboard.png`, 1024 px wide) at
native size:
- `hero-help-illustration` (460×252). The "Integrations" chip that overlapped the reference crop was painted out.
- `support-agent` (195×305).
- `guide-quick-start`, `guide-website-audit`, `guide-gsc-analytics` (114×70).
- `guide-fallback` (114×70, plain lavender gradient), used for articles without a thumbnail.

**Before release:** replace each file with a 2× export from the design source, keeping the same name and aspect ratio.
The crops from the reference look soft on high-DPI screens.

## Not fixed (out of scope)
- The footer social icons still have no URLs.
- `/faqs` and the legal pages are still placeholders.
- The header "Automated Crawling" and "Team & Collaboration" entries still go to `/#features`.
