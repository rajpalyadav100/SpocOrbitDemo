# DG-ON-007 — Internal Link and Image Analysis (backend)

Routes (all `ApiResponse<T>`, tenant-scoped, `auditId` = crawl job id), base `api/v1/websites/{websiteId}/audits/{auditId}/links-images`:

| Method | Path | Notes |
|---|---|---|
| POST | `run` | 202. Queues the analysis; a queued/running run is returned with `alreadyInProgress`. 409 if the audit is not completed or has no extracted page facts. |
| GET | `summary` | Totals, link/image issue distributions, internal-link distribution, key insights, crawl coverage. `status = NotEvaluated` until a run completes. |
| GET | `issues` | `type` (Link/Image/All), `search`, `status`, `severity`, `category`, `ruleCode`, `page`, `pageSize`, `sortBy`, `sortDirection`. One row per rule. |
| GET | `internal-links` | `search`, `linkType`, `status` (2xx..5xx / code / NotChecked), `redirecting`, paging, sort (`sourceUrl,targetUrl,anchor,status,hops`). Rows carry incoming/outgoing counts. |
| GET | `images` | `search`, `altStatus`, `format`, `minBytes`, `maxBytes`, `validationStatus`, `issue` (MissingAlt/LargePayload/MissingDimensions/Broken), paging, sort. |
| GET | `issues/{issueId}` | Rule, version, affected pages (first 50) with evidence, HTTP/redirect/image data, audit context, history. |
| PATCH | `issues/{issueId}/status` | `OrgMember`. Body `{ "status": "Open" \| "Ignored" }`. |
| GET | `export` | CSV, `scope=issues` (default) / `links` / `images`, same filters as the lists. |

## Design
- **Tables**: `seo_page_links` / `seo_page_images` come from the unchanged V035 `Links_Images_Schema`. **V036** adds only `seo_link_image_runs` (queue + immutable snapshot + progress), the one-active-run-per-audit index and unique `(crawl_job_id, occurrence_hash)` indexes on both tables. No deletes or cascades; older audits stay readable.
- **Pipeline** (`LinksImagesService`, driven by `LinksImagesWorker`, `Analysis:LinksImages:Enabled`): extract from `SEO_PageFacts.links_json/images_json` → validate → evaluate → upsert `seo_findings` (fingerprint `rule|page|target`) → snapshot.
- **Classification**: host comparison (site host, www form, sub-domains when `AllowSubdomains`, `seo_audit_configurations.allowed_domains_json`), never a URL substring. Normalization is the shared `UrlNormalizer.Normalize` (query string kept).
- **Validation** reuses `IPageFetcherResolver` → `SafeHttpPageFetcher` (SSRF guard per hop, size/time caps): no new HTTP client. Redirects are followed one hop at a time up to `MaxRedirectHops`; images are never downloaded (headers only). Internal links to pages the crawl already fetched reuse the crawl's status/redirect data (no request). Each distinct URL is validated once per audit. External links are classified and stored but not requested.
- **Transient failures** (timeout, network, 408/425/429, persistent after bounded retries) are stored as `Failed`, never as broken. Blocked destinations are `Skipped`.
- **Rules** (`Application/Seo/Links`): code-defined, versioned catalog (`1.0.0`) + thresholds in `LinksImagesOptions`, the same mechanism as DG-ON-006. LINK-001..006, IMG-001..004.

## Decisions / assumptions to confirm
1. **IMG-005 / IMG-006 are not implemented**: no approved definition exists in the repo and the story forbids inventing rule meanings. Add them to `LinkImageRuleCatalog` once defined.
2. **Status**: only `Open`/`Ignored` are accepted (as DG-ON-006). `Fixed` follows a passed verification (Resolved); `InReview`/`Accepted` would need an enum + schema change. Status applies per rule across the website. Audit trail = structured log (same as DG-ON-006).
3. **IMG-003 needs natural dimensions**, which are only known if image bytes are read. Validation is header-only, so natural width/height stay null and IMG-003 reports nothing until a bounded header reader is added.
4. **Rules table**: thresholds live in options + versioned catalog, not a new DB rules table (matches DG-ON-006; avoids a second rule-config mechanism).
5. **Subdomain scope**: `AllowSubdomains` (default true) plus the configuration's allowed domains. `websites` has no canonical-host column.
6. Re-processing an audit never deletes rows; if page facts are re-extracted with different links, superseded occurrences remain.
7. Per-host pacing (`HostRateLimiter`) is in-process, so several worker instances multiply the effective rate.
8. Fix-task information in the issue detail and plan-limit entitlements are not wired (no matching feature code / task link exists yet).

## Rollback
V036 is additive and idempotent. Rollback = disable the worker (`Analysis:LinksImages:Enabled=false`) and leave the tables; to drop, remove `seo_link_image_runs` and the three `UX_*` indexes manually. No existing table is altered.

## GAP-10 addendum (decision D3)
The status `PATCH` now also accepts `IgnoredThisRun` and `Fixed`. Both apply to this audit only and are stored in `seo_audit_issue_run_status` (V089), never in `seo_findings`, so `Resolved` still only follows a passed verification. `Open`/`Ignored` keep their website-wide meaning; `Open` also clears the per-audit status. See `GAP-10-NOTES.md`.

## GAP-29 addendum (decision D8)
Item 3 above is resolved: image validation now reads at most `ImageHeaderMaxBytes` (64 KB) leading bytes of each 2xx raster image in the same SSRF-guarded request, parses PNG/GIF/JPEG/WebP dimensions and stores `natural_width/natural_height`, so IMG-003 reports. Images are still never fully downloaded; extra bytes are capped per run by `MaxImageHeaderBytesPerRun`. See `GAP-29-NOTES.md`.
