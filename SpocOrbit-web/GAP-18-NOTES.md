# GAP-18: One issue status workflow (FE)

The story was filed as "GAP-07". That ID already belongs to the Structured Data CSV export, so this work uses GAP-18. The backend changes are described in `SpocOrbit.Platform/GAP-18-NOTES.md`.

## Change
- **Shared contract:** `src/types/issueStatus.ts` defines `IssueStatus = 'Open' | 'InReview' | 'Accepted' | 'Ignored' | 'Fixed'`. It is copied by hand from the backend `IssueStatuses`. These types now use it:
  - `seo.ts` `FindingStatus`: adds Resolved.
  - `contentQuality.ts` `CqIssueStatus` and `CqStatusUpdate`.
  - `linksImages.ts` and `structuredData.ts` issue and update statuses: add Resolved and the GAP-10 `IgnoredThisRun`.
  - `auditMonitoring.ts` `AmReviewStatus`: adds the old `None` for old history events.
- **Shared helpers:** `src/features/onpage/issueStatus.ts` holds the labels (`issueStatusLabel`), the action labels and `nextIssueStatuses`. Every tab and Issue Lifecycle offer the same changes:
  - Open → In Review, Accept, Mark as Fixed, Ignore.
  - In Review → Accept, Mark as Fixed, Ignore, Reopen.
  - Accepted → Mark as Fixed, Ignore, Reopen.
  - Fixed and Ignored → Reopen.
- **Per tab:**
  - **Links & Images and Structured Data** (shared `statusActions`): the unified changes, plus Ignore This Run before Ignore Rule. Messages and scope notes now say Fixed applies to the whole website.
  - **Content Quality:** Quick Actions shows the unified changes. Mark as Fixed is now enabled (unverified).
  - **Issue Lifecycle:** the status select lists the unified set, and `None` shows as Open.
  - **SEO:** unchanged screens. The types accept the wider set.
- Status filters in Content Quality, Links & Images and Structured Data include In Review and Accepted. Content Quality also gets Fixed.

## Known limits
- The SEO findings list and reports read the finding's three-state status, so In Review, Accepted and Fixed show there as Open.

## Tests
- `linksImages/lib.test.ts`: the new action sets.
- `IssueLifecycleDetailPage.test.tsx`: the status options.
- `LinksImagesIssueDetailPage.test.tsx`: the Fixed message (now website-wide).
