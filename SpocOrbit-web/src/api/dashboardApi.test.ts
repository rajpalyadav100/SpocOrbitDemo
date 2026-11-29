import { describe, it, expect, vi, beforeEach } from 'vitest';

vi.mock('./problemsApi', () => ({ getProblemOverview: vi.fn() }));
vi.mock('./plansApi', () => ({ currentPlan: vi.fn() }));
vi.mock('./crawlApi', () => ({ listCrawlJobs: vi.fn() }));
vi.mock('./auditMonitoringApi', () => ({ listAuditHistory: vi.fn(), getAuditMonitoringOverview: vi.fn() }));

import { listCrawlJobs } from './crawlApi';
import { getAuditMonitoringOverview } from './auditMonitoringApi';
import { getDashboardScans, getDashboardTrend, MAX_DASHBOARD_WEBSITES } from './dashboardApi';
import type { Website } from '../types/website';
import type { AmOverview } from '../types/auditMonitoring';

const site = (id: string): Website => ({
  id, name: `Site ${id}`, url: `https://${id}.example.com`, status: 'Active', verificationStatus: 'Verified',
  renderMode: 'Http', createdAt: '2026-01-01T00:00:00Z', updatedAt: '2026-01-01T00:00:00Z',
});

const NOW = Date.parse('2026-11-18T12:00:00Z');
const job = (id: string, requestedAt: string, status: 'Completed' | 'Failed' | 'Running') => ({
  id, websiteId: 'a', status, requestedAt, startedAt: requestedAt, completedAt: status === 'Completed' ? requestedAt : null, pagesCrawled: 1, error: null,
});

describe('dashboardApi', () => {
  beforeEach(() => {
    vi.mocked(listCrawlJobs).mockReset();
  });

  it('counts only scans requested in the last 7 days and returns the newest finished events first', async () => {
    vi.mocked(listCrawlJobs).mockResolvedValue([
      job('new', '2026-11-17T10:00:00Z', 'Completed'),
      job('failed', '2026-11-16T10:00:00Z', 'Failed'),
      job('old', '2026-10-01T10:00:00Z', 'Completed'),
    ]);
    const scans = await getDashboardScans([site('a')], undefined, NOW);
    expect(scans?.weeklyScans).toBe(2);
    expect(scans?.recent.map((r) => r.id)).toEqual(['new', 'failed', 'old']);
    expect(scans?.recent[0].text).toBe('Scan completed for Site a');
  });

  it('returns zero for an organization without websites, and null (unavailable) for too many websites', async () => {
    expect(await getDashboardScans([])).toEqual({ weeklyScans: 0, recent: [] });
    const many = Array.from({ length: MAX_DASHBOARD_WEBSITES + 1 }, (_, i) => site(String(i)));
    expect(await getDashboardScans(many)).toBeNull();
    expect(listCrawlJobs).not.toHaveBeenCalled();
  });

  it('counts only the latest same-day snapshot of a website, then sums websites per day', async () => {
    const point = (date: string, totalIssues: number) => ({
      snapshotId: date, date, totalIssues, newIssues: 0, resolvedIssues: 0, regressedIssues: 0, overallScore: null,
    });
    const overview = (trend: ReturnType<typeof point>[]) => ({ trend }) as unknown as AmOverview;
    vi.mocked(getAuditMonitoringOverview)
      .mockResolvedValueOnce(overview([
        point('2026-11-28T09:00:00Z', 40),
        point('2026-11-28T16:51:00Z', 84),
        point('2026-11-28T12:00:00Z', 50),
        point('2026-11-27T10:00:00Z', 30),
      ]))
      .mockResolvedValueOnce(overview([point('2026-11-28T08:00:00Z', 6)]));
    const trend = await getDashboardTrend([site('a'), site('b')], 30);
    expect(trend).toEqual([{ date: '2026-11-27', total: 30 }, { date: '2026-11-28', total: 90 }]);
  });
});
