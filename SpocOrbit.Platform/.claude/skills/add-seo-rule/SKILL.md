---
name: add-seo-rule
description: Add a pure SEO rule implementing IRule to the SEO rule engine. Use when a story adds or changes an SEO check.
---

# Add SEO Rule

Scope: only the rule(s) in the story. References: `Application/Seo/IRule.cs`, `SeoRuleEngine.cs`, `Seo/Rules/ContentRules.cs`, `IndexabilityRules.cs`, `TechnicalRules.cs`, `SeoHtml.cs`.

## Steps
1. Pick the file by category (Content / Indexability / Technical) and add a class implementing `IRule`. It must be pure: input is the crawled page data, output is `RuleFinding(code, category, severity, url, detail, recommendation)` items; no I/O, no DI beyond constants.
2. Use a stable, unique rule `code`; the finding fingerprint is SHA-256(`ruleCode|url`) so re-crawls upsert instead of duplicating. Changing a code orphans old findings.
3. Registration is automatic: `Infrastructure/BuilderExtensions.cs` scans the Application assembly for `IRule`. Do not register manually.
4. Reuse `SeoHtml` helpers for HTML inspection.
5. Surfacing: findings already flow to `seo_findings` and `GET /api/v1/websites/{id}/seo/findings`; add a new category/severity value only if needed (update frontend `types/seo.ts`).
6. Tests: extend `Tests/Application/SeoRulesTests.cs` with a positive, negative and edge case.

## Checklist
- Rule never throws on malformed HTML.
- Severity and recommendation text consistent with sibling rules.
