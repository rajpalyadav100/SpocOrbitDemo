# PLAN-FREE-001: Free plan without paid third-party services (backend)

## Decision (product, 2026-11-22)
The Free plan includes no feature backed by a paid third-party service: AI, Google PageSpeed, and notification/report email. Account emails (verification, password reset, invitations, billing) and sign-in stay available. The backend enforces this; the web app only shows a locked state.

## Changes
- `V088__free_plan_paid_services.sql` (seed data only, forward-only, idempotent):
  - `onpage_performance_pages` is disabled for Free. It was 20 a month.
  - `onpage_ai_credits` is disabled for Free again (V041 already did this).
  - A new plan switch, `email_notifications`, is added: Free 0, paid plans 1, not metered.
- `FeatureCodes.EmailNotifications`.
- **AI:** `SeoService.GenerateCopySuggestionAsync` (AI copy assistant) had no plan check. It now returns 402 (`onpage_ai_credits`) before any page fetch or AI call. Every other AI path already used `onpage_ai_credits`.
- **Email:** checks on `email_notifications`, each before a delivery is reserved or sent:
  - `AuditNotificationService`: job finished, scheduled run and crawl report are skipped. Pending retries are marked failed ("not included in the organization's plan").
  - `ReportingService`: the weekly report is still saved and readable in the app, but not emailed. Critical alerts are skipped.
  - `OnPageReportNotifier`: report and export "ready" emails are skipped. `ShareAsync` returns 402.
  - `BacklinkAlertNotifier`: alert emails are skipped, and the alert stays in the app.
- **PageSpeed:** no code change. Manual audits, re-audits and the post-crawl Page Performance module already call `EnsureWithinLimitAsync(onpage_performance_pages)`, which returns 402 or a skip once the feature is disabled. The settings registry already reports Page Performance as `entitled = false`.
- Existing history (measurements, AI suggestions, delivered emails, reports) is kept and stays readable.

## Already off for Free (unchanged)
`offpage_seo` (all Off-Page AI and providers), `onpage_cms_integration`, `accessibility_scan`.

## Tests
- New:
  - `SeoCopySuggestionPlanTests`
  - `CrawlReportNotificationTests.NotifyCrawlReport_PlanWithoutNotificationEmails_*`
  - `OnPageReportNotifierTests.Share_OnAPlanWithoutNotificationEmails_*`
  - `ReportingServiceTests.ProcessComparisonAsync_PlanWithoutNotificationEmails_*`
- Constructors gained `IEntitlementService` (DI only); the test factories were updated.
- Full suite: 1,396 passed, 23 failed. All 23 failures were already there and are unrelated (stale migration-list tests, URL normalisation, crawl execution and others).

## Open items
- **Ticket id:** "PLAN-FREE-001" is a placeholder. Rename it to the real ticket.
- **In-app notifications:** these are still not delivered anywhere (existing gap), so Free users currently get no crawl/audit notifications outside the app pages.
- **Email copy:** product should confirm the wording shown to Free users.
