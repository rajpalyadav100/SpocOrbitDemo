# GAP-04 — Fix Center guidance for Content, Links, Images and Sitemap rules (notes)

Backend only. On-Page modules already write their findings to `seo_findings`, so Fix Center sees them. Until now, rules without a template were dropped from the Fix Center list, and `/fix-center/rules/{code}` returned `FIX_GROUP_NOT_FOUND` (404). That 404 is the "no guidance" page behind "Create Fix Task".

## What changed
| Area | Change |
|---|---|
| Templates (`FixTemplateCatalog`) | New guidance-only `GuidanceTemplate` keys: `fix.seo.content` (CONTENT-*), `fix.seo.links` (LINK-*), `fix.seo.images` (IMG-*), `fix.seo.sitemap` (SM-*), `fix.seo.cannibalization` (KEYWORD-CANNIBALIZATION). Their rule codes come from the module catalogs, not hard-coded lists. |
| Structured data | `SD-004` and `SD-008` are emitted but had no template. They are added to `fix.seo.structured_data`; `Generate` is unchanged, so there is **no version bump**. |
| Content (`FixContentCatalog`) | Per-rule entries for the CONTENT, LINK, IMG, SM, SD, META and HEAD rules are derived from each module catalog in `OnPageFixContent`: impact = the description; steps = the recommendation, where to change it, and re-run the audit; plus one Google Search Central reference. A JSON entry for the same code wins. |
| JSON (`Fixes/Content/seo.json`) | Template-level entries for `fix.seo.technical`, `metadata`, `content`, `links`, `images`, `sitemap` and `cannibalization`. TECH and META/HEAD pages used to show the accessibility `Fallback` text. |
| JSON per-rule overrides | `CONTENT-002`, `SD-008`, `META-005` and `META-006`. Their catalog wording ("automatic", "guarantee(d)") fails `FixOutputValidator`'s banned-wording rule, so they get reviewed wording. The catalogs are not edited, so their `Version` is unchanged. |
| Titles (`FixRuleTitles`) | On-Page codes show the catalog name (for example "Thin Content") instead of the raw code. |

## Not reused
`fix.seo.internal_links`, `fix.seo.broken_link` and `fix.seo.image_alt` describe the older page-level `SEO_*` rules (`SEO_BROKEN_PAGE` is a broken page, not a broken link), and `SeoImageAltTemplate` emits an alt-text HTML example that does not suit IMG-002…004. New keys also leave the existing template versions and stored recommendations untouched.

## Behaviour and contract impact
- No route, DTO, interface or DB change. No migration.
- These rules now appear in the Fix Center list and summary counts, `GET /api/v1/fix-center/rules/{code}` returns 200, and Problem guidance reports `hasFix: true`.
- `fix_recommendations` stores a copy of the steps when a fix is generated. Fixes generated earlier for SD rules keep the old shared text until their evidence changes. No recommendations existed for the newly templated rules.

## Limitations
- TECH content is template-level only: the per-rule TECH text lives only in the `V031` seed data (`recommendation_template`), not in code.
- Cannibalization guidance is generic; the finding-specific recommendation stays on the cannibalization detail page.
- PERF-* is out of scope: the Performance module does not write `seo_findings`, so its rules never reach Fix Center.

## Tests
`FixTemplateTests`:
- every code from the Content, Link/Image, Sitemap, Structured Data and Metadata catalogs, every `ITechnicalRule`, and KEYWORD-CANNIBALIZATION has a guidance-only template and content;
- the content comes from the catalog text;
- the On-Page title comes from the catalog.

The existing tests also cover the new entries: content wording, step limits and reference hosts, and template uniqueness.
