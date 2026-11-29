import { toErrorMessage } from '../../../api/client';
import { httpStatusOf, retryAfterSeconds } from '../../verification/lib';
import type { OprFormat, OprPerformanceData, OprReportRequest, OprReportType, OprSectionKey, OprStatus, OprSummaryData } from '../../../types/onPageReport';
import type { OprExport } from '../../../types/onPageExport';
import { ONPAGE_EXPORTS_PATH, ONPAGE_REPORTS_PATH, withWebsite } from '../lib';

// DG-ON-014 (FE, Flow 1): pure helpers for On-Page SEO reports.

export const STATUSES: ReadonlyArray<OprStatus> = ['Queued', 'Processing', 'Finalizing', 'Completed', 'Failed', 'Cancelled'];
/** Statuses that still change; the status view polls only while the report is in one of them. */
export const isActiveStatus = (s: OprStatus | 'Archived' | undefined): boolean => s === 'Queued' || s === 'Processing' || s === 'Finalizing';

/** The four stepper steps of the progress view, in order. */
export const STEPS: ReadonlyArray<{ status: OprStatus; label: string }> = [
  { status: 'Queued', label: 'Request received' },
  { status: 'Processing', label: 'Processing' },
  { status: 'Finalizing', label: 'Finalizing' },
  { status: 'Completed', label: 'Completed' },
];
export const stepIndex = (s: OprStatus): number => Math.max(0, STEPS.findIndex((x) => x.status === s));

export const SECTION_LABEL: Record<OprSectionKey, string> = {
  summary: 'Summary', technicalIssues: 'Technical Issues', metadata: 'Metadata', content: 'Content', links: 'Links', sitemap: 'Sitemap', performance: 'Performance',
};
export const sectionLabel = (k: string): string => SECTION_LABEL[k as OprSectionKey] ?? k;
export const SECTION_KEYS: ReadonlyArray<OprSectionKey> = ['summary', 'technicalIssues', 'metadata', 'content', 'links', 'sitemap', 'performance'];
export const FORMAT_LABEL: Record<OprFormat, string> = { Pdf: 'PDF', Csv: 'CSV' };

export const reportsPath = (websiteId?: string): string => withWebsite(ONPAGE_REPORTS_PATH, websiteId);
export const newReportPath = (websiteId?: string): string => withWebsite(`${ONPAGE_REPORTS_PATH}/new`, websiteId);
export const reportPath = (id: string, websiteId?: string): string => withWebsite(`${ONPAGE_REPORTS_PATH}/${id}`, websiteId);

/** A missing measurement stays "Unavailable"; it is never turned into 0. */
export const orNa = (v: number | string | null | undefined, format: (n: number) => string = String): string =>
  v === null || v === undefined || v === '' ? 'Unavailable' : typeof v === 'number' ? format(v) : v;
export const msText = (v: number | null | undefined): string => orNa(v, (n) => `${n.toLocaleString()} ms`);
/** Only the Custom report type lets the user pick sections; every other type uses its default sections. */
export const isCustom = (type: OprReportType | undefined): boolean => type?.type === 'Custom';

export interface FormState {
  name: string;
  auditRunId: string;
  reportType: string;
  sections: OprSectionKey[];
  format: OprFormat | '';
  severity: string;
  category: string;
}
export type FormErrors = Partial<Record<'name' | 'auditRunId' | 'reportType' | 'sections' | 'format' | 'category', string>>;
export const NAME_MAX = 150;
export const CATEGORY_MAX = 100;

/** Client check only (the server validates again). Sections are required only for a type that lets the user pick them. */
export function validateForm(f: FormState, type: OprReportType | undefined): FormErrors {
  const e: FormErrors = {};
  if (!f.name.trim()) e.name = 'Enter a report name.';
  else if (f.name.trim().length > NAME_MAX) e.name = `Use ${NAME_MAX} characters or fewer.`;
  if (!f.auditRunId) e.auditRunId = 'Select an audit run.';
  if (!f.reportType || !type) e.reportType = 'Select a report type.';
  if (isCustom(type) && f.sections.length === 0) e.sections = 'Select at least one section.';
  if (!f.format) e.format = 'Select an export format.';
  else if (type && !type.formats.includes(f.format)) e.format = 'This format is not available for the selected report type.';
  if (f.category.trim().length > CATEGORY_MAX) e.category = `Use ${CATEGORY_MAX} characters or fewer.`;
  return e;
}

export function toRequest(websiteId: string, f: FormState, type: OprReportType): OprReportRequest {
  return {
    websiteId, auditRunId: f.auditRunId, name: f.name.trim(), reportType: type.type,
    sections: isCustom(type) ? f.sections : type.defaultSections, format: f.format as OprFormat,
    severity: f.severity || undefined, category: f.category.trim() || undefined,
  };
}

