# GAP-35 — Click-depth rule for Technical SEO (notes)

Decision D10: yes. New Technical rule **TECH-014 "Page Too Deep in Site Structure"** (category Links, default severity Info).

## What changed
| Area | Change |
|---|---|
| Rule (`ClickDepthTechRule`, `TechnicalRules.cs`) | Reports analyzable pages more than `maxDepth` clicks (default 3) from the home page. Depth is the shortest path over the stored internal links (`SEO_PageFacts.links_json`), walked from the crawl's `Homepage` row. A redirect is not a click (the page and its redirect target share a depth); canonicals are not followed. |
| Page load | `TechnicalSeoRepository.LoadPagesAsync` also selects `crawl_pages.discovery_source`; `TechnicalPage.DiscoverySource` / `IsHomepage`. |
| Settings | `TechnicalSeoService.ValidateConfiguration`: allowed keys are per rule (`TECH-006` → `maxHops`, `TECH-014` → `maxDepth` 1–20). Set through the existing `PUT .../technical/rules/TECH-014`. |
| Seed (`V100__gap35_technical_click_depth.sql`) | MERGE seeds TECH-014 v1.0, enabled, `configuration_json = {"maxDepth":3}`. Seed only, no DDL; re-running never overwrites a row. |
| Fix Center | TECH-014 added to `fix.seo.technical` (guidance only). `Generate` is unchanged, so no version bump. |
| Web | `RULE_NAMES['TECH-014'] = 'Page too deep'`. The rules dialog, findings and summary already render whatever the API returns. |

## Why not `crawl_pages.depth`
The crawler queues homepage, seed, sitemap and "existing URLs" all at depth 0, and sitemap discovery is on by default. The stored depth hides deep pages that are listed in a sitemap.

## Behaviour and contract impact
- No route, DTO, request or interface change. A new rule appears in existing rule, finding, summary and export responses.
- `RuleSetVersion` (hash of `code@version`) changes for every organization on the next evaluation, so audit history shows a new rule set and TECH-014 findings appear as new. This is expected.
- No crawler, extractor or `SeoRuleOwnership` change. TECH-014 is not single-page verifiable, so it is not added to `VerificationRuleRegistry` (same as TECH-011).

## Limitations
- No `Homepage` row (homepage discovery off) → no findings.
- Pages not reachable over stored links are not reported (orphan detection is out of scope).
- Pages deeper than the crawl's `max_depth` (default 5) are never fetched, so a `maxDepth` at or above it finds nothing.
- Partial crawls (plan page limit, failed extraction) break paths, so depths are "in this crawl".
- Links come from extraction facts, not the crawler's fetch-time link list. Small differences (for example rendered links) are possible.

## Tests
- `TechnicalSeoRulesTests`: depth over the link graph with a redirect hop and sitemap-sourced pages; the `maxDepth` override; no homepage → no findings.
- `TechnicalSeoServiceTests`: `maxDepth` accepted for TECH-014, rejected when out of range or on TECH-006; `maxHops` rejected on TECH-014.
- `Gap35MigrationTests`: V100 is embedded and idempotent and seeds TECH-014.
- The GAP-04 test (`FixTemplateTests.EveryOnPageRuleCode_HasAGuidanceTemplate_AndReviewedContent`) covers TECH-014 through its `ITechnicalRule` scan.
