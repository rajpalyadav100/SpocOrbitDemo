# DG-ON-010 / FE-ON-010 — Keyword Mapping & Cannibalization (frontend notes)

## Status
Implemented against an **assumed** BE-ON-010 contract. `../SpocOrbit.Platform` has no keyword or cannibalization entity or API (`DG-ON-001-BE-NOTES.md`: "DEFER"). Nothing was run against a real backend. Tests, typecheck, lint and build were **not executed** when this was written.

## Routes
- `/on-page-seo/keyword-mapping?websiteId&auditId&tab=overview|mapping|cannibalization|history` — `KeywordMappingPage` (one page, four ARIA tabs).
- `/on-page-seo/keyword-mapping/candidates/:candidateId?websiteId&auditId&from` — `KeywordMappingCandidateDetailPage`.
- Add/Edit/View mapping is a dialog (`MappingFormDialog`), not a route. A "Keyword Mapping" tab was added to `OnPageHeader`; the sidebar is unchanged (`navLinks.test.ts` asserts its order).

## Assumed contract (change only `types/keywordMapping.ts` and `api/keywordMappingApi.ts`)
Base `/v1/websites/{w}/audits/{a}/keyword-mapping`, paging param `pageNumber`:
`GET summary` · `GET/POST mappings` · `GET/PUT/DELETE mappings/{id}` · `GET keywords/search?q` · `GET candidates` · `GET candidates/{id}` · `GET candidates/{id}/evidence` · `PATCH candidates/{id}/status {status}` · `GET history` (sent `sortBy=changedAt&sortDirection=desc`) · `GET export?scope=mappings|candidates`.

## Decisions to confirm with BE-ON-010
- Status mapping: **Mark as Reviewed → `InReview`**, **Ignore This Run → `Dismissed`**. Candidate statuses: Open, InReview, Accepted, Dismissed, Resolved.
- Mappings are audit-scoped; a page with no mapping is returned by the list with `id: null`, `status: NotMapped`.
- Remove = `DELETE` (archive semantics are the backend's). Remove and Edit are offered to Owner/Admin/Member (`canChangeStatus`); the backend must still enforce and return 403.
- Field errors are read from `errors: { field: [messages] }` (keys `pageUrl`, `primaryKeyword`, `secondaryKeywords`, `intent`, `notes`). Other errors (409 duplicate, 403, 5xx) go to the form-level alert.
- Competing pages "belong to the selected website" is the backend's guarantee; the UI does not re-check it. The Add form checks the page URL host against the website URL.
- Content-comparison highlighting is not implemented: the assumed contract carries no match-evidence field to highlight.

## Not built (not supported or not exposed)
- **Import CSV**: rendered disabled with an explanation (no endpoint).
- **Analyze candidates**: not exposed, so no Run Analysis button.
- **Create Fix Task**: link into the existing Fix Center only (no task-creation API), as in FE-ON-009.
- **Reopen** a dismissed candidate: not in the story.
- No export on the Overview toolbar; Export CSV is on the Keyword Mapping and Cannibalization tables.

## Reuse and new pieces
Reused: `useSelectedWebsite`, `WebsiteSelector`, `AuditSelector`, `useRequest`/`useDebouncedValue` (cancellation), `MdTable` (+ `Chip`, `Clip`, `UrlCell`), `ActionMenu`, `Distribution` donut, `InsightList`, `Facts`, `Dialog`, `saveBlob`, `fixCenterPath`. New: `KeywordSelector` (the repo had no keyword typeahead), intent bars (CSS), mapping form, candidate detail panels.

## Known limits
- The mapping-status donut uses the shared `Distribution` colours (Not Mapped is red, the design shows grey).
- Date and changed-by filters on History use small inputs held in the URL (`from`, `to`, `by`).
