# GAP-23 — Enable "Create Fix Task" for Content Quality and Metadata (FE)

## What changed
- Content Quality and Metadata issue detail pages show **Create Fix Task** as a link to the existing Fix Center rule page, using the same pattern as Links & Images (DG-ON-007):
  `/fix-center/rules/:ruleCode?websiteId&auditId&issueId&source=content-quality|metadata-headings`.
- `FixGroupPage` already reads `?websiteId`, so the rule's guidance (GAP-04) opens with the same website selected. No Fix Center change.
- Helpers: `fixTaskPath` in `features/onpage/contentQuality/lib.ts` and `features/onpage/metadata/lib.ts`. Each feature has its own `source`, as in sitemap, structuredData and keywordMapping. Both helpers use `fixGroupPath` and `isRuleCode`, and the link is hidden when the code is not one Fix Center accepts.
- The removed reasons are out of date: GAP-02 lets `isRuleCode` accept hyphens, and GAP-04 adds guidance for every CONTENT, META and HEAD code.

## Permissions
- The link shows only when `canChangeStatus(roles)` is true (Owner, Admin or Member; the helper comes from `linksImages/lib.ts`). For other roles it is hidden, not disabled.
- Not changed: the Content Quality status buttons are still shown to every role (the backend answers 403). Gating them is outside this story.

## Still disabled
- Metadata Mark as Fixed and Ignore (This Run) have no backend workflow (GAP-24, decision D7). The note now reads "Status changes are not available for metadata and heading findings yet."

## Tests
- `ContentQualityIssueDetailPage.test.tsx` and `MetadataIssueDetailPage.test.tsx`: each test renders the page inside a minimal `auth` store. A new test per page checks the href and that the link is absent without a write role. The old assertions that expected "Create Fix Task disabled" were updated.
