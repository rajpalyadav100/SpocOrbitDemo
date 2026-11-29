import type { PagedResult, UserRole } from '../../../types';
import { issueStatusLabel } from '../issueStatus';
import type { LiAffectedPage, LiExportParams, LiIssue, LiListParams, LiStatusUpdate, LiTabKey } from '../../../types/linksImages';
import { fixGroupPath, isRuleCode } from '../../fixes/lib/routes';
import { LINKS_IMAGES_PATH } from '../lib';
import { kindLabel } from '../metadata/lib';

// GAP-19: re-exported for LinksImagesPage, which imports the tab key from here.
export type { LiTabKey };

// DG-ON-007: pure helpers for the Links & Images pages. Paging, error, severity, download and badge helpers are shared with
// Metadata Analysis (`../metadata/lib`) and are not repeated here.

export const LI_TABS: ReadonlyArray<{ key: LiTabKey; label: string; count: 'linkIssues' | 'imageIssues' | 'internalLinks' | 'images' }> = [
  { key: 'link-issues', label: 'Link Issues', count: 'linkIssues' },
  { key: 'image-issues', label: 'Image Issues', count: 'imageIssues' },
  { key: 'internal-links', label: 'Internal Links', count: 'internalLinks' },
  { key: 'images', label: 'Images', count: 'images' },
];

export const isLiTab = (v: string | null): v is LiTabKey => LI_TABS.some((t) => t.key === v);

/** Query keys owned by a tab; cleared when the tab or the audit changes. */
export const LI_TAB_PARAM_KEYS = ['q', 'status', 'severity', 'category', 'rule', 'linkType', 'linkStatus', 'redirect', 'alt', 'format', 'validation', 'issue', 'page', 'size'] as const;

export const SEVERITIES = ['Error', 'Warning', 'Info'] as const;
export const ISSUE_STATUSES = ['Open', 'InReview', 'Accepted', 'Fixed', 'IgnoredThisRun', 'Ignored', 'Resolved'] as const; // GAP-18

/** The rule catalogue of BE-ON-007 (the summary does not list rules). IMG-005 and IMG-006 have no approved definition yet, so they are not offered. */
export const LINK_CATEGORY = 'Internal Links';
export const IMAGE_CATEGORY = 'Images';
export const LINK_RULES = [
  { value: 'LINK-001', label: 'LINK-001 — Broken Internal Link' },
  { value: 'LINK-002', label: 'LINK-002 — Redirecting Internal Link' },
  { value: 'LINK-003', label: 'LINK-003 — Orphan Page (Candidate)' },
  { value: 'LINK-004', label: 'LINK-004 — Low Internal Links' },
  { value: 'LINK-005', label: 'LINK-005 — Excessive Redirect Chain' },
  { value: 'LINK-006', label: 'LINK-006 — Non-Canonical Internal Link' },
] as const;
export const IMAGE_RULES = [
  { value: 'IMG-001', label: 'IMG-001 — Missing Alt Attribute' },
  { value: 'IMG-002', label: 'IMG-002 — Large Image Payload' },
  { value: 'IMG-003', label: 'IMG-003 — Non-Optimal Dimensions' },
  { value: 'IMG-004', label: 'IMG-004 — Missing Width/Height' },
] as const;

export const LINK_TYPES = ['Internal', 'External'] as const;
export const HTTP_CLASSES = [
  { value: '2xx', label: '2xx Success' }, { value: '3xx', label: '3xx Redirect' }, { value: '4xx', label: '4xx Client error' },
  { value: '5xx', label: '5xx Server error' }, { value: 'NotChecked', label: 'Not checked' },
] as const;
export const REDIRECT_OPTIONS = [{ value: 'true', label: 'Redirecting' }, { value: 'false', label: 'Not redirecting' }] as const;
export const ALT_STATUSES = ['Present', 'Missing', 'Empty'] as const;
/** The backend names a format from the content type: "image/jpeg" gives "jpeg". */
export const IMAGE_FORMATS = [
  { value: 'jpeg', label: 'JPEG' }, { value: 'png', label: 'PNG' }, { value: 'webp', label: 'WebP' }, { value: 'gif', label: 'GIF' },
  { value: 'svg', label: 'SVG' }, { value: 'avif', label: 'AVIF' },
] as const;
export const VALIDATION_STATUSES = ['NotChecked', 'Available', 'Broken', 'Skipped', 'Failed'] as const;
export const IMAGE_ISSUES = [
  { value: 'MissingAlt', label: 'Missing alt' }, { value: 'LargePayload', label: 'Large payload' },
  { value: 'MissingDimensions', label: 'Missing width/height' }, { value: 'Broken', label: 'Broken' },
] as const;

/** A URL value is used only when it is one of the allowed options; anything else is ignored. */
const oneOf = (v: string | null, allowed: ReadonlyArray<string>): string | undefined => allowed.find((a) => a === v);
const values = (o: ReadonlyArray<{ value: string }>) => o.map((x) => x.value);

export type LiFilters = Omit<LiListParams, 'pageNumber' | 'pageSize'>;

