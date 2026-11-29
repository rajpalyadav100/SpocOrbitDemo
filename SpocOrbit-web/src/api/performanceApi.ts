import { api } from './client';
import type { ApiResponse, PagedResult } from '../types';
import type {
  PerfAiGuidance, PerfAudit, PerfCwv, PerfCwvParams, PerfDevice, PerfHistoryRow, PerfIssue, PerfMeasurement, PerfMetric, PerfOverview, PerfOverviewDto, PerfPageDetail,
  PerfExplainDto, PerfIssueDto, PerfMetricDto, PerfPageDetailDto, PerfPageListItemDto, PerfPageRow, PerfPriority, PerfRating, PerfPageListParams, PerfPagedPages, PerfPagedRecs, PerfRecListParams, PerfRecMetric, PerfRecommendation, PerfRecommendationDto, PerfReport, PerfReportList, PerfReportRequest, PerfSchedule, PerfSettings, PerfTrendSeries,
} from '../types/performance';

// FE-ON-012-F1: Page Performance & Core Web Vitals against BE-ON-012-F1 (paths assumed, see DG-ON-012-FE-NOTES.md):
//   /v1/websites/{websiteId}/performance/...
// Every number comes from the backend. Nothing here scores, rates or averages a provider value.

const base = (websiteId: string) => `/v1/websites/${websiteId}/performance`;
const withSignal = (signal?: AbortSignal) => (signal ? { signal } : {});

/** Empty filter values are dropped so they are not sent as `search=`. */
const clean = <T extends object>(p: T): Partial<T> =>
  Object.fromEntries(Object.entries(p).filter(([, v]) => v !== undefined && v !== '')) as Partial<T>;

const idem = (key?: string) => (key ? { headers: { 'Idempotency-Key': key } } : {});

// ---- overview and audits ----

const METRIC_NAME: Record<string, PerfMetric['name']> = { SCORE: 'Score', LCP: 'LCP', INP: 'INP', CLS: 'CLS', FCP: 'FCP', TTFB: 'TTFB', SI: 'SpeedIndex', TBT: 'TBT' };
const asDevice = (d: string): PerfDevice | null => (d === 'Mobile' || d === 'Desktop' ? d : null);
const asMeasurement = (t: string): PerfMeasurement | null => (t === 'Lab' || t === 'Field' ? t : null);

/**
 * Maps the backend overview (PerformanceOverviewDto) to the shape the dashboard renders.
 * The summary rows carry averages and rating counts but no per-value rating, so `rating` stays null (shown as unavailable); it is never recomputed here.
 */
