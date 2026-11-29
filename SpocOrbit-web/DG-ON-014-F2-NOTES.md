# DG-ON-014 FE Flow 2 — On-Page report export, export queue/history, secure download

## Status
Written against an **ASSUMED** contract. Checked at the time of writing: `../SpocOrbit.Platform` has no export endpoints (only `OnPageReportsController` from Flow 1; its notes list export/download as a Flow 2 follow-up).
The Flow 1 UI was once written on an assumed contract and had to be rewritten, so expect the same here: when BE-ON-014-F2 ships, edit `src/types/onPageExport.ts` and `src/api/onPageExportApi.ts` together, then the tests that mock them.
Typecheck, lint, tests and build were **not** run.

## Routes (`?websiteId=` in every link)
`/on-page-seo/reports/exports` (queue and history; declared before `/reports/:reportId`). Linked from the reports history ("Export history") and the report viewer.

## Assumed API (all `ApiResponse<T>`, base `/v1/on-page-seo`)
| Call | Use |
|---|---|
| POST `reports/{reportId}/exports` `{format}` (header `Idempotency-Key`, 202) | queue an export |
| GET `exports` (`websiteId`, `search`, `status`, `format`, `from`, `sortBy`, `sortDirection`, `page`, `pageSize`) | queue **and** history (one endpoint assumed; the story also lists `exports/history`) |
| GET `exports/{id}`, `exports/{id}/status` | details (refreshed every 4 s while active) |
| GET `exports/{id}/download` (blob + `Content-Disposition`) | authorized download, no storage path or public URL in the browser |
| DELETE `exports/{id}` | delete or archive per server policy |
`OprExport` fields are in `types/onPageExport.ts` (`downloadAvailable`, `expiresAt`, `sizeBytes`, `progressPercent`, `error`). Assumed sort fields: requested, completed, status, format, size.

## UI
- **Export dialog** (viewer: "Download PDF" / "Export CSV"): PDF = executive summary, CSV = detailed data; formats come from the report type. Closes only when idle; 402/403/404/409/429 text shown in the dialog.
- **Queue and history:** `MdTable` (server-side search, status/format/date filters, sort, paging in the URL), Refresh button, per-row Details (drawer), Download (confirm dialog) and Delete (confirm dialog).
- **Download dialog:** confirm, then blob download. Blocked with a reason unless Completed, not expired and `downloadAvailable`; the server stays the authority (410/404 shown).

## Not built
- "Share", the overview stat cards (Downloads: 36, tab counts) and a per-row download on the report history: no story source / no F2 endpoint.
- Cancel (no endpoint), dataset or section picker for CSV (design offers format only), automatic table polling (the details drawer polls; the table has a Refresh button).
- Retry of a Failed export from the queue: request a new export from the report (new idempotency key).

## Open questions
Final routes and how the website is passed; list vs history endpoint; whether the F1 report `file` and F2 exports are two download paths; delete vs archive wording; whether export quota is its own entitlement.
