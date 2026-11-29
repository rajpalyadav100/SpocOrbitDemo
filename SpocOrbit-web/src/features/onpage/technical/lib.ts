import { toErrorMessage } from '../../../api/client';
import { httpStatusOf, retryAfterSeconds } from '../../verification/lib';
import type { TechEvaluationStatus, TechExportParams, TechExportScope, TechnicalRun, TechnicalSummary } from '../../../types/technicalSeo';
import { auditLabel } from '../pageFacts/lib';
import { percentOf } from '../lib';

// DG-ON-004: pure helpers for the Technical SEO & Indexability page.

export const TECH_PAGE_SIZE = 10;

export type TechTab = 'rules' | 'indexability' | 'canonicals' | 'redirects' | 'robots' | 'headers';

export const TECH_TABS: ReadonlyArray<{ key: TechTab; label: string }> = [
  { key: 'rules', label: 'Rule Results' },
  { key: 'indexability', label: 'Indexability' },
  { key: 'canonicals', label: 'Canonicals' },
  { key: 'redirects', label: 'Redirects' },
  { key: 'robots', label: 'Robots' },
  { key: 'headers', label: 'Response & Headers' },
];

export const isTechTab = (v: string | null): v is TechTab => TECH_TABS.some((t) => t.key === v);

/** Query keys owned by a tab; cleared when the tab changes. */
export const TECH_TAB_PARAM_KEYS = ['q', 'status', 'severity', 'category', 'sort', 'page'] as const;

export const SEVERITIES = ['Error', 'Warning', 'Info'] as const;
/** GAP-24: the statuses a finding can show (unified status, this audit's overlay, or Resolved when nothing is affected). */
export const FINDING_STATUSES = ['Open', 'InReview', 'Accepted', 'Fixed', 'IgnoredThisRun', 'Ignored', 'Resolved'] as const;

export interface TechFilter {
  param: 'status' | 'severity' | 'category';
  label: string;
  options: ReadonlyArray<string>;
}

/**
 * GAP-05: each tab's filters and their allowed values, shared by the tables and the CSV export so both use the same filters.
 * `categories` are the category names from the audit summary.
 */
export function techTabFilters(tab: TechTab, categories: ReadonlyArray<string>): TechFilter[] {
  switch (tab) {
    case 'rules':
      return [
        { param: 'severity', label: 'Severity', options: SEVERITIES },
        { param: 'status', label: 'Status', options: FINDING_STATUSES },
        { param: 'category', label: 'Category', options: categories },
      ];
    case 'indexability':
      return [{ param: 'status', label: 'Indexability', options: ['Indexable', 'Noindex', 'Nofollow', 'Robots.txt blocked', 'Canonical conflict', 'Redirected', 'Other'] }];
    case 'canonicals':
      return [{ param: 'status', label: 'Canonical Status', options: ['Valid', 'Invalid', 'Missing', 'Warning'] }];
    case 'redirects':
      return [{ param: 'status', label: 'Status', options: ['Valid', 'Warning', 'Error'] }];
    case 'robots':
      return [{ param: 'status', label: 'Robots', options: ['Allowed', 'Blocked'] }];
    case 'headers':
      return [];
  }
}

const EXPORT_SCOPES: Partial<Record<TechTab, TechExportScope>> = {
  rules: 'findings', indexability: 'indexability', canonicals: 'canonicals', redirects: 'redirects',
};

export const EXPORT_UNAVAILABLE_TEXT = 'Export is available for Rule Results, Indexability, Canonicals and Redirects';

/** GAP-05: the active tab's export request, read from the URL the same way the table reads it. `null` when the tab has no export. */
export function exportParamsFromUrl(tab: TechTab, params: URLSearchParams, categories: ReadonlyArray<string>): TechExportParams | null {
  const scope = EXPORT_SCOPES[tab];
  if (!scope) return null;
  // Values outside the allowed options are ignored, as the table ignores them.
  const value = (f: TechFilter) => f.options.find((o) => o === params.get(f.param)) || undefined;
  const filters = Object.fromEntries(techTabFilters(tab, categories).map((f) => [f.param, value(f)]));
  return { scope, search: params.get('q') || undefined, ...filters, ...toRuleSort(params.get('sort') ?? undefined) };
}

/** Rule Results columns the backend can sort by (draft contract). */
export const RULE_SORT_FIELDS: Readonly<Record<string, string>> = {
  ruleCode: 'ruleCode', category: 'category', severity: 'severity', affectedPages: 'affectedPages',
};

