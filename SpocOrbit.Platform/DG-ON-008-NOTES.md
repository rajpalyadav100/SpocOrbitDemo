# BE-ON-008 / DG-ON-008 - Sitemap Discovery, Parsing and Indexability Validation

Backend only. Frontend (FE-ON-008), keyword mapping, content briefs and AI suggestions are out of scope.

## Reused (nothing duplicated)
- Tables `seo_sitemap_audits` / `seo_sitemap_urls` already existed (V036, not edited). `seo_findings` (issues), `crawl_jobs`, `crawl_pages`, `SEO_PageFacts`.
- `UrlNormalizer` (same normalization as the crawl), `RobotsPolicy`, `ITextResourceFetcher` -> `SafeHttpPageFetcher` -> `SsrfGuard` (every redirect hop), `CrawlerOptions` (robots size, user agent), `ResolutionSql`, the DG-ON-007 run-queue/worker pattern.
- Existing `SitemapParser`/`SitemapDiscovery` (used by the crawl) are unchanged; `SitemapXmlParser` is the richer parser for this story.

## Database (V037, forward-only, additive, idempotent)
- New `seo_sitemap_runs` (queue + immutable snapshot, one Pending/Running run per audit).
- Columns added: audits `parent_sitemap_audit_id`, `discovery_source`, `discovered_at`, `validation_status`, `warning_url_count`; urls `normalized_url`, `canonical_match_status`, `is_found_in_crawl`, `last_crawled_at`, `issue_count`.
- `seo_sitemap_urls.validation_status` check replaced by `..._v2` that also allows `Warning`.
- Story column -> V036 column: total_urls = discovered_url_count, error_count = invalid_url_count, file_size_bytes = response_bytes, last_modified = sitemap_last_modified, url = loc_url, crawl_status_code = http_status_code, indexability_status = is_indexable (1 Indexable / 0 Noindex / NULL Unknown), validation_message = validation_error, processed_at = completed_at. No EF Core: the repo uses Dapper + embedded T-SQL.
- Rollback: see the header of `V037__sitemap_audit_processing.sql` (drop `seo_sitemap_runs`, restore the check, drop the added columns). Applied scripts are never edited. No cascade deletes; history is kept.

## API (`/api/v1/websites/{websiteId}/audits/{crawlJobId}/sitemaps`, tenant-scoped, 404 for other tenants)
`POST validate` (202) - `GET summary` - `GET comparison` - `GET ""` (list) - `GET {sitemapId}` - `GET {sitemapId}/urls` - `GET issues` - `GET issues/{issueId}`. Lists are paged/filtered/sorted server-side (`page`, `pageSize` 1-100, allow-listed `sortBy`, `sortDirection`).
When the audit has no crawl pages the comparison state is `Unavailable` and the crawl-based counts are `null`, never zero.

## Rules SM-001..SM-011 (catalog version 1.0.0, `Seo/Sitemap/SitemapRuleCatalog.cs`)
Default severity: Error SM-001, SM-004, SM-006, SM-009; Warning SM-002, SM-003, SM-005, SM-008, SM-010, SM-011; Info SM-007. Override per rule with `Analysis:Sitemap:SeverityOverrides:SM-007=Warning`.
Decisions: 401/403/429 are not "not found" (no SM-004); a redirect is a warning, not a broken URL; a URL missing from the crawl is informational; a noindex page listed in a sitemap marks the URL as Warning (no rule code exists for it); `.gz` sitemaps are rejected; robots.txt that cannot be read produces no SM-008; sitemaps are only fetched inside the website scope (host, sub-domains, allowed domains).

## Configuration (`Analysis:Sitemap`, all optional, no secrets)
`Enabled`, `PollIntervalSeconds`, `LeaseSeconds`, `MaxSitemapBytes` (5 MB), `MaxUrlsPerSitemap` (50 000), `MaxTotalUrls`, `MaxDepth` (3), `MaxSitemapFiles` (50), `RequestTimeoutSeconds` (15), `MaxRetries` (2), `RetryBackoffMilliseconds`, `MaxConcurrency` (3), `MinRequestIntervalMilliseconds`, `AllowedContentTypes`, `CommonLocations`, `AllowSubdomains`, `SeverityOverrides`.

## Deployment / validation checklist
1. Deploy; the migrator applies V037 on startup. 2. Complete a crawl, then `POST .../sitemaps/validate`. 3. In staging validate: valid, nested, malformed, oversized, looping and out-of-scope sitemaps; check structured logs (no XML payloads are logged). 4. No new cloud service or provider is needed.
