# PLAN-FREE-001: Free plan without paid third-party services (web)

Backend: `../SpocOrbit.Platform/PLAN-FREE-001-NOTES.md` (V088 and the 402 checks). The UI does not enforce anything; it replaces actions that would fail with a locked state.

## Shared pieces
- **`features/billing/usePlanFeature.ts`:**
  - `PAID_FEATURE` (ai, performance, email feature codes) and `planFeatureEnabled`.
  - `usePlanFeature(code)` loads the current plan once (new `billing.currentStatus`).
  - `locked` is true only when the plan is loaded and the feature is off. If the plan request fails, or there is no store or billing slice, nothing is hidden.
- **`components/PaidFeatureNotice.tsx`:** the "X is available on paid plans" notice with an Upgrade plan link to `/billing` (`compact` variant). Styles are under `.so-paid-notice`, `layout.scss`.
- **`billingLib`:** label for `email_notifications`.

## Locked on the Free plan
Past results stay visible in every case; only new usage is locked.

| Area | What changes |
|---|---|
| Page Performance (Google PageSpeed) | Run Performance Audit is hidden, with a page notice. Fix plan Re-run Audit is replaced by a notice. |
| Performance AI guidance | "Generate with AI" is hidden in the recommendation dialog. |
| Recommendations AI | AI Assistant tab (notice replaces the form), AI tab in the recommendation form, and Generate/Regenerate/Explain in the AI suggestion panel. A saved suggestion can still be edited and copied. |
| SEO AI copy suggestions | `SeoPage` (page notice, per-finding button hidden) and `SeoAiSuggestion`. |
| Email | Audit notification email toggles (disabled, with notice), the Notification settings weekly report and critical alert toggles, the Share report dialog (notice instead of the form), and the Settings → Notifications crawl-report email subsection. |

Off-Page SEO, CMS and Accessibility already show their own plan states from the backend. The Page Performance auto-run module is already shown as "Not included in your plan." in On-Page Settings.

## Tests
- New and changed:
  - `usePlanFeature.test.tsx`
  - Free-plan cases in `PerformancePage.test.tsx` and `ShareDialog.test.tsx`
  - a fixtures module, `billing/planFixtures.ts`
- **Full suite:** 613 passed, 22 failed. The failing tests use stores without the billing slice (so this code does nothing in them) or are in untouched features.
- **Typecheck:** errors remain only in files not changed here, plus the repo-wide `preloadedState as never` reducer-typing error that `PerformancePage.test.tsx` shares with about ten other page tests.
