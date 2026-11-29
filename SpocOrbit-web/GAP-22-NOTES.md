# GAP-22: Fix the 4 failing Phase 1 frontend tests (FE)

Each failure was traced to its cause. In all four cases the test was wrong and the code was right, so only tests changed. No test was skipped.

## Verdicts
- **`features/onpage/ContentQualityIssueDetailPage.test.tsx`** ("offers only the status change…"): out of date (written before GAP-18).
  - GAP-18 enabled Mark as Fixed (unverified), and the Quick Actions note now reads "Each change applies to CONTENT-002 for this website, including future audits".
  - The test now expects Mark as Fixed to be enabled and matches the new note. Its title was renamed to match.
- **`features/onpage/LinksImagesIssueDetailPage.test.tsx`** ("ignores the rule and reloads the detail…"): out of date (written before GAP-10 and GAP-18).
  - For an Open issue, the scope note now reads "Ignore This Run applies to this audit only. The other changes apply to LINK-001 for this website, including future audits…".
  - Only the text match changed.
- **`features/onpage/reports/exports.test.tsx`** ("ExportDialog shows the server problem…"): test bug.
  - `beforeEach(() => vi.mocked(fn).mockReset())` returns the mock, and Vitest runs a function returned from `beforeEach` as teardown.
  - The teardown called the rejecting mock, and that failed the test. `ExportDialog` handled the 409 correctly.
  - The hook now has a block body.
- **`features/problems/ProblemDashboardPage.test.tsx`** ("applies a card filter to the next request"): test bug.
  - jsdom computes the card button's name as "Resolved 4 , apply filter", with a space before the visually-hidden text, so the anchored regex never matched.
  - The regex now allows that whitespace. It still targets the summary card, not the "Resolved" filter chip (GAP-02).

## Noted, not fixed (out of scope)
- About 10 other tests use the same expression-bodied `beforeEach(() => vi.mocked(x).mockReset())`. Examples: `onpage/reports/ShareDialog.test.tsx`, `problems/ProblemDetailPage.test.tsx`, `auth/ChangePasswordPage.test.tsx`.
  - They pass today, but each will fail the same way if a test makes its mock reject.
  - Suggested follow-up: change them to block bodies or add a lint rule.
- **Fixed scope disagrees between documents.**
  - Decision D3 (`PHASE1-ONPAGE-GAP-TASKS.md`) and the comment above `QuickActions` in `linksImages/IssueDetailPanels.tsx` describe Mark as Fixed as per audit.
  - GAP-18 and the UI copy say it applies to the whole website.
  - The tests follow the current UI. Product owner to confirm.
