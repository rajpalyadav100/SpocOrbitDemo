import { api } from './client';
import type { ApiResponse, PerfAudit, PerfDevice, PerfMeasurement, PerfMetricName } from '../types';
import type {
  CreateComparisonRequest, CreateFixPlanRequest, FixGuide, FixItemStatus, FixPlanDetail, FixPlanHistoryPage, FixPlanHistoryParams, FixPlanItem,
  FixPlanItemInput, FixPlanList, FixPlanListParams, FixPlanProgress, ImprovementHistoryPage, ImprovementHistoryParams, PerfComparison,
  PerfComparisonDto, PerfComparisonItemDto, PerfComparisonSet, PerfTimelineEventDto, ImprovementEvent, ImprovementEventType, ReauditRequest, UpdateFixPlanRequest,
} from '../types/performanceFix';

// FE-ON-012-F2: fix plans, checklist, guide, re-audit, comparison and improvement history against BE-ON-012-F2 (paths assumed, see DG-ON-012-F2-NOTES.md):
//   /v1/websites/{websiteId}/performance/fix-plans/...  and  /v1/websites/{websiteId}/performance/pages/{pageId}/...
// A write that can race (item update / status change) sends the item's ETag as `If-Match`. Nothing here executes or deploys code.

const base = (websiteId: string) => `/v1/websites/${websiteId}/performance`;
const withSignal = (signal?: AbortSignal) => (signal ? { signal } : {});
const clean = <T extends object>(p: T): Partial<T> =>
  Object.fromEntries(Object.entries(p).filter(([, v]) => v !== undefined && v !== '')) as Partial<T>;
const idem = (key?: string) => (key ? { 'Idempotency-Key': key } : {});
const ifMatch = (eTag?: string | null) => (eTag ? { 'If-Match': `"${eTag}"` } : {});

// ---- fix plans ----

export async function createFixPlan(websiteId: string, body: CreateFixPlanRequest, idempotencyKey: string): Promise<FixPlanDetail> {
  const { data } = await api.post<ApiResponse<FixPlanDetail>>(`${base(websiteId)}/fix-plans`, body, { headers: idem(idempotencyKey) });
  return data.payload!;
}

export async function listFixPlans(websiteId: string, params: FixPlanListParams, signal?: AbortSignal): Promise<FixPlanList> {
  const { data } = await api.get<ApiResponse<FixPlanList>>(`${base(websiteId)}/fix-plans`, { params: clean(params), ...withSignal(signal) });
  return data.payload!;
}

export async function getFixPlan(websiteId: string, planId: string, signal?: AbortSignal): Promise<FixPlanDetail> {
  const { data } = await api.get<ApiResponse<FixPlanDetail>>(`${base(websiteId)}/fix-plans/${planId}`, withSignal(signal));
  return data.payload!;
}

export async function updateFixPlan(websiteId: string, planId: string, body: UpdateFixPlanRequest): Promise<FixPlanDetail> {
  const { data } = await api.put<ApiResponse<FixPlanDetail>>(`${base(websiteId)}/fix-plans/${planId}`, body);
  return data.payload!;
}

/** Progress is the server's count of the real checklist; the UI never derives it from local state. */
export async function getFixPlanProgress(websiteId: string, planId: string, signal?: AbortSignal): Promise<FixPlanProgress> {
  const { data } = await api.get<ApiResponse<FixPlanProgress>>(`${base(websiteId)}/fix-plans/${planId}/progress`, withSignal(signal));
  return data.payload!;
}

// ---- checklist items ----

export async function createFixPlanItem(websiteId: string, planId: string, body: FixPlanItemInput): Promise<FixPlanItem> {
  const { data } = await api.post<ApiResponse<FixPlanItem>>(`${base(websiteId)}/fix-plans/${planId}/items`, body);
  return data.payload!;
}

export async function updateFixPlanItem(websiteId: string, planId: string, itemId: string, body: FixPlanItemInput, eTag?: string | null): Promise<FixPlanItem> {
  const { data } = await api.put<ApiResponse<FixPlanItem>>(`${base(websiteId)}/fix-plans/${planId}/items/${itemId}`, body, { headers: ifMatch(eTag) });
  return data.payload!;
}

/** Status change; `notes` (optional) is saved with it and recorded in the plan history. */
export async function updateFixPlanItemStatus(websiteId: string, planId: string, itemId: string, body: { status: FixItemStatus; notes?: string | null }, eTag?: string | null): Promise<FixPlanItem> {
  const { data } = await api.patch<ApiResponse<FixPlanItem>>(`${base(websiteId)}/fix-plans/${planId}/items/${itemId}/status`, body, { headers: ifMatch(eTag) });
  return data.payload!;
}

