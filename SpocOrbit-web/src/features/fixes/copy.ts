// FE-FIX-001: user-facing copy for the Fix Center (no i18n layer in the repo; same approach as problems/copy.ts).
// Wording rule: nothing here may suggest the platform changes the customer's site. A test scans this file.
export const FIX_COPY = {
  nav: 'Fix Center',
  howToFix: 'How to fix',
  presentation: {
    ReadyToUse: 'Suggested fix · High confidence',
    ReviewBeforeUse: 'Suggested fix · Check before using',
    ManualReviewRequired: 'Example only · Manual review required',
  },
  copyCode: 'Copy code',
  copyExample: 'Copy example',
  copied: 'Copied.',
  copiedButton: 'Copied',
  copyFallback: 'Press Ctrl+C (⌘C) to copy.',
  reviewAlways: 'Review the change in your codebase before deploying.',
  reviewRequiredTitle: 'Manual review required',
  reviewRecommendedTitle: 'Check before using',
  showExample: 'Show example code (needs review)',
  before: 'Before (your page)',
  after: 'After (suggested)',
  addThis: 'Add this',
  truncated: 'Shortened — your file has more.',
  guidanceOnly: "This fix needs changes that we can't show as code.",
  markButton: 'Mark for review',
  editReview: 'Edit review',
  clearReview: 'Clear review',
  clearConfirm: 'Clear the review mark? The note stays in the activity history.',
  conflict: "Someone else changed this review. We've loaded the latest version.",
  clearForbidden: 'Only the person who marked it, the assignee or an admin can clear this.',
  assigneeNotMember: 'Choose a member of this workspace.',
  preparing: 'Preparing suggested fix…',
  noTemplate: "We don't have a suggested fix for this kind of problem yet.",
  notFound: "This problem doesn't exist in this workspace.",
  notCurrent: "This problem isn't in the latest scan.",
  emptyGroups: 'No problems need fixing in the latest scans.',
  emptyFilters: 'No fixes match these filters.',
  emptyReview: 'Nothing is marked for review.',
  typicalHelp: 'Confidence for this kind of fix. Each problem shows its own confidence.',
  tip: 'Most sites render these from one template or component — fixing it there fixes every page.',
} as const;

export const copiedWithPlaceholders = (n: number): string => `Copied. Replace ${n} placeholder${n === 1 ? '' : 's'} before using.`;
export const otherElements = (n: number): string => `Apply the same change to ${n} other element${n === 1 ? '' : 's'}:`;
