// GAP-18: one issue status workflow. Hand-copied from SpocOrbit.Platform: Models/AuditHistory/IssueStatusModels.cs (IssueStatuses).
// Every status endpoint (SEO, Content Quality, Links & Images, Structured Data, Issue Lifecycle) takes and returns these values, and the
// status is stored once (Issue Lifecycle) so a change in any tab shows everywhere. Change this together with the backend.

/** The statuses a member may set. `Resolved` is not one of them: it only follows a passed verification. */
export type IssueStatus = 'Open' | 'InReview' | 'Accepted' | 'Ignored' | 'Fixed';

export const ISSUE_STATUS_VALUES: ReadonlyArray<IssueStatus> = ['Open', 'InReview', 'Accepted', 'Ignored', 'Fixed'];

// GAP-24: Metadata, Technical SEO and Sitemaps take the unified statuses plus the GAP-10 per-audit IgnoredThisRun, and return OnPageIssueStatusUpdateDto.

/** A status a Metadata, Technical SEO or Sitemaps tab can show: the unified status, this audit's overlay, or Resolved when nothing is affected. */
export type OnPageTabStatus = IssueStatus | 'Resolved' | 'IgnoredThisRun';

export interface OnPageStatusUpdate {
  status: IssueStatus | 'IgnoredThisRun';
}

export interface OnPageStatusResult {
  issueId: string;
  ruleCode: string;
  status: IssueStatus | 'IgnoredThisRun';
  updatedFindings: number;
}
