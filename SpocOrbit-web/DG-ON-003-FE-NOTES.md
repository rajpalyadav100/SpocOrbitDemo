# DG-ON-003 (FE-ON-003) — HTML Extraction & Normalized Page Facts UI

## Route
- `/on-page-seo/page-facts` (tab, filters, `websiteId`, `auditId` in the query string)
- `/on-page-seo/page-facts/:crawlPageId?websiteId=&auditId=` (detail; back link returns to `?tab=pages`)

## API (matches `PageFactsController` + `Models/PageFacts/PageFactsModels.cs` in SpocOrbit.Platform)
Prefix `/v1/websites/{websiteId}/audits/{auditId}`; an audit is a crawl job (`auditId` = job id), runs come from `getCrawlHistory`.
- `POST extractions` body `{retryFailedOnly}`, Idempotency-Key; 202 `{auditId,status:Queued|NothingToExtract,totalPages,eligiblePages,message}`; 409 = already queued or audit not completed
- `GET extractions/summary` -> `status` NotStarted|InProgress|Completed, extracted/partial/failed/pending/skipped/html pages, totalImages, totalLinks
- `GET page-facts/overview` -> `{count,percentage}` per element (percent over completed pages), `languages` map
- `GET page-facts` — `pageNumber,pageSize,search,status(All|Completed|Failed|Pending|Skipped),type(All|HTML|NonHtml),issues(All|HasIssues|NoIssues),sortBy,sortDirection`
- `GET page-facts/{crawlPageId}` — flat DTO, JSON collections as structured JSON
- `GET page-facts/elements` — `type,search,pageNumber,pageSize`; rows are `{crawlPageId,pageUrl,type,name,value,detail}`

## Decisions
- "Successful" = `extractedPages`, "Partial" = `partialPages` (completed, missing title/description/H1), "Failed" = `failedPages`. Skipped/Pending legend rows appear only when present.
- Pages Extracted card = `totalPages - pendingPages`.
- Start Extraction is enabled unless a run is in progress; the backend decides eligibility (409). "Retry failed pages" sends `retryFailedOnly`.
- Structured Data "View JSON" loads the page detail on demand (the elements endpoint carries no JSON).

## Gaps (backend does not provide; UI omits rather than invents)
- Trend percentages (no history in the summary).
- Headings level filter, Links internal/external filter (elements endpoint has `type`/`search` only).
- Image dimensions/loading, link rel/nofollow, response status/final URL/redirects/fetch time in the element tabs (available per page in the detail view only; no redirects or fetch time at all).
- Meta Description is not a sortable column (`sortBy` list excludes it).
- Per-row "More actions" menu; structured-data validation status beyond valid/invalid.
- No "Extracted" chip label: chips show the enum (Completed/Failed/Pending/Skipped).

## Noted, not fixed
- Design typo "Succssful" not copied.