/** Friendly text for a failed validate / create; 422 and 400 carry the server's own flattened message. */
export function reportErrorMessage(e: unknown): string {
  switch (httpStatusOf(e)) {
    case 400:
    case 422:
      return toErrorMessage(e);
    case 402:
      return 'Your plan does not include this report or has reached its report limit. Upgrade your plan to continue.';
    case 403:
      return 'You do not have permission to generate reports.';
    case 404:
      return 'This website, audit or report could not be found. Refresh and try again.';
    case 409:
      return `This conflicts with the current state. ${toErrorMessage(e)}`.trim();
    case 429: {
      const wait = retryAfterSeconds(e);
      return `Too many report requests. Please wait ${wait ? `${wait} seconds` : 'a moment'} and try again.`;
    }
    default:
      return toErrorMessage(e);
  }
}

// ---- DG-ON-014 Flow 2: exports ----

export const exportsPath = (websiteId?: string): string => withWebsite(ONPAGE_EXPORTS_PATH, websiteId);

export const FORMAT_HINT: Record<OprFormat, string> = {
  Pdf: 'Executive summary with key findings, scores and recommendations.',
  Csv: 'Detailed issue and page data for analysis.',
};

/** "2.4 MB"; null (not generated yet) reads "Unavailable", never 0. */
export function formatSize(bytes: number | null | undefined): string {
  if (bytes === null || bytes === undefined) return 'Unavailable';
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
}

/** Retention date passed. The server stays the authority (a download of an expired file is refused). */
export const isExpired = (e: Pick<OprExport, 'expiresAt'>, now = Date.now()): boolean => !!e.expiresAt && new Date(e.expiresAt).getTime() <= now;

/** Why a download is not offered, or null when it is. */
export function downloadBlockedReason(e: OprExport): string | null {
  if (e.status !== 'Completed') return 'The export is not ready yet.';
  if (isExpired(e)) return 'This export has expired and can no longer be downloaded.';
  if (!e.downloadAvailable) return 'This file is not available for download.';
  return null;
}

/** Friendly text for a failed export request, download or delete. */
export function exportErrorMessage(e: unknown): string {
  switch (httpStatusOf(e)) {
    case 402:
      return 'Your plan does not allow another export right now. Upgrade your plan to continue.';
    case 403:
      return 'You do not have permission to export or download this report.';
    case 404:
      return 'This export could not be found. It may have been removed.';
    case 409:
      return toErrorMessage(e); // the server states why (not completed, expired, removed, or a failed report)
    case 410:
      return 'This export has expired and can no longer be downloaded.';
    case 429: {
      const wait = retryAfterSeconds(e);
      return `Too many export requests. Please wait ${wait ? `${wait} seconds` : 'a moment'} and try again.`;
    }
    default:
      return toErrorMessage(e);
  }
}

// ---- Design gap 4: report summary visuals ----

/** A score with at most one decimal (92, 88.5). */
export const scoreText = (n: number): string => String(Math.round(n * 10) / 10);

/** Colour band of a score out of 100: good from 90, fair from 50, else poor; `na` when the server gave no score. */
export function scoreBand(score: number | null | undefined): 'good' | 'fair' | 'poor' | 'na' {
  if (score == null) return 'na';
  return score >= 90 ? 'good' : score >= 50 ? 'fair' : 'poor';
}

/** The four severities in the design's order, with each one's share of all issues (whole percent). */
export function issueDistribution(sev: OprSummaryData['severity']): Array<{ key: 'critical' | 'high' | 'medium' | 'low'; label: string; count: number; percent: number }> {
  const parts = [
    { key: 'critical' as const, label: 'Critical', count: sev.critical },
    { key: 'high' as const, label: 'High', count: sev.high },
    { key: 'medium' as const, label: 'Medium', count: sev.medium },
    { key: 'low' as const, label: 'Low', count: sev.low },
  ];
  const total = parts.reduce((n, p) => n + p.count, 0);
  return parts.map((p) => ({ ...p, percent: total > 0 ? Math.round((p.count / total) * 100) : 0 }));
}

/** The performance trend as one time-ordered series per device; points without a score are left out (never drawn as 0). */
export function scoreTrendSeries(trend: NonNullable<OprPerformanceData['trend']>): Array<{ device: string; points: Array<{ at: string; t: number; score: number }> }> {
  const byDevice = new Map<string, Array<{ at: string; t: number; score: number }>>();
  for (const p of trend) {
    if (p.averageScore == null) continue;
    const t = Date.parse(p.measuredAt);
    if (Number.isNaN(t)) continue;
    const list = byDevice.get(p.device) ?? [];
    list.push({ at: p.measuredAt, t, score: p.averageScore });
    byDevice.set(p.device, list);
  }
  return Array.from(byDevice, ([device, points]) => ({ device, points: points.sort((a, b) => a.t - b.t) }));
}
