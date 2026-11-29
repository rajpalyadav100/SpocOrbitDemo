import { getProblemOverview } from './problemsApi';
import { currentPlan } from './plansApi';
import { listCrawlJobs } from './crawlApi';
import { listAuditHistory, getAuditMonitoringOverview } from './auditMonitoringApi';
import type { Website } from '../types/website';
import type { ProblemOverview } from '../types/problems';
import type {
  DashboardActivityItem, DashboardRange, DashboardScans, DashboardTrendPoint, DashboardWebsiteHealth,
} from '../types/dashboard';

// FE-DASH-001: there is no aggregate dashboard endpoint yet (BE-DASH-001), so each widget composes the existing module APIs.
// Per-website calls are capped so the dashboard cannot fan out into dozens of requests.
export const MAX_DASHBOARD_WEBSITES = 10;

const DAY_MS = 86_400_000;

/** Per-website widgets are only computed when the organization is small enough; otherwise they are "unavailable", never partial. */
function tooMany(websites: Website[]): boolean {
  return websites.length > MAX_DASHBOARD_WEBSITES;
}

function throwIfAborted(signal?: AbortSignal): void {
  if (signal?.aborted) throw new DOMException('Aborted', 'AbortError');
}

export async function getDashboardProblems(signal?: AbortSignal): Promise<ProblemOverview> {
  return getProblemOverview({}, signal);
}

export async function getDashboardPlanName(): Promise<string> {
  const current = await currentPlan();
  return current.plan.name;
}

/** Weekly scans plus the newest scan events, from each website's latest crawl jobs. Null when the organization has too many websites. */
export async function getDashboardScans(websites: Website[], signal?: AbortSignal, now = Date.now()): Promise<DashboardScans | null> {
  if (websites.length === 0) return { weeklyScans: 0, recent: [] };
  if (tooMany(websites)) return null;
  const lists = await Promise.all(websites.map((w) => listCrawlJobs(w.id)));
  throwIfAborted(signal);
  const weekAgo = now - 7 * DAY_MS;
  let weeklyScans = 0;
  const recent: DashboardActivityItem[] = [];
  lists.forEach((jobs, i) => {
    const site = websites[i];
    jobs.forEach((job) => {
      if (Date.parse(job.requestedAt) >= weekAgo) weeklyScans += 1;
      const failed = job.status === 'Failed';
      const done = job.status === 'Completed' && job.completedAt;
      if (!failed && !done) return;
      recent.push({
        id: job.id,
        kind: failed ? 'scan-failed' : 'scan-completed',
        text: failed ? `Scan failed for ${site.name}` : `Scan completed for ${site.name}`,
        at: (done ? job.completedAt : job.startedAt ?? job.requestedAt) as string,
      });
    });
  });
  recent.sort((a, b) => Date.parse(b.at) - Date.parse(a.at));
  return { weeklyScans, recent: recent.slice(0, 5) };
}

/** Latest score and scan time per website from audit history. Score stays null when the API has none. */
export async function getDashboardHealth(websites: Website[], signal?: AbortSignal): Promise<DashboardWebsiteHealth[] | null> {
  if (websites.length === 0) return [];
  if (tooMany(websites)) return null;
  const pages = await Promise.all(
    websites.map((w) => listAuditHistory(w.id, { pageNumber: 1, pageSize: 5 }, signal)),
  );
  return websites.map((w, i) => {
    const items = pages[i].items.filter((it) => it.completedAt);
    items.sort((a, b) => Date.parse(b.completedAt as string) - Date.parse(a.completedAt as string));
    const latest = items[0];
    // A missing or non-numeric score is "no score", never NaN.
    const scored = items.find((it) => Number.isFinite(Number(it.overallScore)) && it.overallScore !== null);
    return { websiteId: w.id, score: scored ? Number(scored.overallScore) : null, lastScanAt: latest ? latest.completedAt : null };
  });
}

/**
 * Open issues per snapshot date, summed across websites. Empty array = no history.
 * A website scanned several times on one day counts only its latest snapshot of that day: each snapshot is the full
 * issue count of one audit, so adding same-day snapshots together would multiply the issues.
 */
export async function getDashboardTrend(websites: Website[], range: DashboardRange, signal?: AbortSignal): Promise<DashboardTrendPoint[] | null> {
  if (websites.length === 0) return [];
  if (tooMany(websites)) return null;
  const overviews = await Promise.all(websites.map((w) => getAuditMonitoringOverview(w.id, range, signal)));
  const byDay = new Map<string, number>();
  overviews.forEach((o) => {
    const latestOfDay = new Map<string, { at: number; total: number }>();
    o.trend.forEach((p) => {
      const day = p.date.slice(0, 10);
      const at = Date.parse(p.date);
      const seen = latestOfDay.get(day);
      if (!seen || at >= seen.at) latestOfDay.set(day, { at, total: p.totalIssues });
    });
    latestOfDay.forEach(({ total }, day) => byDay.set(day, (byDay.get(day) ?? 0) + total));
  });
  return [...byDay.entries()].sort(([a], [b]) => a.localeCompare(b)).map(([date, total]) => ({ date, total }));
}