/** Filters held in the URL for a tab. The same function feeds the table and the CSV export, so the export always matches. */
export function filtersFromUrl(tab: LiTabKey, params: URLSearchParams): LiFilters {
  const search = params.get('q')?.trim() || undefined;
  switch (tab) {
    case 'link-issues':
    case 'image-issues': {
      const link = tab === 'link-issues';
      return {
        search, type: link ? 'Link' : 'Image', status: oneOf(params.get('status'), ISSUE_STATUSES), severity: oneOf(params.get('severity'), SEVERITIES),
        category: oneOf(params.get('category'), [link ? LINK_CATEGORY : IMAGE_CATEGORY]), ruleCode: oneOf(params.get('rule'), values(link ? LINK_RULES : IMAGE_RULES)),
      };
    }
    case 'internal-links':
      return {
        search, linkType: oneOf(params.get('linkType'), LINK_TYPES), status: oneOf(params.get('linkStatus'), values(HTTP_CLASSES)),
        redirecting: oneOf(params.get('redirect'), values(REDIRECT_OPTIONS)),
      };
    case 'images':
      return {
        search, altStatus: oneOf(params.get('alt'), ALT_STATUSES), format: oneOf(params.get('format'), values(IMAGE_FORMATS)),
        validationStatus: oneOf(params.get('validation'), VALIDATION_STATUSES), issue: oneOf(params.get('issue'), values(IMAGE_ISSUES)),
      };
  }
}

/** Export filters of a tab: the issue tabs export `scope=issues` (with their type), the others `links` or `images`. */
export function exportParamsFromUrl(tab: LiTabKey, params: URLSearchParams): LiExportParams {
  const scope = tab === 'internal-links' ? 'links' : tab === 'images' ? 'images' : 'issues';
  return { scope, ...filtersFromUrl(tab, params) };
}

/**
 * The detail endpoint returns the first affected pages as one array (not paged), so the table's search, status-class filter and paging run here on
 * that array. This is the only place that does so; every list endpoint is paged by the server.
 */
export const AFFECTED_STATUSES = HTTP_CLASSES.filter((c) => c.value !== 'NotChecked');

export function affectedFiltersFromUrl(params: URLSearchParams): LiFilters {
  return { search: params.get('q')?.trim() || undefined, status: oneOf(params.get('status'), values(AFFECTED_STATUSES)) };
}

export function pageAffected(all: LiAffectedPage[], p: LiListParams): PagedResult<LiAffectedPage> {
  const q = p.search?.toLowerCase();
  const rows = all.filter((r) => (!p.status || (r.httpStatus != null && `${String(r.httpStatus)[0]}xx` === p.status))
    && (!q || [r.url, r.targetUrl, r.imageUrl, r.evidence].some((t) => t?.toLowerCase().includes(q))));
  const start = (p.pageNumber - 1) * p.pageSize;
  return { items: rows.slice(start, start + p.pageSize), page: p.pageNumber, pageSize: p.pageSize, totalCount: rows.length, totalPages: Math.max(1, Math.ceil(rows.length / p.pageSize)) };
}

/** Detail page URL. `from` carries the dashboard's query string so Back restores the tab, filters and page. */
export function issueDetailPath(issueId: string, websiteId: string, auditId: string, from?: string): string {
  const p = new URLSearchParams({ websiteId, auditId });
  if (from) p.set('from', from);
  return `${LINKS_IMAGES_PATH}/issues/${encodeURIComponent(issueId)}?${p.toString()}`;
}

/** Back link target; the path is ours and only the query string is taken from the URL. */
export function backToIssuesPath(params: URLSearchParams): string {
  const from = params.get('from');
  if (from) return `${LINKS_IMAGES_PATH}?${from}`;
  const p = new URLSearchParams({ tab: 'link-issues' });
  for (const k of ['websiteId', 'auditId']) {
    const v = params.get(k);
    if (v) p.set(k, v);
  }
  return `${LINKS_IMAGES_PATH}?${p.toString()}`;
}

/** Status changes need the Owner, Admin or Member role (the backend enforces it and answers 403 otherwise). */
export const canChangeStatus = (roles: ReadonlyArray<UserRole>): boolean => roles.some((r) => r === 'Owner' || r === 'Admin' || r === 'Member');

export type LiStatusChange = LiStatusUpdate['status'];

/** GAP-24: what the status actions need from an issue, so Metadata, Technical SEO and Sitemaps reuse the Quick Actions card and row menu. */
export interface StatusTarget {
  id: string;
  ruleCode: string;
  status: string;
}

// GAP-34: the shared status actions now live in `../issueStatus` (all six On-Page tabs use them); re-exported for the existing imports.
export { ACTION_LABEL, statusActions } from '../issueStatus';

const KNOWN_STATUS: Readonly<Record<string, true>> = { Open: true, InReview: true, Accepted: true, Ignored: true, Fixed: true, Resolved: true, IgnoredThisRun: true };
/** GAP-18: the shared status labels (Fixed is a claim, not a verified result, so its label says so). */
export const statusLabel = (status: string): string => (status in KNOWN_STATUS ? issueStatusLabel(status) : kindLabel(status));

/** Fix Center's existing rule page, with the issue reference and audit context. Null when the rule code is not one Fix Center accepts. */
export function fixTaskPath(issue: LiIssue, websiteId: string, auditId: string): string | null {
  return isRuleCode(issue.ruleCode) ? fixGroupPath(issue.ruleCode, { websiteId, auditId, issueId: issue.id, source: 'links-images' }) : null;
}

export const formatBytes = (n: number | null | undefined): string => {
  if (n == null) return '—';
  if (n < 1024) return `${n} B`;
  return n < 1024 * 1024 ? `${(n / 1024).toFixed(1)} KB` : `${(n / (1024 * 1024)).toFixed(2)} MB`;
};

export const dimensionsText = (w: number | null | undefined, h: number | null | undefined): string => (w != null && h != null ? `${w} × ${h}` : '—');
