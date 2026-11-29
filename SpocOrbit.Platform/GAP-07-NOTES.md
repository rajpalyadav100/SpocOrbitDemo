# GAP-07: CSV export for Structured Data (BE)

## Change
`GET /api/v1/websites/{websiteId}/audits/{auditId}/structured-data/export` (`StructuredDataController.Export`, rate limit `expensive`):
- The query is `ExportStructuredDataRequest`, sent through `ExportStructuredDataHandler` to `IStructuredDataService.PrepareExportAsync`. The response is `CsvStreamResult`.
- The export uses the same filters as the lists.
  - `scope=issues` (default): `search`, `ruleCode`, `schemaType`, `severity`, `status`, `pageUrl`, `sortBy`, `sortDirection`.
  - `scope=entities`: `search`, `schemaType`, `format`, `parsingStatus`, `validationStatus`, `sortBy`, `sortDirection`.
- **issues:** the full result of `BuildIssuesAsync` + `FilterAndSort` (the same rows and order as the list). Returns 409 when the audit has no completed analysis.
  - File: `structured-data-issues-<completedAt yyyyMMdd>.csv`.
- **entities:** streams `IStructuredDataRepository.ListEntitiesAsync` in offset batches of 500. The SQL keeps the list's `ORDER BY key, sd.id`, so batches never overlap. There is no 409.
  - File: `structured-data-entities-<today yyyyMMdd>.csv`.
- An empty result gives a header-only CSV. Cells that start with `= + - @` are prefixed with `'` (formula-injection guard).

## Contracts
- The route is additive, and existing routes and envelopes are unchanged. There is one new method on `IStructuredDataService`.
- New `StructuredDataExportDto` and `StructuredDataExportScopes`.
- No migration, no repository change, no entitlement metering (same as GAP-05/06).
- A validation failure returns a 422 envelope, a missing or other-tenant audit returns 404, and an issues export without an analysis returns 409. These errors are thrown before streaming starts.

## Known limits
- Entity batches reuse the list query, so they also read the large JSON columns and run a `COUNT(*)` for each batch. If this is slow on big audits, add a lean keyset export query.
- A re-run during an entities export can shift offset batches (same as GAP-06).

## Tests
- `Tests/Application/StructuredDataServiceTests.cs`: issues export (409 before analysis, filter honoured, header-only), entities export across two batches with formula escaping, and unknown scope / other organization.
- `Tests/Application/ExportStructuredDataRequestValidatorTests.cs`: the allowed scopes and the filter rules for each scope.
- `TestSupport/StructuredDataFakes.cs`: `ListEntitiesAsync` now serves the seeded `EntityRows` by offset and take.