export function toPerfOverview(dto: PerfOverviewDto): PerfOverview {
  const rows = dto.metrics ?? [];
  const provider = dto.provider;
  const nameOf = (code: string): PerfMetric['name'] => METRIC_NAME[code] ?? 'Score';
  const noValue = (name: PerfMetric['name'], type: string | null): string => (name === 'INP' ? missingReason(name, type) : 'The provider returned no value for this metric.');
  const asMetric = (r: PerfOverviewDto['metrics'][number]): PerfMetric => ({
    name: nameOf(r.metricCode),
    value: r.average, unit: r.unit, rating: null, source: provider,
    device: asDevice(r.device), measurementType: asMeasurement(r.measurementType),
    measuredAt: dto.lastMeasuredAt, unavailableReason: r.average === null ? noValue(nameOf(r.metricCode), r.measurementType) : null,
  });
  const none = (name: PerfMetric['name']): PerfMetric => ({
    name, value: null, unit: null, rating: null, source: provider, device: null, measurementType: null,
    measuredAt: null, unavailableReason: dto.auditId ? noValue(name, null) : 'No audit has run yet.',
  });
  const order = ['Mobile', 'Desktop'].flatMap((d) => ['Lab', 'Field'].map((t) => [d, t] as const));
  const headline = (code: string, name: PerfMetric['name']): PerfMetric => {
    for (const [d, t] of order) {
      const r = rows.find((x) => x.metricCode === code && x.device === d && x.measurementType === t);
      if (r) return asMetric(r);
    }
    return none(name);
  };
  const scoreRow = (d: string) => rows.find((x) => x.metricCode === 'SCORE' && x.device === d);
  const avg = { Mobile: dto.averageScoreMobile, Desktop: dto.averageScoreDesktop } as const;
  const score = ((): PerfMetric => {
    for (const d of ['Mobile', 'Desktop'] as const) {
      if (avg[d] !== null && avg[d] !== undefined) {
        return { name: 'Score', value: avg[d], unit: null, rating: null, source: provider, device: d, measurementType: asMeasurement(scoreRow(d)?.measurementType ?? ''), measuredAt: dto.lastMeasuredAt, unavailableReason: null };
      }
    }
    return none('Score');
  })();

  const byDeviceKey = new Map<string, PerfTrendSeries>();
  [...(dto.trend ?? [])].sort((a, b) => a.measuredAt.localeCompare(b.measuredAt)).forEach((p) => {
    let s = byDeviceKey.get(p.device);
    if (!s) {
      s = { key: p.device, label: p.device, device: asDevice(p.device), measurementType: null, source: provider, unit: null, points: [] };
      byDeviceKey.set(p.device, s);
    }
    s.points.push({ at: p.measuredAt, value: p.averageScore });
  });

  return {
    auditId: dto.auditId,
    website: { verified: dto.providerConfigured, statusLabel: dto.status },
    score,
    lcp: headline('LCP', 'LCP'),
    inp: headline('INP', 'INP'),
    cls: headline('CLS', 'CLS'),
    scoreTrend: [...byDeviceKey.values()],
    cwvComparison: rows.filter((r) => ['LCP', 'INP', 'CLS'].includes(r.metricCode)).map(asMetric),
    byDevice: (['Mobile', 'Desktop'] as const)
      .filter((d) => avg[d] !== null && avg[d] !== undefined)
      .map((d) => ({ device: d, score: avg[d], pages: scoreRow(d)?.samples ?? 0 })),
    bySource: [],
    insights: [],
    partial: dto.status === 'CompletedWithErrors',
    canRunAudit: dto.providerConfigured,
    canGenerateReport: false,
    scheduleSupported: false,
    fixPlanSupported: false,
  };
}

export async function getPerformanceOverview(websiteId: string, auditId: string | undefined, range: string | undefined, signal?: AbortSignal): Promise<PerfOverview> {
  const { data } = await api.get<ApiResponse<PerfOverviewDto>>(`${base(websiteId)}/overview`, { params: clean({ auditId, range }), ...withSignal(signal) });
  return toPerfOverview(data.payload!);
}

export async function listPerformanceAudits(websiteId: string): Promise<PerfAudit[]> {
  const { data } = await api.get<ApiResponse<PerfAudit[]>>(`${base(websiteId)}/audits`);
  return data.payload!;
}

export async function getPerformanceAudit(websiteId: string, auditId: string): Promise<PerfAudit> {
  const { data } = await api.get<ApiResponse<PerfAudit>>(`${base(websiteId)}/audits/${auditId}`);
  return data.payload!;
}

/** Starts an audit. The same `Idempotency-Key` makes a retried request safe. `pageId` re-runs one page only. */
export async function runPerformanceAudit(websiteId: string, body: { device?: string; pageId?: string }, idempotencyKey: string): Promise<PerfAudit> {
  const { data } = await api.post<ApiResponse<PerfAudit>>(`${base(websiteId)}/audits`, clean(body), idem(idempotencyKey));
  return data.payload!;
}

// ---- pages ----

const RATING_VALUES = ['Good', 'NeedsImprovement', 'Poor'] as const;
const asRating = (r: string | null | undefined): PerfRating | null => ((RATING_VALUES as readonly string[]).includes(r ?? '') ? (r as PerfRating) : null);
const MISSING = 'The provider did not return this metric for this page.';
/** Lab INP is never measured: Lighthouse loads the page without user interactions, so INP exists only as real-user (CrUX) data. */
const INP_LAB = 'INP needs real user interactions, so lab tests (Lighthouse) cannot measure it. See Field data, or Total Blocking Time (TBT) as the lab proxy.';
/** Field INP is missing when the Chrome UX Report has too few real-user visits for this URL (origin-level data is not used as page data). */
const INP_FIELD = 'Neither this page nor the whole site has enough real-user traffic in the Chrome UX Report to report INP. Use Total Blocking Time (TBT) as the lab proxy.';

