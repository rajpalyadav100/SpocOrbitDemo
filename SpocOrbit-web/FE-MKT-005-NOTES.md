# FE-MKT-005 — Public SEO Reporting feature page (`/features/seo-reporting`)

## What changed
- New public route `/features/seo-reporting` (`features/marketing/SeoReportingFeaturePage`) inside `PublicLayout`, outside `ProtectedRoute`. Tab title: "SEO Reporting Features · SpocOrbit".
- Sections, in the reference order: hero (SEO Reporting pill, heading, Start Free Trial / Schedule a Report Demo, laptop "SEO Report" illustration with plant and PDF badge), four reporting benefits, "Comprehensive SEO Reporting" (6 cards) beside the "Sample SEO Report" preview, "Report Templates" (3 thumbnails) beside "Automate & Share" (3 steps with arrows), "Why Use SpocOrbit Reports?" (delivery illustration + 5 benefits), purple CTA banner (target icon, growth art). Header and footer are the shared FE-HOME-001 components.
- All copy, icons, sample figures and destinations live in `features/marketing/seoReportingContent.ts`.
- New visuals/sections: `SeoReportPreview`, `SampleSeoReport`, `ReportingOverview`, `ReportTemplateCard`, `TemplatesAndAutomation`, `ReportDeliveryIllustration`.
- Reused: `FeatureHero`, `MarketingFeatureCard`, `WhySection`, `FeatureFinalCta`, `CtaGrowthArt`, `MarketingPreviewFrame`, `PreviewStatTile`, `PreviewLineChart`, `StatsStrip` (benefits row, `so-mkt-benefits` modifier), `.so-pricing-laptop`.
- Shared components extended with optional props only (existing pages render unchanged):
  - `WhyContent.titleTail` → `WhySection` renders plain text after the accent ("Reports?").
  - `PreviewLineChart`: optional `xLabels` and `yAxis` (Sample SEO Report axes).
  - `PlatformDashboardPreview`: `Plant` exported with an optional class.
- `publicNav.ts`: `SEO_REPORTING_FEATURE_PATH`; header Features → SEO Reporting and footer Product → SEO Reporting now link to the new page (were `/#features`).
- Platform Features: "Scheduled Reports → Learn More" now links to `/features/seo-reporting`.
- Styles: `FE-MKT-005` block at the end of `styles/marketing.scss`.

## Behaviour
- Start Free Trial (header, hero, banner): `/register` signed out, `/dashboard` signed in (`useTrialPath`).
- Schedule a Report Demo: `VITE_CONTACT_BOOKING_URL` in a new tab when set; otherwise `/contact` (no invented URL).
- Report cards, template cards and workflow steps are display-only (no links, no controls, no report generation).
- Hero and sample report figures (+320%, +185%, +4.8x, 92/100, 1.2M, 3.4K, Oct 1 – Oct 31, 2026, May–Oct trend) are illustrative: each figure carries an "Illustrative …" accessible label and its inner markup is hidden from assistive tech.

## Open items / blockers
- **Product sign-off — capabilities shown as designed but not evidenced in the product:** Competitor Report, Keyword Report, Client Report (White-Label), Executive Summary template, HTML report output (On-Page reports export PDF/CSV only). Decision for this story: keep exactly as the reference.
- Booking URL not supplied (`VITE_CONTACT_BOOKING_URL`).
- Laptop, plant, PDF badge, template thumbnails, envelope and growth art are inline SVG/CSS recreations of the reference raster; swap in official illustrations if brand provides them.
- Reference is a single ~1024 px raster without specs; pixel-level QA at 1440/1280/1024/768/390/360 px and PR screenshots still to do.
- Pre-existing, not fixed: `PublicHeader` actions overflow at ~1024 px; `PublicLayout` does not scroll to top on route change.
- Not run in this story (per instructions): build, typecheck, lint, tests.
