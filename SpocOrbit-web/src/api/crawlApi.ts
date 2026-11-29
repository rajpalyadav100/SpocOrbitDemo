import { api } from './client';
import type { ApiResponse } from '../types';
import type {
  CrawlStatus, CrawlJob, CrawlConfiguration, SaveCrawlConfigurationRequest, CrawlJobDetail,
  CrawlHistoryPage, StartCrawlRequest, CrawlPostRuns,
} from '../types/crawl';

export async function getCrawlStatus(websiteId: string): Promise<CrawlStatus> {
  const { data } = await api.get<ApiResponse<CrawlStatus>>(`/v1/websites/${websiteId}/crawl/status`);
  return data.payload!;
}

/// DG-ON-001: latest 50 jobs, newest first. The API has no paging, filters or per-job issue counts.
export async function listCrawlJobs(websiteId: string): Promise<CrawlJob[]> {
  const { data } = await api.get<ApiResponse<CrawlJob[]>>(`/v1/websites/${websiteId}/crawl/jobs`);
  return data.payload!;
}

/// `idempotencyKey` is optional so existing callers keep working; when given it is sent as `Idempotency-Key`.
export async function startCrawl(websiteId: string, idempotencyKey?: string, request: StartCrawlRequest = {}): Promise<CrawlJob> {
  const { data } = await api.post<ApiResponse<CrawlJob>>(
    `/v1/websites/${websiteId}/crawl/jobs`,
    request,
    idempotencyKey ? { headers: { 'Idempotency-Key': idempotencyKey } } : undefined,
  );
  return data.payload!;
}

export async function cancelCrawl(websiteId: string, jobId: string): Promise<CrawlJob> {
  const { data } = await api.post<ApiResponse<CrawlJob>>(`/v1/websites/${websiteId}/crawl/jobs/${jobId}/cancel`);
  return data.payload!;
}

// ---- DG-ON-002: Crawl & Discovery (BE-ON-002) ----

export async function getCrawlConfiguration(websiteId: string): Promise<CrawlConfiguration> {
  const { data } = await api.get<ApiResponse<CrawlConfiguration>>(`/v1/websites/${websiteId}/crawl/configurations`);
  return data.payload!;
}

/// Updates the saved configuration, or creates it (PUT without an id) while the website only has server defaults.
export async function saveCrawlConfiguration(
  websiteId: string,
  configurationId: string | null,
  request: SaveCrawlConfigurationRequest,
): Promise<CrawlConfiguration> {
  const base = `/v1/websites/${websiteId}/crawl/configurations`;
  const { data } = await api.put<ApiResponse<CrawlConfiguration>>(configurationId ? `${base}/${configurationId}` : base, request);
  return data.payload!;
}

/// One job with persisted counts, backend progress percent and elapsed seconds.
export async function getCrawlJob(websiteId: string, jobId: string): Promise<CrawlJobDetail> {
  const { data } = await api.get<ApiResponse<CrawlJobDetail>>(`/v1/websites/${websiteId}/crawl/jobs/${jobId}`);
  return data.payload!;
}

/// GAP-08: the job's automatic post-crawl analyses (status, reason and finish time per module).
export async function getCrawlPostRuns(websiteId: string, jobId: string): Promise<CrawlPostRuns> {
  const { data } = await api.get<ApiResponse<CrawlPostRuns>>(`/v1/websites/${websiteId}/crawl/jobs/${jobId}/post-runs`);
  return data.payload!;
}

/// Paged history, newest first (pageSize 1-100).
export async function getCrawlHistory(websiteId: string, page = 1, pageSize = 10): Promise<CrawlHistoryPage> {
  const { data } = await api.get<ApiResponse<CrawlHistoryPage>>(`/v1/websites/${websiteId}/crawl/jobs`, { params: { page, pageSize } });
  return data.payload!;
}