/** Why a metric is unavailable: INP gets a specific reason, other metrics the generic one. */
export function missingReason(name: PerfMetric['name'], measurementType: string | null | undefined): string {
  if (name !== 'INP') return MISSING;
  if (measurementType === 'Field') return INP_FIELD;
  if (measurementType === 'Lab') return INP_LAB;
  return `${INP_LAB} ${INP_FIELD}`;
}

const unavailableMetric = (name: PerfMetric['name'], reason: string | null = MISSING): PerfMetric => ({
  name, value: null, unit: null, rating: null, source: null, device: null, measurementType: null, measuredAt: null, unavailableReason: reason,
});

export function toPerfMetric(m: PerfMetricDto): PerfMetric {
  const value = m.available === false ? null : m.value;
  const name = METRIC_NAME[m.metricCode] ?? 'Score';
  return {
    name, value, unit: m.unit, rating: value === null ? null : asRating(m.rating), source: m.source,
    device: asDevice(m.device), measurementType: asMeasurement(m.measurementType), measuredAt: m.measuredAt, unavailableReason: value === null ? missingReason(name, m.measurementType) : null,
  };
}

/** The metric to headline: Mobile before Desktop, Lab before Field, and a measured value before an unavailable one. Never invents a value. */
function headlineMetric(ms: PerfMetric[], name: PerfMetric['name']): PerfMetric {
  const of = ms.filter((m) => m.name === name);
  for (const [d, t] of [['Mobile', 'Lab'], ['Mobile', 'Field'], ['Desktop', 'Lab'], ['Desktop', 'Field']] as const) {
    const hit = of.find((m) => m.device === d && m.measurementType === t && m.value !== null);
    if (hit) return hit;
  }
  return of.find((m) => m.value !== null) ?? of[0] ?? unavailableMetric(name, missingReason(name, null));
}

export function toPerfPageRow(d: PerfPageListItemDto): PerfPageRow {
  const device = asDevice(d.device);
  const measurementType = asMeasurement(d.measurementType);
  const metric = (name: PerfMetric['name'], value: number | null, unit: string | null, rating: PerfRating | null = null): PerfMetric => ({
    name, value: value ?? null, unit, rating: value === null || value === undefined ? null : rating, source: d.source, device, measurementType, measuredAt: d.measuredAt,
    unavailableReason: value === null || value === undefined ? missingReason(name, d.measurementType) : null,
  });
  const rating = asRating(d.rating);
  return {
    pageId: d.pageId, url: d.pageUrl, title: null,
    score: metric('Score', d.score, null, rating), lcp: metric('LCP', d.lcp, 'ms'), inp: metric('INP', d.inp, 'ms'), cls: metric('CLS', d.cls, null),
    source: d.source, measurementType, device, measuredAt: d.measuredAt, status: rating,
  };
}

export async function listPerformancePages(websiteId: string, params: PerfPageListParams, signal?: AbortSignal): Promise<PerfPagedPages> {
  const { sort, direction, status, ...rest } = params;
  const { data } = await api.get<ApiResponse<PagedResult<PerfPageListItemDto>>>(`${base(websiteId)}/pages`, {
    params: clean({ ...rest, sortBy: sort, sortDirection: direction, rating: status }), ...withSignal(signal),
  });
  const p = data.payload!;
  const items = (p.items ?? []).map(toPerfPageRow);
  const sources = [...new Set(['PageSpeed Insights', ...items.map((r) => r.source).filter((s): s is string => !!s)])];
  return { items, page: p.page, pageSize: p.pageSize, totalCount: p.totalCount, totalPages: p.totalPages, sources };
}

/** CSV of the current filters, without paging. The file name comes from `Content-Disposition`, else a default. */
export async function exportPerformancePages(websiteId: string, params: Omit<PerfPageListParams, 'pageNumber' | 'pageSize'>): Promise<{ blob: Blob; filename: string }> {
  const res = await api.get<Blob>(`${base(websiteId)}/pages/export`, { params: clean(params), responseType: 'blob' });
  const match = /filename\*?=(?:UTF-8'')?"?([^";]+)"?/i.exec(String(res.headers?.['content-disposition'] ?? ''));
  return { blob: res.data, filename: match ? decodeURIComponent(match[1]) : 'performance-pages.csv' };
}

