// DG-FIX-002 FE: user-facing copy (no i18n layer in the repo). Server texts (`message`, `reason`) are shown verbatim and never rewritten.
// Wording never says "compliant" or "fully accessible".

export const VERIFY_COPY = {
  button: 'Verify fix',
  again: 'Verify again',
  tryAgain: 'Try again',
  hint: "Deploy your change first. We'll re-check this page for this problem.",
  alreadyRunning: 'A verification is already running for this problem.',
  steps: {
    Queued: 'Queued',
    FetchingPage: 'Loading page',
    RunningRule: 'Checking the problem',
    Comparing: 'Comparing results',
    Completed: 'Done',
  },
  slow: 'This is taking longer than usual. You can leave this page — the check keeps running.',
  lost: 'We lost track of this check. It may still be running.',
  checkAgain: 'Check again',
  result: {
    Passed: 'Verification passed',
    Failed: 'Problem still found',
    Inconclusive: "We couldn't verify this",
  },
  statusUnchanged: "The problem's status hasn't changed.",
  reopened: 'Reopened: the problem was found again',
  required: 'Verify the fix to mark this problem resolved.',
  verifiedFixed: 'Verified fixed',
  upgrade: 'Upgrade your plan to verify fixes.',
  upgradeLink: 'Upgrade',
  notFound: 'This problem was not found.',
  history: 'Verification history',
  historyEmpty: 'No verification attempts yet.',
  beforeAfterCaption: 'Before and after verification',
  notChecked: 'Not checked',
  changed: 'changed',
  cacheAdvice: 'The page may be served from a cache or CDN. Purge it, then verify again.',
  genericError: 'Could not start the verification.',
} as const;

export const rateLimited = (time: string) => `You can verify again in ${time}.`;
export const checkingPage = (path: string, rule: string) => `Checking ${path} for '${rule}'…`;
export const elapsedText = (seconds: number) => `${seconds} s`;
