# FE-OFF-001 — Off-Page SEO UI, Configuration and User Flow

Extends the FE-OP-001 foundation (`src/features/offpage/`). `OffPageSeoPage` is the shell (header, website selector, access check via the overview endpoint, tab nav); each tab is a child route rendered in its `<Outlet/>`.

## Routes
`/off-page-seo` (Overview) · `/configuration` · `/websites` · `/access` · `/activity`. The selected website stays in `?websiteId=`.

## Backend contract (BE-OFF-001, `OffPageController`)
- `GET /v1/websites/{id}/off-page/overview` — drives the shell: access (`subscriptionEligible`, `canRead`, `canEdit`, `reasonCode`), `configurationStatus`, `setupProgress`, capability and data states (`not_available`).
- `GET|PUT /v1/websites/{id}/off-page/settings` — PUT is owner/admin only. Country (<=100) and language (BCP-47 style code, e.g. `en`, `en-IN`) are optional; description <= 2000. Empty optional text is sent as `null`.
- `GET /v1/websites/{id}/off-page/activity?page&pageSize` — events `settings_created | settings_updated | module_enabled | module_disabled`; the API returns the actor id and changed field NAMES only, so the UI builds the description and shows "You" / "Team member".
- `GET /v1/off-page/websites?search&page&pageSize` — server-side search and paging. It has no country/language, so the visible rows' settings are read separately.
- Save returns 402 when the plan excludes the module and 422 for validation errors (shown in the form-level alert).

## Not done / follow-ups
- Global header items from the prototype (AI Assistant, help, header website selector) are not added; the shared shell is unchanged.
- No ETag/If-Match (the backend does not define it) and no audit search/date filters (the API has none).
- No country/language reference-data API: the option lists are static in `lib.ts`.
- Browser Back is not guarded by `useUnsavedGuard` (known limitation of the hook).