async function fetchPageDetailDto(websiteId: string, pageId: string, auditId: string | undefined, signal?: AbortSignal): Promise<PerfPageDetailDto> {
  const { data } = await api.get<ApiResponse<PerfPageDetailDto>>(`${base(websiteId)}/pages/${pageId}`, { params: clean({ auditId }), ...withSignal(signal) });
  return data.payload!;
}

export async function getPerformancePage(websiteId: string, pageId: string, auditId: string | undefined, signal?: AbortSignal): Promise<PerfPageDetail> {
  const dto = await fetchPageDetailDto(websiteId, pageId, auditId, signal);
  const ms = (dto.metrics ?? []).map(toPerfMetric);
  const score = headlineMetric(ms, 'Score');
  const lcp = headlineMetric(ms, 'LCP');
  return {
    pageId: dto.pageId, url: dto.pageUrl,
    // The backend sends neither the page title/meta description nor a per-page trend, so they stay unavailable / empty.
    title: null, metaDescription: null,
    score, lcp, inp: headlineMetric(ms, 'INP'), cls: headlineMetric(ms, 'CLS'), tbt: headlineMetric(ms, 'TBT'),
    device: score.device ?? lcp.device, source: score.source ?? lcp.source, measurementType: score.measurementType ?? lcp.measurementType,
    measuredAt: score.measuredAt ?? lcp.measuredAt ?? dto.lastMeasuredAt,
    trend: [], issueCount: dto.issueCount ?? 0, recommendationCount: dto.recommendationCount ?? 0,
  };
}

/** Every metric of the page (Mobile and Desktop, Lab and Field), with the provider's unavailable states. */
export async function getPerformancePageMetrics(websiteId: string, pageId: string, auditId: string | undefined, signal?: AbortSignal): Promise<PerfMetric[]> {
  const dto = await fetchPageDetailDto(websiteId, pageId, auditId, signal);
  return (dto.metrics ?? []).map(toPerfMetric);
}

/** At most this many past audits are read for the History tab (one request each). */
const HISTORY_AUDITS = 10;

/** No history route exists, so the history is the page's result in each finished audit (newest first). */
export async function getPerformancePageHistory(websiteId: string, pageId: string, signal?: AbortSignal): Promise<PerfHistoryRow[]> {
  const audits = (await listPerformanceAudits(websiteId)).filter((a) => a.status !== 'Queued' && a.status !== 'Running').slice(0, HISTORY_AUDITS);
  const perAudit = await Promise.all(audits.map(async (a) => {
    try {
      const dto = await fetchPageDetailDto(websiteId, pageId, a.id, signal);
      return { a, ms: (dto.metrics ?? []).map(toPerfMetric) };
    } catch {
      return { a, ms: null }; // the page was not part of this audit
    }
  }));
  const rows: PerfHistoryRow[] = [];
  for (const { a, ms } of perAudit) {
    if (!ms || ms.every((m) => m.value === null)) continue;
    const groups = new Map<string, PerfMetric[]>();
    for (const m of ms) {
      if (m.value === null) continue;
      const k = `${m.device}|${m.measurementType}`;
      groups.set(k, [...(groups.get(k) ?? []), m]);
    }
    for (const g of groups.values()) {
      const pick = (name: PerfMetric['name']) => g.find((m) => m.name === name) ?? unavailableMetric(name);
      rows.push({
        auditId: a.id, auditedAt: a.completedAt ?? a.requestedAt, score: pick('Score'), lcp: pick('LCP'), inp: pick('INP'), cls: pick('CLS'),
        device: g[0].device, source: g[0].source, measurementType: g[0].measurementType, status: a.status,
      });
    }
  }
  return rows;
}

const ISSUE_PRIORITY: Record<string, PerfPriority> = { Error: 'High', Warning: 'Medium', Info: 'Low' };

export function toPerfIssue(d: PerfIssueDto): PerfIssue {
  const savings = [
    d.estimatedSavingsMs != null ? `Estimated saving ${Math.round(d.estimatedSavingsMs)} ms` : null,
    d.estimatedSavingsBytes != null ? `${Math.round(d.estimatedSavingsBytes / 1024)} KB` : null,
  ].filter(Boolean).join(', ');
  return {
    id: d.id, title: d.title, relatedMetric: METRIC_NAME[d.metric ?? ''] ?? 'Other', priority: ISSUE_PRIORITY[d.severity] ?? 'Low',
    evidence: d.evidence ?? (savings || null),
    recommendation: null,
    status: d.kind,
    providerEvidence: [d.evidence, savings].filter(Boolean).join('\n') || null,
  };
}

