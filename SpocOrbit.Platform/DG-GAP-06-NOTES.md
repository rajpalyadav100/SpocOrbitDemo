# GAP-06 — Fix Center templates for Content, Links and Images (notes)

Backend only. GAP-04 already gave CONTENT-*, LINK-* and IMG-* guidance-only templates (`fix.seo.content`, `fix.seo.links`, `fix.seo.images`). GAP-06 adds code snippets where the finding's evidence names the element to change, and a coverage test that reads the rule classes instead of the catalogs the templates are built from (the GAP-04 test could not fail for a new catalog rule).

## What changed
| Area | Change |
|---|---|
| Templates (`Fixes/Templates/OnPageTemplates.cs`) | `fix.seo.img_alt` (IMG-001, ContentChange): `<img src alt="[…]">`, keeping the current alt in Before. `fix.seo.img_dimensions` (IMG-004, CodeChange): placeholders for only the missing width/height. `fix.seo.link_target` (LINK-001/002/005/006, ContentChange): `<a href>` before/after; the new href is the final URL (002/005) or the canonical URL (006) from the evidence; LINK-001 gets a placeholder. |
| Catalog (`FixTemplateCatalog`) | Registers the three templates. `fix.seo.links` / `fix.seo.images` take the catalog codes minus the ones a snippet template owns, so a new catalog rule still lands on guidance. `fix.seo.content` is unchanged. |
| Helper (`SeoTemplateBase.AllUrls`) | Every URL in the evidence, in order. |
| Content (`Fixes/Content/seo.json`) | Template-level entries for the three new keys (safety net; the per-rule entries from `OnPageFixContent` still win). |

Unchanged: CONTENT-*, IMG-002, IMG-003, LINK-003 and LINK-004 stay guidance only.

## Safety
- Evidence is untrusted: control characters stripped, every value HTML-encoded, output passes `FixOutputValidator`.
- Link URLs (old and new) must be http(s) on the website's domain, otherwise guidance only. Image `src` must be absolute http(s); a CDN host is allowed because the template only echoes the image's own address.
- LINK-005 without a known final URL ("its destination") and unreadable evidence fall back to guidance only, never an exception.

## Versioning and contract impact
- New keys start at version 1. `fix.seo.links` / `fix.seo.images` keep version 1: only their rule codes moved, `Generate` is unchanged (GAP-04 precedent).
- The recommendation cache key includes the template key, so the moved rules generate new recommendations; earlier guidance rows under the old keys are left unused.
- No route, DTO, interface or DB change. No migration. The UI now shows code examples, ContentChange/CodeChange and a review requirement for these six rules.

## Limitations
- SEO findings store free-text evidence only (no page HTML, no `evidence_json`), so the templates parse the wording written in `Seo/Links/LinkImageRules.cs`. If that wording changes, the fix quietly becomes guidance only.
- Snippets are minimal tags; the notes tell people to change only the href / alt / size and keep the other attributes and link text.
- IMG-003 could get a `srcset` example (its evidence has both sizes); out of scope.

## Tests
`FixTemplateTests`:
- every implemented `IContentRule` / `ILinkImageRule` resolves to a template with reviewed content (fails for a rule added without one);
- the On-Page coverage test now expects a snippet for the six rules and guidance for the rest;
- LINK-002 / LINK-006 replace the href with the evidence URL; LINK-001 gets a placeholder; an off-site URL falls back to guidance;
- IMG-001 keeps the current alt in Before; IMG-004 adds only the missing attribute.