export async function getFixPlanItemGuide(websiteId: string, planId: string, itemId: string, signal?: AbortSignal): Promise<FixGuide> {
  const { data } = await api.get<ApiResponse<FixGuide>>(`${base(websiteId)}/fix-plans/${planId}/items/${itemId}/guide`, withSignal(signal));
  return data.payload!;
}

export async function listFixPlanHistory(websiteId: string, planId: string, params: FixPlanHistoryParams, signal?: AbortSignal): Promise<FixPlanHistoryPage> {
  const { data } = await api.get<ApiResponse<FixPlanHistoryPage>>(`${base(websiteId)}/fix-plans/${planId}/history`, { params: clean(params), ...withSignal(signal) });
  return data.payload!;
}

// ---- page re-audit, comparison, improvement history ----

/** Re-measures ONE page. The baseline audit is never overwritten; the same Idempotency-Key makes a retry safe. */
export async function reauditPerformancePage(websiteId: string, pageId: string, body: ReauditRequest, idempotencyKey: string): Promise<PerfAudit> {
  // Backend: POST pages/{id}/reaudit (202 + the audit). It re-measures on the baseline's devices (409 without a baseline) and takes only the fix plan to
  // record it against, so `baselineAuditId` and `device` are not sent.
  const { data } = await api.post<ApiResponse<PerfAudit>>(`${base(websiteId)}/pages/${pageId}/reaudit`, clean({ fixPlanId: body.planId }), { headers: idem(idempotencyKey) });
  return data.payload!;
}

const CMP_METRIC: Record<string, PerfMetricName> = { SCORE: 'Score', LCP: 'LCP', INP: 'INP', CLS: 'CLS', FCP: 'FCP', TTFB: 'TTFB', SI: 'SpeedIndex', TBT: 'TBT' };
const cmpDevice = (d?: string | null): PerfDevice | null => (d === 'Mobile' || d === 'Desktop' ? d : null);
const cmpType = (t?: string | null): PerfMeasurement | null => (t === 'Lab' || t === 'Field' ? t : null);

/**
 * One backend comparison covers every device and Lab/Field type of a re-audit. The screen shows one device + type at a time and never mixes them, so each
 * combination becomes its own comparison (Mobile before Desktop, Lab before Field). The values are the server's; nothing is recalculated here.
 */
export function toPerfComparisons(dtos: PerfComparisonDto[]): PerfComparison[] {
  const rank = (k: string) => (k.startsWith('Mobile') ? 0 : 1) * 2 + (k.endsWith('Lab') ? 0 : 1);
  return (dtos ?? []).flatMap((c) => {
    const groups = new Map<string, PerfComparisonItemDto[]>();
    for (const i of c.items ?? []) groups.set(`${i.device}|${i.measurementType}`, [...(groups.get(`${i.device}|${i.measurementType}`) ?? []), i]);
    if (groups.size === 0) groups.set('|', []);
    return [...groups.entries()].sort(([a], [b]) => rank(a) - rank(b)).map(([key, items]): PerfComparison => {
      const first = items[0];
      const comparable = items.some((i) => i.baselineValue !== null && i.updatedValue !== null);
      return {
        id: `${c.reauditId}|${key}`, pageId: c.pageId, pageUrl: c.pageUrl, planId: c.fixPlanId,
        baseline: { auditId: c.baselineAuditId, at: first?.baselineMeasuredAt ?? c.comparedAt ?? '', device: cmpDevice(first?.device), source: first?.baselineProvider ?? null, measurementType: cmpType(first?.baselineMeasurementType ?? first?.measurementType) },
        current: { auditId: c.reauditId, at: first?.updatedMeasuredAt ?? c.comparedAt ?? '', device: cmpDevice(first?.device), source: first?.updatedProvider ?? null, measurementType: cmpType(first?.updatedMeasurementType ?? first?.measurementType) },
        compatible: comparable,
        incompatibleReason: comparable ? null : (items.find((i) => i.unavailableReason)?.unavailableReason ?? c.unavailableReason ?? 'No metric could be compared for this measurement.'),
        rows: items.map((i) => ({ metric: CMP_METRIC[i.metricCode] ?? 'Score', unit: i.unit, before: i.baselineValue, after: i.updatedValue })),
        // The backend has no per-comparison trend; the charts show their "not enough history" state.
        trends: { Score: [], LCP: [], INP: [], CLS: [] },
      };
    });
  });
}

