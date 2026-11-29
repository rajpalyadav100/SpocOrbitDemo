# FE-SITEMAP-001 — Public Sitemap page (`/sitemap`)

> Ticket id assumed (none supplied with the story).

## What changed
- New public route `/sitemap` (`features/sitemap/SitemapPage`) inside `PublicLayout`, so the shared header and footer are reused. It is built to `21_SpocOrbit Sitemap Overview.png`, in this order:
  1. hero;
  2. search;
  3. six category cards (3×2);
  4. Quick Links;
  5. "Can’t Find a Page?";
  6. purple final CTA.
- **One typed config:** `features/sitemap/sitemapContent.ts` (`SITEMAP_CATEGORIES`, `SITEMAP_ENTRIES`: `title`, `category`, `route`, optional `description` and `keywords`). Both the cards and the search results are generated from it.
  - Every route comes from `publicNav.ts`.
  - No new routes were added for existing pages.
- **Search** (`sitemapLib.ts`):
  - partial, case-insensitive match on page title, category name and keywords;
  - runs on Enter or the Search button;
  - the term is kept in `?q=`, so the back button restores it;
  - while a search is active, the cards show only matching pages, with a result count (`role="status"`) and Clear search;
  - no match shows the `so-empty` state.

  There is no backend search.
- `publicNav.ts`:
  - added `SITEMAP_PATH` and `FAQS_PATH` (the existing `'/faqs'` literals now use it);
  - the footer Legal column gains **Sitemap**, which gets the existing active pill and `aria-current="page"` on `/sitemap`.

  This footer change affects every public page.
- Reused without changes: `FeatureFinalCta`, `CtaGrowthArt`, `DemoLink`, `useTrialPath`, and the `.so-home-*` / `.so-mkt-cta` styles.
- New icons: `LayoutGrid` (Product & Features), `Compass` (Quick Links).
- New styles: `styles/sitemap.scss`.
- Route title: "Sitemap".

## Destinations
| Element | Destination |
|---|---|
| Card links | Existing public routes (`publicNav.ts`) |
| Documentation | Not linked: no route exists or is planned yet. Shown as text with "Coming soon". |
| Book a Demo (Account card, Quick Links) | `DemoLink`: `VITE_CONTACT_BOOKING_URL` when set; otherwise a disabled button with the Help Center's "coming soon" note |
| FAQs (card, Quick Links) | `/faqs` (existing route, still a "coming soon" placeholder) |
| 404 – Page Not Found | `/404`. Any unmatched path renders the existing `NotFoundPage`; no duplicate page or route. |
| Start Free Trial (Quick Links, final CTA) | `/register` (dashboard when signed in, via `useTrialPath`) |
| Contact Support, Contact Us | `/contact` |
| Visit Help Center | `/help` |

## Open items / sign-off
1. **Book a Demo:** needs the booking URL configured. Until then it is disabled, the same as on the Help Center.
2. **Documentation:** product to supply its planned route. Add it to `publicNav.ts` and set it as the entry's `route`.
3. **FAQs:** `/faqs` is still a placeholder page.
4. **404 page:** `NotFoundPage` renders outside `PublicLayout` and says "Back to dashboard". Pre-existing; not changed.
5. **Illustrations:** the hero and "Can’t Find" art come from the approved reference itself.
   - They are cut from `21_SpocOrbit Sitemap Overview.png` and stored as `public/marketing/sitemap/*.webp`, upscaled 2×.
   - They are rendered with `AboutImage`: explicit sizes; hero eager, banner lazy; a missing file keeps the image's space instead of showing a broken-image icon.
   - The reference is only 1024px wide, so the art is slightly soft on high-density screens. Replace the files, keeping the same names, when design exports the source artwork.
   - The final CTA still uses the shared `CtaGrowthArt`.
6. **Category matching:** a search matching a category name (e.g. "legal") returns all pages in that category. This is an assumption.
7. **Pre-existing, not fixed:** `PublicHeader` overflows at about 1024px.
8. **Not run as part of this change** (per instructions): typecheck, lint, tests, build, visual comparison, PR screenshots.
