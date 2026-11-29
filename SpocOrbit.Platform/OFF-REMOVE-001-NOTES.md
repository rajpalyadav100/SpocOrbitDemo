# OFF-REMOVE-001 — Remove Off-Page SEO (backend)

Off-Page SEO is removed so it can be rebuilt step by step after On-Page SEO is complete. On-Page SEO and every other module are unchanged.

## Removed
- All Off-Page code: 22 `OffPage*` controllers, ~250 commands/queries, ~50 services, `Ports/In` + `Ports/Out` interfaces, 14 Dapper repositories,
  `Models/OffPage`, `Domain/OffPage`, `Application/{Agents,Campaigns,Content,OffPage,Opportunities,Outreach,Roi,Strategy}`, Off-Page `Configuration/*Options`,
  12 workers (discovery, backlinks, backlink alerts, quality scoring, strategy, agent tasks, opportunities, competitors) and their tests/fakes.
- DI registrations (`Infrastructure/BuilderExtensions.cs`), worker registrations (`WebApi/Startup.cs`), 36 entries in `IServiceContainer`/`ServiceContainer`.
- `FeatureCodes.OffPageSeo`; AI routes `Content`, `Strategy`, `Competitor`, `Agent` in `appsettings*.json` (only On-Page routes remain).
- Dashboard: the campaign-performance endpoint (`GET /api/v1/dashboard/campaign-performance`), the `discoverBacklinks`/`createCampaign` capabilities,
  and the Off-Page sources (`off_page_campaign_activities`, `off_page_audit_events`) of the recent-activity feed.

## Database — `V103__remove_offpage_seo.sql`
Forward-only, idempotent, runs in the migrator's transaction (same approach as V023). It drops every `dbo.off_page_*` table (triggers go with them),
`SEO_DataProviders` and `SEO_ProviderConnections` (DG-OFF-002, unused), and deletes the `offpage_seo` plan feature rows.
V052–V080 stay as history (recorded in `schema_migrations` by name). **Back up the database before the API starts with `RunMigrationsOnStartup=true`.**

## Kept on purpose
- `UrlPatternSet` moved to `Application/Crawling/UrlPatternSet.cs` (the On-Page crawler's include/exclude patterns used it); `MaxPatternLength` moved with it.
- `seo_ai_usage_logs` (On-Page recommendations), `CrawlDiscoverySource` (On-Page crawl), `ReportDeliveryType.BacklinkAlert = 14`
  (persisted by name; old `report_deliveries` rows must still read back).
- `DG-OFF-*-NOTES.md` files, as design history for the rebuild.

## Verification
`dotnet build`: 0 errors. `dotnet test`: 1192 passed, 0 failed, 29 skipped (live SQL). The pre-existing `ControllerAuthorizationTests` failure was fixed
by adding the intentionally anonymous `SystemController.Status` (FE-MNT-001, maintenance status before sign-in) to the reviewed allowlist.

## Restore
Full pre-removal copy: `D:\DevGrowth Platform Foundation\SpocOrbit-backup-before-offpage-removal-2026-11-29.tar.gz` (code only; the database needs its own backup).