export async function listPerformancePageIssues(websiteId: string, pageId: string, auditId: string | undefined, signal?: AbortSignal): Promise<PerfIssue[]> {
  const { data } = await api.get<ApiResponse<PagedResult<PerfIssueDto>>>(`${base(websiteId)}/pages/${pageId}/issues`, {
    params: clean({ auditId, pageNumber: 1, pageSize: 100 }), ...withSignal(signal),
  });
  return (data.payload!.items ?? []).map(toPerfIssue);
}

// ---- Core Web Vitals ----

export async function getPerformanceCwv(websiteId: string, params: PerfCwvParams, signal?: AbortSignal): Promise<PerfCwv> {
  const { data } = await api.get<ApiResponse<PerfCwv>>(`${base(websiteId)}/core-web-vitals`, { params: clean(params), ...withSignal(signal) });
  return data.payload!;
}

// ---- recommendations ----

/** Backend category strings behind the LCP / INP / CLS / Other tabs. */
const REC_CATEGORY: Record<PerfRecMetric, string> = {
  LCP: 'LCP optimization', INP: 'INP optimization', CLS: 'CLS optimization', Other: 'Other performance improvements',
};
const oneOfStr = <T extends string>(v: string | null | undefined, allowed: readonly T[], fallback: T): T => (allowed as readonly string[]).includes(v ?? '') ? (v as T) : fallback;
const PRIORITY_VALUES = ['High', 'Medium', 'Low'] as const;
const REC_STATUS_VALUES = ['Pending', 'InReview', 'Approved', 'Dismissed', 'Completed'] as const;

export function toPerfRecommendation(d: PerfRecommendationDto): PerfRecommendation {
  const savings = [
    d.estimatedSavingsMs != null ? `Estimated saving ${Math.round(d.estimatedSavingsMs)} ms` : null,
    d.estimatedSavingsBytes != null ? `${Math.round(d.estimatedSavingsBytes / 1024)} KB` : null,
  ].filter(Boolean).join(', ');
  const priority = oneOfStr(d.priority, PRIORITY_VALUES, 'Medium');
  return {
    id: d.id, pageId: d.pageId, pageUrl: d.pageUrl, title: d.title, description: d.description,
    why: null,
    metric: oneOfStr(d.metric?.toUpperCase(), ['LCP', 'INP', 'CLS'] as const, 'Other') as PerfRecMetric,
    priority,
    // The backend has one rating, `priority`; it is shown as the impact as well. It is not recomputed.
    impact: priority,
    effort: oneOfStr(d.effort, PRIORITY_VALUES, 'Medium'),
    // Backend estimates are ms / bytes, not score points, so the point-range column stays Unavailable.
    expectedGainMin: null, expectedGainMax: null,
    evidence: [d.expectedImpactNote, savings].filter(Boolean).join(' · ') || null,
    implementationGuidance: d.suggestedAction || null,
    source: d.source === 'Ai' || d.source === 'AI' ? 'AI' : 'Rule',
    status: oneOfStr(d.status, REC_STATUS_VALUES, 'Pending'),
    createdAt: d.createdAt,
  };
}

export async function listPerformanceRecommendations(websiteId: string, params: PerfRecListParams, signal?: AbortSignal): Promise<PerfPagedRecs> {
  const { metric, ...rest } = params;
  const { data } = await api.get<ApiResponse<PagedResult<PerfRecommendationDto>>>(`${base(websiteId)}/recommendations`, {
    params: clean({ ...rest, category: metric ? REC_CATEGORY[metric] : undefined }), ...withSignal(signal),
  });
  const p = data.payload!;
  return {
    items: (p.items ?? []).map(toPerfRecommendation),
    page: p.page, pageSize: p.pageSize, totalCount: p.totalCount, totalPages: p.totalPages,
    counts: { [metric ?? 'All']: p.totalCount },
  };
}

