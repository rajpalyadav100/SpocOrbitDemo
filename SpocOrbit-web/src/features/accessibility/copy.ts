// DG-A11Y-001: user-facing copy for the accessibility screens. Legal-safe wording only — these are
// automated results, never a certification. The repo has no i18n layer, so strings live here.
// The fallback disclaimer is the single string allowed to contain "compliance"/"certification"
// (negated); the copy test allowlists it.
export const A11Y_COPY = {
  disclaimerFallback:
    'Automated testing finds only some accessibility issues. These results are not a legal compliance certification or a WCAG conformance claim. Manual testing by a person is needed to confirm accessibility.',
  automated: 'Automated issues found',
  needsReview: 'Needs manual review',
  needsReviewHelp: "axe couldn't decide automatically. A person needs to check these.",
  pagesChecked: 'Pages checked',
  zero:
    "Automated checks didn't find issues on the scanned pages. This doesn't mean the site is fully accessible — manual testing is still needed.",
  noScan: 'No accessibility results yet. Results appear after the next crawl.',
  emptyFilters: 'No issues match these filters.',
  notEntitled: 'Accessibility checks are not included in your current plan.',
  detailNeedsReview:
    "axe couldn't confirm this automatically. Check these elements by hand: it may or may not be a real barrier.",
  howToFix: 'How to fix this',
  bestPractice: 'Best practice — not a WCAG requirement',
  notFound: "This website or issue doesn't exist in this workspace.",
} as const;

export const a11yCheckedWith = (version: string) => `Checked with axe-core ${version}`;
export const a11yPagesFailed = (n: number) => `${n} page${n === 1 ? '' : 's'} couldn't be checked`;
export const a11yElementsCount = (n: number) => `${n} affected element${n === 1 ? '' : 's'}`;
export const a11yTruncated = (shown: number, total: number) =>
  `Showing ${shown} of ${total} affected elements. Fix these and the next scan will show the rest.`;