export async function listPageComparisons(websiteId: string, pageId: string, params: { baselineAuditId?: string; planId?: string }, signal?: AbortSignal): Promise<PerfComparisonSet> {
  const { data } = await api.get<ApiResponse<PerfComparisonDto[]>>(`${base(websiteId)}/pages/${pageId}/comparisons`, withSignal(signal));
  // The backend does not filter this list, so the baseline / plan filters are applied here.
  const wanted = (data.payload ?? []).filter((c) => (!params.baselineAuditId || c.baselineAuditId === params.baselineAuditId) && (!params.planId || c.fixPlanId === params.planId));
  // The server decides whether a comparison can be made (a finished re-audit and baseline); `canCreate` only shows the action.
  return { items: toPerfComparisons(wanted), canCreate: true };
}

/** Compares the page's latest re-audit with its baseline. The backend needs both audit ids; the server rejects an unfinished or out-of-order pair (409 / 422). */
export async function createPageComparison(websiteId: string, pageId: string, body: CreateComparisonRequest, idempotencyKey: string): Promise<PerfComparison> {
  const timeline = (await api.get<ApiResponse<PerfTimelineEventDto[]>>(`${base(websiteId)}/pages/${pageId}/improvement-history`)).data.payload ?? [];
  const reauditId = [...timeline].reverse().find((e) => e.type === 'ReauditRequested' && e.auditId)?.auditId;
  if (!reauditId) throw new Error('Run a re-audit of this page first, then compare it with the baseline.');
  let baselineAuditId = body.baselineAuditId;
  if (!baselineAuditId && !body.planId) {
    // No baseline named: use the newest finished audit that came before the re-audit.
    const audits = (await api.get<ApiResponse<PerfAudit[]>>(`${base(websiteId)}/audits`)).data.payload ?? [];
    const at = audits.findIndex((a) => a.id === reauditId);
    baselineAuditId = audits.slice(at + 1).find((a) => a.status === 'Completed' || a.status === 'Partial')?.id;
  }
  const { data } = await api.post<ApiResponse<PerfComparisonDto>>(`${base(websiteId)}/pages/${pageId}/comparisons`, clean({ reauditId, baselineAuditId, fixPlanId: body.planId }), { headers: idem(idempotencyKey) });
  return toPerfComparisons([data.payload!])[0];
}

/** Backend event names to the UI's event types. A comparison becomes an improvement or regression by the server's own outcome. */
const TIMELINE_TYPE: Record<string, ImprovementEventType> = {
  InitialAudit: 'InitialAudit', Audit: 'Audit', IssuesDetected: 'IssuesDetected', RecommendationsGenerated: 'RecommendationsGenerated',
  PlanCreated: 'FixPlanCreated', PlanUpdated: 'FixPlanUpdated', PlanStatusChanged: 'FixPlanUpdated',
  ItemAdded: 'ChecklistUpdated', ItemUpdated: 'ChecklistUpdated', ItemStatusChanged: 'ChecklistUpdated',
  ReauditRequested: 'ReauditRequested', ComparisonCreated: 'ComparisonCreated', Comparison: 'ComparisonCreated',
};

export function toImprovementEvent(d: PerfTimelineEventDto, index: number): ImprovementEvent {
  let type = TIMELINE_TYPE[d.type] ?? 'ChecklistUpdated';
  if (d.type === 'ItemStatusChanged' && d.detail?.endsWith('to Completed')) type = 'FixCompleted';
  if (d.type === 'Comparison') type = d.outcome === 'Improved' ? 'Improvement' : d.outcome === 'Regressed' ? 'Regression' : 'ComparisonCreated';
  return {
    id: d.id ?? `${d.type}-${d.at}-${index}`, at: d.at, type, title: d.title, summary: d.detail, status: d.outcome,
    planId: d.planId, comparisonId: null, auditId: d.auditId,
  };
}

/**
 * The backend returns the whole timeline as a list (oldest first) and does not filter or page it, so the event-type, status and date filters and the paging
 * are applied here to that list. No event is created or changed.
 */
export async function listPageImprovementHistory(websiteId: string, pageId: string, params: ImprovementHistoryParams, signal?: AbortSignal): Promise<ImprovementHistoryPage> {
  const { data } = await api.get<ApiResponse<PerfTimelineEventDto[]>>(`${base(websiteId)}/pages/${pageId}/improvement-history`, withSignal(signal));
  const all = (data.payload ?? []).map(toImprovementEvent);
  const day = (iso: string) => iso.slice(0, 10);
  const matching = all.filter((e) =>
    (!params.eventType || e.type === params.eventType) && (!params.status || e.status === params.status)
    && (!params.from || day(e.at) >= params.from) && (!params.to || day(e.at) <= params.to));
  const pageSize = params.pageSize ?? 10;
  const page = Math.max(1, params.pageNumber ?? 1);
  return {
    items: matching.slice((page - 1) * pageSize, page * pageSize),
    page, pageSize, totalCount: matching.length, totalPages: Math.ceil(matching.length / pageSize),
    statuses: [...new Set(all.map((e) => e.status).filter((s): s is string => !!s))],
  };
}
