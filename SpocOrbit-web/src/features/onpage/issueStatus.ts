import type { IssueStatus, OnPageStatusUpdate } from '../../types/issueStatus';

// GAP-18: shared labels and status changes for the unified issue status, used by every tab and by Issue Lifecycle so they offer and show the same thing.

/** Display labels. `None` is the pre-GAP-18 name of Open; Fixed is a user's claim, not a verified result. */
const LABEL: Readonly<Record<string, string>> = {
  Open: 'Open',
  None: 'Open',
  InReview: 'In Review',
  Accepted: 'Accepted',
  Ignored: 'Ignored',
  Fixed: 'Fixed (unverified)',
  Resolved: 'Resolved',
  IgnoredThisRun: 'Ignored this run',
};
export const issueStatusLabel = (status: string): string => LABEL[status] ?? status;

/** Button and menu labels of each status change. */
export const ISSUE_STATUS_ACTION_LABEL: Readonly<Record<IssueStatus, string>> = {
  Open: 'Reopen',
  InReview: 'Mark In Review',
  Accepted: 'Accept',
  Ignored: 'Ignore',
  Fixed: 'Mark as Fixed',
};

/**
 * The status changes offered from a status. Ignored and Fixed can only be reopened (the backend also refuses Fixed on an ignored issue);
 * Resolved and unknown values offer nothing.
 */
export function nextIssueStatuses(status: string): IssueStatus[] {
  switch (status) {
    case 'Open':
    case 'None':
      return ['InReview', 'Accepted', 'Fixed', 'Ignored'];
    case 'InReview':
      return ['Accepted', 'Fixed', 'Ignored', 'Open'];
    case 'Accepted':
      return ['Fixed', 'Ignored', 'Open'];
    case 'Fixed':
    case 'Ignored':
      return ['Open'];
    default:
      return [];
  }
}

/** GAP-10: a status change an On-Page issue tab can send: a unified status (whole website) or IgnoredThisRun (this audit only). */
export type IssueStatusChange = OnPageStatusUpdate['status'];

/**
 * GAP-18 / GAP-34: the status changes an On-Page issue tab offers (all six tabs). They are the unified ones from `nextIssueStatuses`, plus GAP-10's
 * Ignore This Run before the website-wide Ignore Rule. A per-audit IgnoredThisRun can only be reopened. A Resolved rule has nothing affected in this
 * audit, so nothing to change. `nextIssueStatuses` itself is left without the overlay: it has no audit context.
 */
export const statusActions = (issue: { status: string }): IssueStatusChange[] => {
  if (issue.status === 'IgnoredThisRun') return ['Open'];
  return nextIssueStatuses(issue.status).flatMap((s): IssueStatusChange[] => (s === 'Ignored' ? ['IgnoredThisRun', 'Ignored'] : [s]));
};

/** Button and menu labels of each tab status change. Ignored applies to the rule for the whole website, so it reads Ignore Rule. */
export const ACTION_LABEL: Readonly<Record<IssueStatusChange, string>> = { ...ISSUE_STATUS_ACTION_LABEL, IgnoredThisRun: 'Ignore This Run', Ignored: 'Ignore Rule' };
