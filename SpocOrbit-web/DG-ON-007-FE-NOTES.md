# DG-ON-007 (FE-ON-007) — Links & Images (Internal Link and Image Analysis)

Frontend only. Route `/on-page-seo/links-images`, detail `/on-page-seo/links-images/issues/:issueId` (both under the existing `ProtectedRoute` > `AppShell`).
Reached from the On-Page SEO sub-nav tab "Links & Images" (the 004-006 precedent; no sidebar change).

## Contract
`types/linksImages.ts` / `api/linksImagesApi.ts` mirror the real BE-ON-007 (`LinksImagesController`, `Models/LinksImages/LinksImagesModels.cs`).
An earlier draft was written before the controller was read and crashed on the real summary (`categories` / `rules` do not exist). Points that matter:
- Paging is `page` + `pageSize` (the list params type keeps `pageNumber` for `MdTable`; the API module maps it). Issues are filtered with `type=Link|Image`.
- Summary has no category or rule lists, so the Category / Rule filter options are constants (`LINK-001..006`, `IMG-001..004`; IMG-005/006 have no
  approved definition on the backend). Internal-link status filter is an HTTP class (`2xx`..`5xx`, `NotChecked`); redirect filter is `redirecting=true|false`.
  Image filters: `altStatus`, `format` (lower-case, e.g. `jpeg`), `validationStatus`, `issue` (`MissingAlt|LargePayload|MissingDimensions|Broken`).
- Export `scope` is `issues` (with `type`), `links` or `images`, with the active tab's filters.
- `POST run` exists, so Run Analysis works like Content Quality (polling while Pending/Running).

## Where the story and the backend differ (decisions to confirm)
1. **Ignore (This Run) / Mark as Fixed.** The backend accepts only `Open` or `Ignored` (`PATCH .../status`, body `{status}`), applies it to the rule for the
   **whole website, including later audits**, and rejects `Resolved` (set only after a passed verification). So the UI offers **Ignore Rule** / **Reopen**
   with a visible note saying the ignore covers future audits (nothing is hidden), and **Mark as Fixed is shown disabled**. This follows DG-ON-006.
   A per-run ignore or a Fixed status needs a backend change.
2. **Affected pages** come back as one array (the first N occurrences) in the issue detail, not paged. Search, the HTTP-class status filter and paging run
   on that array in the browser (`pageAffected`); the table says "Showing the first N of M occurrences". There is no indexability, anchor text, alt text
   or last-crawled data, so those columns and the indexability filter are not shown.
3. **Detail tabs.** History is one row per audit (no previous status, change time or user). Rule Details has no evaluation criteria or detection-evidence
   text; it shows the description, version, evaluation time and crawl coverage, with the recommendation in its own section. Evidence shows the fields the
   backend sends (no alt text, dimensions, file size or content type on issue evidence; those are in the Images tab).
4. **Permissions.** No per-issue permitted-action list exists. Owner/Admin/Member see Ignore/Reopen and Create Fix Task; others see neither (the backend still
   answers 403 through `mdErrorMessage`).
5. **Create Fix Task** links to the existing Fix Center rule page (`/fix-center/rules/:ruleCode?websiteId&auditId&issueId&source=links-images`); no task workflow
   is created here. Whether Fix Center resolves `LINK-###` / `IMG-###` rules is unverified.
6. **Change arrows on the KPI cards** (design: "↑ +7.4%"). The summary has no change figures, so the page also loads the summary of the next older
   completed audit and shows the difference between the two audits' backend values (one decimal; nothing when there is no earlier analyzed audit or
   its value was 0). Up is green for links/images and red for broken, redirecting, orphan and issue counts. This is the only derived figure; move it
   to the backend (as in 006's `change`) when the summary DTO gets one.
   **Resolved by GAP-11:** the summary now carries `changes` (computed by the backend); the second summary request and the subtraction are removed.
   Only the up/down colouring (`upIsGood`) stays in the UI.
7. No sorting (not in the story).

## Shared code touched (backward compatible)
- `pageFacts/hooks.ts` `useRequest`: `run` receives an `AbortSignal`; a new request or unmount aborts the previous one (story: cancel obsolete requests).
- `metadata/MdTable.tsx`: `load` receives that signal as an optional second argument.
- `onpage/lib.ts` (`LINKS_IMAGES_PATH`), `OnPageHeader` (sub-nav tab), `AppRoutes`, `routeTitles` (+ test), `layout.scss` (`DG-ON-007` block).

## GAP-10 addendum (decision D3)
Mark as Fixed is enabled and Ignore This Run is added next to Ignore Rule (row menu and Quick Actions, from `statusActions` in `linksImages/lib.ts`). The "set automatically after a passed verification" note is removed; a scope note (linked with `aria-describedby`) states which actions apply to this audit only and which to the whole website. Fixed is labelled "Fixed (unverified)".
