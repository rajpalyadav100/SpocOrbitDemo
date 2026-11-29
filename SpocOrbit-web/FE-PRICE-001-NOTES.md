# FE-PRICE-001 — Public Pricing & Plans page (`/pricing`)

Frontend only. No backend, API contract or type changes.

## What was built
- `src/features/pricing/`: `PricingPage` (route `/pricing` inside `PublicLayout`), `PricingHero` + `PricingDashboardPreview`
  (laptop illustration, sample values), `BillingToggle`, `PlanCard`, `PlanComparisonTable`, `FaqAccordion`, `FaqSection`,
  `pricingContent.ts` (all copy), `pricingLib.ts` (catalog helpers, shared with the homepage `PricingSection`).
- Final CTA reuses `FeatureFinalCta` + `CtaGrowthArt` (rocket icon). The header and footer are the shared public ones.
- The header's **Pricing** link now goes to `/pricing` (was `/#pricing`) and is highlighted there.
- `styles/pricing.scss` (`so-pricing-*`), registered in `styles/index.scss`. New icons: `Leaf`, `Minus`.

## Data
- One `GET /v1/plans` call (public). Card price/name, card website and page limits, and the comparison rows
  Websites (`max_websites`), Pages Crawl (`max_pages_per_website`), Off-Page SEO (`offpage_seo`) and API Access (`api_access`)
  come from the catalog. A missing or `null` limit reads "Unlimited"; a disabled feature reads "–".
- While loading, or if the catalog fails or lacks a value, the approved design values are shown (layout never changes).

## Open items for product / backend (design vs configuration)
1. **Yearly billing is not configured.** The backend accepts `Month` only and the catalog has no yearly price.
   Yearly is selectable but keeps monthly prices, shows "Yearly billing is not available yet…", and the **Save 20% badge
   is hidden** (`BILLING_TOGGLE.yearlyAvailable = false`). Plan buttons pass `interval=month` until this changes. Needs a BE story.
2. **Plan + interval after sign-in/registration.** Buttons pass `?plan=&interval=` to `/register` (signed out) or
   `/settings/billing` (signed in). `RegisterPage`, `LoginPage` (keeps only `from.pathname`) and `BillingPage` do not yet
   read these parameters. Follow-up story.
3. **Comparison rows without entitlement codes** use the approved copy: On-Page SEO Audit, AI Growth Manager,
   Scheduled Reports & Alerts, Team Collaboration, White-label Reports. `max_team_members` is a number, not an on/off
   switch, so Team Collaboration was not derived from it.
4. **Card copy without catalog values** (e.g. "Email Reports", "Priority Support") is display copy; confirm against the
   production configuration before publishing.
5. **FAQ answers** were written to match current billing behaviour (monthly billing, cancel at period end then Free,
   402 upgrade prompts) and need product approval. Hero claims "14-day free trial" and "No credit card required" are design
   copy with no trial logic found in the backend; confirm.
6. "View All FAQs" goes to the existing `/faqs` placeholder (the story says `/faq`).
7. Illustrations (laptop, FAQ bubble, CTA art) are drawn in inline SVG/CSS; no design exports were supplied, so a
   pixel-exact match needs the Figma source.

## Not fixed (out of scope)
- `LoginPage` drops `location.search` from `state.from`, which affects any deep link with a query.