/** URL `sort` (`field` / `-field`) -> API sortBy + sortDirection. Unknown fields are ignored. */
export function toRuleSort(sort: string | undefined): { sortBy?: string; sortDirection?: 'asc' | 'desc' } {
  if (!sort) return {};
  const desc = sort.startsWith('-');
  const sortBy = RULE_SORT_FIELDS[desc ? sort.slice(1) : sort];
  return sortBy ? { sortBy, sortDirection: desc ? 'desc' : 'asc' } : {};
}

export const isEvaluating = (s: TechEvaluationStatus | undefined): boolean => s === 'Queued' || s === 'Running';

export const evaluationLabel = (s: TechEvaluationStatus): string => (s === 'NotEvaluated' ? 'Not evaluated' : s);

/** Audit id as shown in the Recent Audit Runs table ("AUD-20261112-001"). */
export function auditCode(run: Pick<TechnicalRun, 'auditId' | 'startedAt'>, all: ReadonlyArray<Pick<TechnicalRun, 'auditId' | 'startedAt'>>): string {
  return auditLabel({ jobId: run.auditId, requestedAt: run.startedAt }, all.map((r) => ({ jobId: r.auditId, requestedAt: r.startedAt }))).split(' (')[0];
}

/** "56.2 KB"; the API sends bytes. */
export function formatBytes(bytes: number | null | undefined): string {
  if (bytes === null || bytes === undefined) return '—';
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
}

/** Rule settings can be changed by Owners and Admins only (inline role check, as in MembersPage). */
export const canEditRules = (roles: ReadonlyArray<string>): boolean => roles.includes('Owner') || roles.includes('Admin');

export interface SeveritySlice {
  key: 'Error' | 'Warning' | 'Info';
  label: string;
  count: number;
  percent: string;
}

/** Severity donut data. The total is the sum of the three displayed counts, so the centre number always matches the legend. */
export function severitySlices(s: Pick<TechnicalSummary, 'errors' | 'warnings' | 'info'>): { slices: SeveritySlice[]; total: number } {
  const total = s.errors + s.warnings + s.info;
  const rows: Array<[SeveritySlice['key'], string, number]> = [['Error', 'Errors', s.errors], ['Warning', 'Warnings', s.warnings], ['Info', 'Info', s.info]];
  return { total, slices: rows.map(([key, label, count]) => ({ key, label, count, percent: percentOf(count, total) })) };
}

/** Category bar data: widths are relative to the largest category. */
export function categoryBars(categories: TechnicalSummary['categories']): Array<{ category: string; count: number; width: number }> {
  const max = Math.max(...categories.map((c) => c.count), 0);
  return categories.map((c) => ({ ...c, width: max > 0 ? Math.max(2, Math.round((c.count / max) * 100)) : 0 }));
}

/** Friendly text for a failed Run Rule Engine. The server's raw message is never shown. */
export function technicalErrorMessage(e: unknown): string {
  switch (httpStatusOf(e)) {
    case 402:
      return 'Your plan does not allow another rule evaluation right now. Upgrade your plan to continue.';
    case 403:
      return 'You do not have access to run the rule engine for this website.';
    case 409:
      return 'The audit is not completed or an evaluation is already queued. Refresh to see its status.';
    case 429: {
      const wait = retryAfterSeconds(e);
      return `Too many evaluation requests. Please wait ${wait ? `${wait} seconds` : 'a moment'} and try again.`;
    }
    default:
      return toErrorMessage(e);
  }
}

/** GAP-05: friendly text for a failed CSV export. The response body is a blob, so only the status is mapped. */
export function technicalExportErrorMessage(e: unknown): string {
  switch (httpStatusOf(e)) {
    case 402:
      return 'Your plan does not allow this export right now. Upgrade your plan to continue.';
    case 403:
      return 'You do not have access to export technical SEO results for this website.';
    case 404:
      return 'This audit could not be found. Refresh and try again.';
    case 409:
      return 'The rules have not been evaluated for this audit yet. Run the rule engine, then export.';
    case 429: {
      const wait = retryAfterSeconds(e);
      return `Too many export requests. Please wait ${wait ? `${wait} seconds` : 'a moment'} and try again.`;
    }
    default:
      return toErrorMessage(e);
  }
}

export const FAILED_EVALUATION_TEXT = 'The rule evaluation could not be completed. Run the rule engine again; if it keeps failing, contact support.';