export async function generatePerformanceRecommendations(websiteId: string, auditId: string, idempotencyKey: string): Promise<{ created: number }> {
  const { data } = await api.post<ApiResponse<{ created: number }>>(`${base(websiteId)}/recommendations/generate`, { auditId }, idem(idempotencyKey));
  return data.payload!;
}

/** AI guidance for one recommendation. It is a suggestion only; nothing is applied to the website. */
export async function explainPerformanceRecommendation(websiteId: string, id: string, idempotencyKey: string): Promise<PerfAiGuidance> {
  const { data } = await api.post<ApiResponse<PerfExplainDto>>(`${base(websiteId)}/recommendations/${id}/explain`, {}, idem(idempotencyKey));
  const e = data.payload!.explanation;
  return {
    explanation: e.explanation,
    steps: e.steps ?? [],
    codeExamples: e.codeExample ? [{ language: 'code', code: e.codeExample }] : [],
    resources: e.resources ?? [],
    expectedImpact: e.expectedImpact,
    generatedAt: null,
  };
}

// ---- settings and schedule ----

/** DG-ON-012: false until the backend serves `/performance/settings`; the Settings tab then does not call it. */
export const PERF_SETTINGS_ENABLED = import.meta.env.VITE_PERF_SETTINGS_ENABLED === 'true';
/** DG-ON-012: false until the backend serves `/performance/schedule`; the Schedule tab then does not call it. */
export const PERF_SCHEDULE_ENABLED = import.meta.env.VITE_PERF_SCHEDULE_ENABLED === 'true';

export async function getPerformanceSettings(websiteId: string, signal?: AbortSignal): Promise<PerfSettings> {
  const { data } = await api.get<ApiResponse<PerfSettings>>(`${base(websiteId)}/settings`, withSignal(signal));
  return data.payload!;
}

export async function savePerformanceSettings(websiteId: string, settings: PerfSettings): Promise<PerfSettings> {
  const { data } = await api.put<ApiResponse<PerfSettings>>(`${base(websiteId)}/settings`, settings);
  return data.payload!;
}

export async function getPerformanceSchedule(websiteId: string, signal?: AbortSignal): Promise<PerfSchedule> {
  const { data } = await api.get<ApiResponse<PerfSchedule>>(`${base(websiteId)}/schedule`, withSignal(signal));
  return data.payload!;
}

export async function savePerformanceSchedule(websiteId: string, schedule: PerfSchedule): Promise<PerfSchedule> {
  const { data } = await api.put<ApiResponse<PerfSchedule>>(`${base(websiteId)}/schedule`, schedule);
  return data.payload!;
}

// ---- reports (existing report authorization applies server-side) ----

/** DG-ON-012: false until the backend serves `/performance/reports`; the Reports tab then does not call it at all. */
export const PERF_REPORTS_ENABLED = import.meta.env.VITE_PERF_REPORTS_ENABLED === 'true';

export async function listPerformanceReports(websiteId: string, signal?: AbortSignal): Promise<PerfReportList> {
  try {
    const { data } = await api.get<ApiResponse<PerfReportList>>(`${base(websiteId)}/reports`, withSignal(signal));
    return data.payload!;
  } catch (e) {
    // The backend has no performance report route yet. That is "not available", not a missing website.
    if ((e as { response?: { status?: number } })?.response?.status === 404) {
      return { items: [], reportTypes: [], formats: [], canGenerate: false, canDownload: false, supported: false };
    }
    throw e;
  }
}

export async function generatePerformanceReport(websiteId: string, request: PerfReportRequest, idempotencyKey: string): Promise<PerfReport> {
  const { data } = await api.post<ApiResponse<PerfReport>>(`${base(websiteId)}/reports`, clean(request), idem(idempotencyKey));
  return data.payload!;
}

export async function downloadPerformanceReport(websiteId: string, reportId: string): Promise<{ blob: Blob; filename: string }> {
  const res = await api.get<Blob>(`${base(websiteId)}/reports/${reportId}/download`, { responseType: 'blob' });
  const match = /filename\*?=(?:UTF-8'')?"?([^";]+)"?/i.exec(String(res.headers?.['content-disposition'] ?? ''));
  return { blob: res.data, filename: match ? decodeURIComponent(match[1]) : 'performance-report' };
}
