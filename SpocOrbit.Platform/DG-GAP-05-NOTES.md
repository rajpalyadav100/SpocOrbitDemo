# GAP-05 — One owner per SEO check (notes)

Four engines write to `seo_findings`: the crawl-time `IRule` engine, Technical, Metadata and Links & Images. Every fingerprint includes the rule code, so one missing title used to produce three open rows (`SEO_TITLE_MISSING`, `TECH-001`, `META-001`).

After this change, each check has exactly one owner code.

## Ownership map (`Application/Seo/SeoRuleOwnership.cs`)
| Check | Owner | Superseded codes | Treatment |
|---|---|---|---|
| Missing title | META-001 | SEO_TITLE_MISSING, TECH-001 | SEO_* re-coded; TECH disabled |
| Duplicate title | META-002 | TECH-002 | disabled |
| Missing meta description | META-003 | SEO_META_DESC_MISSING, TECH-003 | re-coded; disabled |
| Missing H1 | HEAD-001 | SEO_H1_MISSING, TECH-008 | re-coded; disabled |
| Multiple H1 | HEAD-002 | SEO_H1_MULTIPLE, TECH-009 | re-coded; disabled |
| Image alt missing | IMG-001 | SEO_IMG_ALT_MISSING, TECH-010 | both disabled |
| Broken internal link | LINK-001 | TECH-007 | disabled |
| Redirect chain | LINK-005 | TECH-006 | disabled |
| Noindex | TECH-004 | SEO_NOINDEX | re-coded |
| Canonical | TECH-005 | SEO_CANONICAL_MISSING, SEO_CANONICAL_MISMATCH | re-coded |
| Not HTTPS (GAP-08) | TECH-012 | SEO_NOT_HTTPS | re-coded |
| Mixed content (GAP-08) | TECH-013 | SEO_MIXED_CONTENT | re-coded |

## How it works
- **Re-code (crawl-time).** `SeoScanner` applies `SeoRuleOwnership.Apply` before persisting. A re-coded finding takes the owner's code, category, severity and name, and the crawled page URL. That URL is what the module engines fingerprint. The fingerprint is `code|url` for both writers, so the crawl-time engine and the module MERGE into one row. That row is already in the audit snapshot, which is taken before the post-crawl modules run.
- **Raw codes for verification.** The mapping is applied at persistence, not inside `SeoRuleEngine`, so single-page verification still sees the raw codes. `VerificationExecutionService` compares findings by owner code. The re-coded owner codes are registered as `PageRule` in `VerificationRuleRegistry`.
- **Disable (Technical).** `V092__seo_rule_ownership.sql` adds rule version `1.1` with `is_enabled = 0` for the eight duplicate TECH rules; the `1.0` rows stay as history. `TechnicalSeoService` rejects enabling a superseded rule (422) and ignores an organization override that would re-enable it.
- **Reads.** `SeoRuleOwnershipSql.NotSuperseded` keeps superseded codes out of:
  - the current-findings set (overview);
  - Fix Center groups and summary;
  - Problems;
  - dashboard open issues;
  - snapshot capture (totals, categories and issue rows, which feed the report and `OnPageScoring`).

  Old rows are not updated. Lookups by id and history still return them. A Fix Center link with an old code opens the owner's group.
- **Versioning.** `CrawlerOptions.RuleSetVersion` goes from `1.0.0` to `1.1.0`. `CrawlService` now always stamps the current version: saved crawl settings used to pin the version they were saved with. Audits from before and after the change compare with `ruleSetVersionsDiffer = true`. `SnapshotComparer` matches a superseded code to its owner on the same page, so the check shows as Persistent rather than Resolved plus New. `ComparedIssue.ownerRuleCode` is an additive field.

## Contract impact
- **API and DB.** No route changes. `ComparedIssue.ownerRuleCode` is the only additive field. One seed-only migration (V092) with no schema change.
- **Stored codes.** New findings are stored under the owner codes. The frontend maps the owner codes to readable names in `features/onpage/lib.ts`.

## Known limitations / follow-ups
- **Image alt.** IMG-001 is fingerprinted per image and `SEO_IMG_ALT_MISSING` per page, so the two rows could never merge, and the crawl-time check is disabled instead. Alt findings therefore reach a snapshot only after Links & Images has run. Follow-up: take the snapshot after the post-crawl modules finish.
- **Module tab counts.** Module tabs read their run's `results_json`, not `seo_findings`. Right after a re-crawl, a tab can lag the overview until its module re-runs.
- **Organization overrides.** An organization that disabled TECH-001 will now see META-001, which has no organization override.
- **Fix Center templates.** META-001, META-003 and HEAD-* use the guidance-only `fix.seo.metadata` template. The richer `SEO_*` templates still serve historical findings.
- **Found, not fixed (pre-existing):**
  - The report's Critical split compares category `"1"` with `"Indexability"`.
  - `seo_audit_snapshots.overall_score` is never written.

## Tests
- `SeoRuleOwnershipTests`: map integrity; a page missing a title gives one META-001 finding whose fingerprint equals the Metadata engine's, and the alt check is dropped.
- `TechnicalSeoServiceTests`: a superseded rule cannot be enabled, and an override does not re-enable it. The existing TECH-006 configuration test now runs while the rule is disabled.
- `SnapshotComparerTests`: across a rule-set change, SEO_TITLE_MISSING and TECH-001 match META-001 as Persistent.
- `CrawlServiceTests`: a saved configuration pinned at 1.0.0 still stamps the current rule-set version.
