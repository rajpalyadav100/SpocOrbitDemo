# GAP-08 — hreflang and HTTPS in the Technical module (notes)

The Technical module now checks hreflang (TECH-011) and owns the HTTPS and mixed-content checks (TECH-012, TECH-013). Before this change, hreflang was extracted but never checked, and HTTPS existed only in the crawl-time engine.

## Rules (`Application/Seo/Technical/TechnicalRules.cs`)
| Code | Name | Category / severity | Checks |
|---|---|---|---|
| TECH-011 | Hreflang Issues | Indexability / Warning | Invalid code; no self-reference; an alternate that does not link back; an alternate that redirects, returns non-200, failed or is noindex |
| TECH-012 | Page Not Served over HTTPS | Security / Error | An analyzable page served over `http://` |
| TECH-013 | Mixed Content | Security / Warning | An HTTPS page that loads `http://` resources: src of img, script, iframe or media; `<link>` stylesheet, preload or icon |

- **One finding per page.** The fingerprint is `code|url`, so TECH-011 joins every issue type into one evidence string.
- **Unchecked alternates.** TECH-011 checks only alternates crawled in the same audit. Uncrawled URLs (other domains) and robots-blocked URLs count as unknown and are never flagged.
- **Valid codes.** `TechnicalHreflangCodes` accepts `x-default`, or an ISO 639-1 language with an optional script and ISO 3166-1 alpha-2 region. It also accepts a UN M.49 numeric region such as `es-419`. Mistakes such as `en-UK`, `jp` and `en_US` are rejected.
- **URL normalization.** Hreflang URLs go through `UrlNormalizer` in `TechnicalPageFactory`, so they compare equal to `crawl_pages.url`.

## Data
- **Hreflang input.** `TechnicalSeoRepository.LoadPagesAsync` now reads `hreflang_json` and `insecure_resources_json`.
- **New column.** `HtmlFactsExtractor` 1.3.0 writes `SEO_PageFacts.insecure_resources_json`, a list of up to 50 `http://` resource URLs. Plain `<a>` links and `rel=alternate|canonical` are not resources.
- **Old facts.** Facts extracted by an earlier version leave the column NULL. TECH-013 then falls back to the `http://` image URLs in `images_json` until the page is extracted again.
- **Migration.** `V094__gap08_technical_hreflang_https.sql` adds the column, guarded by `COL_LENGTH` and with an `ISJSON` check. It also seeds TECH-011, 012 and 013 at version 1.0, enabled.

## Ownership (extends GAP-05)
- **Re-coded checks.** `SEO_NOT_HTTPS` → TECH-012 and `SEO_MIXED_CONTENT` → TECH-013. Both are fingerprinted per page, so the crawl-time row and the Technical row merge.
- **Versions.**
  - `SeoRuleOwnership.Version` goes from 1.0.0 to 1.1.0.
  - `CrawlerOptions.RuleSetVersion` goes from 1.1.0 to 1.2.0. Audits on either side of the change compare with `ruleSetVersionsDiffer = true`, and the old codes match their owner.
- **Verification.** `VerificationRuleRegistry` registers TECH-012 and TECH-013 as `PageRule`. TECH-011 compares several pages, so it cannot be re-checked on a single page.

## Fix Center
- **HTTPS.** TECH-012 and TECH-013 use `fix.seo.https` (`SeoHttpsTemplate`). `Generate` does not depend on the rule code, so the template version is unchanged.
- **Hreflang.** TECH-011 uses a new guidance template, `fix.seo.hreflang`, with content in `Fixes/Content/seo.json`.

## Contract impact
- **API.** No route or DTO changes. TECH-012 and TECH-013 use the existing Security category (4).
- **Validators.** The TECH validators already accept `TECH-\d{3}`.
- **Database.** One additive nullable column and three seed rows.
- **Web.** `SpocOrbit-web/src/features/onpage/lib.ts` has names for TECH-011, 012 and 013.

## Known limitations
- **Extractor version bump.** The bump changes every page's content hash the next time it is extracted, so the change detector reports each page as changed once.
- **Crawl-time mixed content is broader.** The crawl-time `SEO_MIXED_CONTENT` check (`SeoHtml.HasInsecureResource`) counts any `http://` `<link href>`, including alternates. It can still open a TECH-013 row that the Technical rule would not produce.
- **Hidden until re-crawl.** Open `SEO_NOT_HTTPS` and `SEO_MIXED_CONTENT` rows are now superseded and hidden from the current views until the next crawl re-codes them (same as GAP-05).

## Tests
- `TechnicalSeoRulesTests`:
  - TECH-011: each issue type, valid reciprocal pairs, uncrawled alternates;
  - hreflang code validation;
  - TECH-012;
  - TECH-013, including the old-facts fallback and HTTP pages.
- `HtmlFactsExtractorTests`: active `http://` resources are recorded; links and alternates are not.
- `SeoRuleOwnershipTests`: `SEO_NOT_HTTPS` is re-coded to TECH-012 with the Technical fingerprint, category and severity.
- `FixTemplateTests`: TECH-011, 012 and 013 resolve to their templates.
- `Gap08MigrationTests`: V094 is embedded, additive and idempotent.
