# GAP-01 — Fix frontend type errors

## Scope
The story listed 15 errors; `npm run typecheck` reported 28 on 2026-11-26. Agreed scope: the story's list plus 7 more On-Page tests with the identical TS2353 cause. The remaining 7 unrelated errors are recorded below and left for follow-up tickets.

Type-only change: no UI, API, route, style or behaviour changes.

## Changes
- `src/types/index.ts`: explicit `export type { ExtractionStatus } from './pageFacts'` resolves TS2308 (the barrel star-exported two unrelated `ExtractionStatus` unions from `./pageFacts` and `./backlinks`). No code imports it via the barrel.
- 18 On-Page tests: `preloadedState: {…} as never` collapsed `configureStore`'s inferred state, so the reducer map was rejected (TS2353). The cast now covers only the partial `user` stub; `status` uses `'authenticated' as const` (same as `AppShell.test.tsx`).
  - Story list: TechnicalSeoPage, SitemapsPage, SitemapDetailPage, SitemapIssueDetailPage, StructuredDataPage, StructuredDataIssueDetailPage, PerformancePage, RecommendationsPage, performance/fixplan/{FixPlanDetailPage, ImplementationGuidePage, PerformanceComparisonPage}.
  - Same cause: ContentQualityPage, IssueLifecycleDetailPage, KeywordMappingCandidateDetailPage, KeywordMappingPage, LinksImagesIssueDetailPage, LinksImagesPage, MetadataHeadingPage.
- `src/features/seo/SeoIssuesPage.test.tsx`: optional chaining on the last mock call's argument; `updateSeoFindingStatus` now resolves a typed `SeoFinding` fixture (with `evidence: null`) instead of a `Problem`.

## Remaining typecheck errors (out of scope, not fixed)
- `src/features/auth/LoginPage.test.tsx:4`: `InitialEntry` not exported by `react-router-dom`.
- `src/features/billing/BillingPage.tsx:159`: `string` not assignable to `'success' | 'cancelled'`.
- `src/features/fixes/components/ReviewMark.tsx:176`: `initialFocusRef` is not a `Dialog` prop.
- `src/features/offpage/campaigns/DashboardPage.tsx:72`: unused `canEdit`.
- `src/features/offpage/growthmanager/AgentsPage.tsx:5`: unused `GmAgent`.
- `src/features/onpage/ContentQualityIssueDetailPage.test.tsx:34`: `CqIssue` passed where `CqStatusResult` is expected.
- `src/features/onpage/LinksImagesPage.tsx:21`: `LiTabKey` not exported from `./linksImages/lib`.

## Follow-up
CI runs lint + build only; consider adding `npm run typecheck` once the remaining errors are fixed.

## Verification
- `npm run typecheck`: only the 7 errors above should remain.
- `npm test`: edited suites unchanged in behaviour.
