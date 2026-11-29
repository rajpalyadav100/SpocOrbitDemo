// DG-PROB-001 FE: user-facing copy for the Problems screens (no i18n layer in the repo).
export const PROBLEM_COPY = {
  title: 'Problems',
  currentCard: 'Current problems',
  changedCard: 'What changed',
  changedCaption: 'Since the previous scan of each website',
  noWebsites: 'Add your first website to start finding problems.',
  firstScan: 'Your first scan is in progress. Problems appear here when it finishes.',
  none: 'No current problems found by the latest scans.',
  emptyFilters: 'No problems match these filters.',
  capped: '10,000+ problems — narrow the filters to see more.',
  busy: 'This view is taking too long. Try narrowing the filters.',
  newResults: 'New scan results are available.',
  staleFilters: 'Some filters were no longer valid and were removed.',
  offsetTooLarge: 'Only the first 10,000 problems can be paged through. Narrow the filters to see more.',
  searchHint: 'Type at least 2 characters',
  notCurrent: "This problem isn't in the latest scan.",
  notRechecked: 'The page was not checked in the latest scan, so this result may be out of date.',
  wholeSite: 'Applies to the whole website',
  evidenceUnknown: "Evidence for this kind of problem can't be shown yet.",
  notFound: "This problem doesn't exist in this workspace.",
} as const;

export const emptySearch = (q: string) => `No problems match '${q}'. Try a page path or problem name.`;
export const acrossWebsites = (n: number) => `across ${n} website${n === 1 ? '' : 's'}`;
