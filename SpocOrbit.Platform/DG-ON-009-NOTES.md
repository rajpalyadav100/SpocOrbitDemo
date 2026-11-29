# BE-ON-009 — Structured Data Detection and Validation (notes)

Backend only. Builds on DG-ON-003 (page facts) and follows the DG-ON-007 / BE-ON-008 pattern (run queue + worker + immutable snapshot).

## REUSE / EXTEND / BUILD
| Area | Decision |
|---|---|
| `SEO_PageFacts.structured_data_json` | EXTEND content only: now also holds a `microdata` node and a bounded `raw` snippet of invalid JSON-LD (`HtmlFactsExtractor` 1.1.0 -> 1.2.0). No schema change. |
| `dbo.SEO_StructuredData` | BUILD (did not exist) in `V038__structured_data.sql`. |
| Run queue / history | BUILD `seo_structured_data_runs` (same shape as V036/V037). |
| Findings | REUSE `seo_findings` (fingerprint dedupe, `rule_version`, status, regression handling). |
| Fix Center | REUSE: SD codes map to the existing guidance-only `fix.seo.structured_data` template. |
| Legacy rules | KEEP `SEO_STRUCTURED_DATA_MISSING/INVALID` unchanged. No SD rule covers "no structured data". |

## Endpoints (`/api/v1/websites/{websiteId}/audits/{auditId}/structured-data`)
`POST run` (202), `GET summary`, `GET issues`, `GET issues/{issueId}`, `PATCH issues/{issueId}/status`, `GET pages`, `GET entities`, `GET entities/{entityId}`.
Paging query is `pageNumber`/`pageSize`. The audit is the crawl job (repo convention) instead of the ticket's `?crawlJobId=`.

## Statuses
Parsing: Valid / Unsupported / Invalid / Failed. Validation: Valid / NotValidated / Warning / Invalid. Rich result: NotEvaluated / Unknown / Eligible / NotEligible (informational only, never a guarantee).
Issue status reuses Open / Ignored (Resolved only after a passed verification).

## Validator versioning
`SchemaDefinitionCatalog.Version` (`sd-1.0.0`) and `StructuredDataRuleCatalog.Version` (`1.0.0`) are stored per entity / run / finding. Changing a definition's result bumps the version; history is never rewritten. Add a type by adding a `Def(...)` in `SchemaDefinitionCatalog` and bumping the version.

## Configuration (`Analysis:StructuredData`, all optional)
`Enabled`, `PollIntervalSeconds`, `LeaseSeconds`, `MaxAttempts`, `MaxPages`, `MaxPayloadChars` (20000), `MaxBlocksPerPage`, `MaxEntitiesPerPage`, `MaxDepth`, `MaxProperties`, `ParseTimeoutMs`, `MaxAffectedPerRule`, `DetailAffectedLimit`, `FactsBatchSize`.
Note: the extractor's payload cap (20000 chars) is a compile-time constant; `MaxPayloadChars` only applies to what the parser accepts.

## Deployment / rollback
Deploy: ship code, migration V038 runs on startup (additive). Pages crawled before this release have `extraction_version` 1.1.0, so they have no Microdata and no raw snippets; re-run HTML extraction for an audit to get full results.
Rollback: set `Analysis:StructuredData:Enabled=false` (API keeps queueing, nothing is processed). V038 is additive and can stay applied.

## Known limitations / decisions to confirm
- Q1 (route shape), Q2 (no entitlement code) and Q3 (status scope: no InReview/Accepted/Fixed, no Fix Task workflow) were not answered; the recommended options were implemented.
- Issue status is per rule code across the website (as in DG-ON-007), although issues are listed per rule and schema type.
- The affected-page list in a snapshot is capped by `MaxAffectedPerRule`; counts are always exact.
- Microdata is scanned with a bounded regex-based tokenizer (no HTML parser package is referenced); only itemscope/itemtype/itemprop/itemid are read, RDFa is out of scope.
- Rich-result eligibility is modeled only for Product, Article, BreadcrumbList and Event.
- No DB, worker-loop or HTTP integration tests exist in the repo harness; those need a staging SQL Server (apply V038, run a crawl, call the endpoints, check logs).
- The frontend (`SpocOrbit-web`) is a follow-up: types and `*Api.ts` must be copied by hand from the DTOs in `Models/StructuredData`.

## GAP-10 addendum (decision D3)
Q3 is answered by D3: the status `PATCH` also accepts `IgnoredThisRun` and `Fixed` (this audit only, per rule code like the website status; stored in `seo_audit_issue_run_status`, V089). History now shows each audit's own per-audit status instead of always Open. See `GAP-10-NOTES.md`.
