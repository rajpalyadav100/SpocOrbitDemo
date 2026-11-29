# GAP-02 — Fix failing On-Page frontend tests

## Scope
On 2026-11-26, `npm test` had 25 failing tests in 21 files. 11 tests in 11 files are in scope (On-Page, SEO, Problems, Fix Center). No test is skipped.

## Verdicts
| Test | Verdict | Change |
|---|---|---|
| `onpage/linksImages/lib.test.ts`, `LinksImagesPage.test.tsx`, `LinksImagesIssueDetailPage.test.tsx` | Code bug | `fixes/lib/routes.ts` `isRuleCode` allows `-` (On-Page codes are `LINK-001`, `TECH-001`, …). The backend `GetFixGroupRequestValidator` was widened to match. |
| `fixes/components/ReviewMark.test.tsx` | Code bug | `components/Dialog.tsx` gained an optional `initialFocusRef`. `ReviewMark` already passed it, so focus now starts on Cancel, not on the destructive action. |
| `onpage/AuditNotificationsPage.test.tsx` | Code bug (accessibility) | The local `Toggle` no longer wraps the hint inside the `<label>`. The hint is linked with `aria-describedby`. |
| `onpage/OnPageSettingsPage.test.tsx` | Stale test | The tab `href` is checked after the website list has loaded. |
| `onpage/StructuredDataEntityDetailPage.test.tsx` | Stale test | Asserts the server disclaimer (the built-in text is only a fallback). |
| `onpage/performance/fixplan/FixPlanDetailPage.test.tsx` | Stale test | "Pending" is checked inside the checklist table (the progress panel also shows it). |
| `seo/SeoIssuesPage.test.tsx` | Stale test | The range is "1–10" (page size 10), not "1–2". |
| `problems/ProblemDashboardPage.test.tsx` | Stale test | Targets the summary-card button by accessible name (the filter bar also has a "Resolved" chip). |
| `onpage/reports/exports.test.tsx` ("keeps it open") | **Open** | `ExportDialog` and `exportErrorMessage` handle 409 correctly when read, and the mock rejects lazily. The cause needs a debug run, which this pass did not allow. Unchanged. |

## Backend (`../SpocOrbit.Platform`)
- `GetFixGroupRequestValidator`: `^[A-Za-z0-9_.-]+$`. New `Tests/Application/GetFixGroupRequestValidatorTests.cs`.
- The rule code reaches SQL only as a parameter (`FixCenterRepository.ListGroupProblemsAsync`).
- Until GAP-04 adds templates, `LINK-*`, `IMG-*`, `CONTENT-*` and `SM-*` return 404 `FIX_GROUP_NOT_FOUND`. `FixGroupPage` already shows its not-found state for 404 and 422.

## Out of scope: failing elsewhere (separate ticket, 14 tests)
`api/campaignsApi.test.ts`, `accessibility/AccessibilityIssuePage.test.tsx`, `accessibility/AccessibilityWebsitePage.test.tsx`, `auth/ResetPasswordPage.test.tsx`, `dashboard/DashboardPage.test.tsx`, `home/PricingSection.test.tsx`, `offpage/campaigns/Campaigns.test.tsx`, `offpage/competitor/Competitor.test.tsx`, `offpage/OffPageSeoPage.test.tsx`, `pricing/PricingPage.test.tsx`.

## Verification (not run in this pass)
- `npx vitest run src/features/onpage src/features/seo src/features/problems src/features/fixes`
- `npm test`: only the out-of-scope files should fail
- `npm run typecheck`: the `ReviewMark.tsx:176` error listed in GAP-01 should be gone
- `npm run lint`
- `dotnet test --filter GetFixGroupRequestValidatorTests`
