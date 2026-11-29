# DG-ON-016-FE — On-Page SEO Settings page

## What was built
- A new **Settings** tab is the last tab of the On-Page SEO navigation (`OnPageHeader`). It opens `/on-page-seo/settings?websiteId=…&section=…`.
- The page is `features/onpage/OnPageSettingsPage.tsx`. Each section is its own component in `features/onpage/settings/`:
  - Crawl Schedule
  - Auto-Run Modules
  - Crawl Scope
  - Advanced Settings (Execution behaviour)
  - Notifications
- State lives in the page with `useState`; there is no Redux slice. One draft covers every section, so selections are kept when switching sections.
- **Unsaved changes** reuse `recommendations/useUnsavedGuard`. It asks before leaving through an in-app link, before switching website, and before closing or reloading the browser tab.
- **Run Crawl Now** reuses `crawlApi.startCrawl` (`POST /v1/websites/{id}/crawl/jobs` with an `Idempotency-Key`). No new crawler or scheduler code was added.
- Styles are in the `.so-onset__*` block, `layout.scss` (DG-ON-016).

## Decisions (approved)
1. **The backend contract is a draft.** DG-ON-016-BE does not exist yet. The frontend is built against the contract below and the tests mock it. It will be checked against the real backend in DG-ON-016 integration.
2. **robots.txt is always on.** The switch is shown on and disabled, and the value is never sent.
3. **Permissions:** Owner and Admin can edit (`isAdminRole`). Members see the settings read-only with an info message and can still use Run Crawl Now (manual crawls are already allowed for members on Crawl & Discovery). **The backend must enforce this itself:** the crawl write endpoints today only require `[Authorize]`.

## Draft API contract (for DG-ON-016-BE)

### `GET /v1/websites/{websiteId}/crawl/settings`
Returns `ApiResponse<CrawlSettings>`. The full shape is in `src/types/crawlSettings.ts`:
- `websiteId`, `isDefault` (true when nothing is saved yet), `version` (concurrency token).
- `schedule`:
  - `enabled`, `frequency`
  - `dayOfWeek` (used only for `Weekly`)
  - `timeOfDay` as `HH:mm`
  - `timezone`: `"Website"` or an IANA zone
  - `nextRunAt`, computed by the backend
  - `supportedFrequencies[]`, `supportedTimezones[]`
- `modules[]`: `{ code, label, description, executable, available, unavailableReason, selected }`. This is the backend registry of audit modules. It must **not** include Overview, Crawl & Discovery, Page Facts, Reports or Website Changes. Audit Monitoring appears only when `executable` is true.
- `scope`:
  - `source`: `WebsiteUrl`, `Sitemap` or `DiscoveredUrls`
  - `sources[]`: `{ code, available, reason }`
  - `websiteUrl`, `sitemapUrl`, `discoveredUrlCount`
  - `maxPages`, `planMaxPages` (taken from the plan's entitlement), `planName?`
  - `maxDepth`, `maxDepthLimit`
  - `includePatterns[]`, `excludePatterns[]`
  - `respectRobotsTxt: true`
- `execution`:
  - `skipUnchanged`, `avoidOverlap`, `retryFailedPages`, `stopAtPlanLimit`
  - `retryMaxAttempts?`, `retryDelaySeconds?`: send these only if the retry policy can be configured
  - `unsupported?`: `{ key: reason }`
- `notifications`: `{ supported[], crawlCompleted, crawlFailed, planLimitReached }`, or `null` when no notification options exist.

### `PUT /v1/websites/{websiteId}/crawl/settings`
- Send the `If-Match: <version>` header. The body is `UpdateCrawlSettingsRequest`. `respectRobotsTxt` is never sent.
- The response is the **normalized** `CrawlSettings`, including the new `nextRunAt` and `version`. The UI replaces its form with this response.
- Error responses the UI handles:
  - **422** field errors; the UI shows them flattened into one message.
  - **402** plan limit.
  - **403** forbidden.
  - **409 / 412** stale version.
  - **428** missing If-Match.

### Run Crawl Now: the existing `POST /v1/websites/{websiteId}/crawl/jobs`
- **202** returns a `CrawlJob`.
- **409** means a crawl is already running. The UI shows the active job id if it is in `payload.id` or `errors.activeJobId[0]`.

## Assumptions and open items
- **Schedule data:** the schedule must be stored in the same `crawl_schedules` row that the Schedule dialog and Audit Schedules already use (one per website). Otherwise there are two sources of truth.
- **Job link:** there is no crawl-job detail page. The job link goes to Crawl & Discovery (`?websiteId=`), which shows the current job.
- **Page-limit notification:** no "Plan page limit reached" notification event exists yet. It is shown only when `notifications.supported` includes `PlanLimitReached`.
- **URL patterns:** the client rules are an assumption: each pattern starts with `/`, has no spaces, is at most 200 characters, there are at most 20, separated by commas, and `*` is a wildcard. The backend rules decide.
- **Time options:** the time picker uses 30-minute steps. `Monthly` appears only if the backend lists it in `supportedFrequencies`.
- **Modules required:** when automatic crawling is enabled, at least one module must be selected. This needs product confirmation.
- **Tab label:** the existing tab text stays "Website changes" (the design shows "Website Changes"); AC1 forbids changing existing labels.
- **Toasts:** no On-Page page mounted `<ToastRegion/>` before this story, so toasts from other on-page pages are not visible. This page mounts its own. The other pages are noted here and not fixed.
