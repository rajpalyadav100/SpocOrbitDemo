import { describe, it, expect, vi, beforeEach } from 'vitest';

vi.mock('./client', () => ({ api: { get: vi.fn(), post: vi.fn(), put: vi.fn() } }));

import { api } from './client';
import { getCrawlConfiguration, getCrawlHistory, getCrawlJob, getCrawlPostRuns, listCrawlJobs, saveCrawlConfiguration, startCrawl } from './crawlApi';

describe('crawlApi (DG-ON-001)', () => {
  beforeEach(() => {
    vi.mocked(api.get).mockReset();
    vi.mocked(api.post).mockReset();
  });

  it('listCrawlJobs unwraps the job list from the website route', async () => {
    vi.mocked(api.get).mockResolvedValue({ data: { payload: [{ id: 'j1' }] } });
    await expect(listCrawlJobs('w1')).resolves.toEqual([{ id: 'j1' }]);
    expect(api.get).toHaveBeenCalledWith('/v1/websites/w1/crawl/jobs');
  });

  it('startCrawl sends the Idempotency-Key header when a key is given', async () => {
    vi.mocked(api.post).mockResolvedValue({ data: { payload: { id: 'j2' } } });
    await expect(startCrawl('w1', 'key-1')).resolves.toEqual({ id: 'j2' });
    expect(api.post).toHaveBeenCalledWith('/v1/websites/w1/crawl/jobs', {}, { headers: { 'Idempotency-Key': 'key-1' } });
  });
});

describe('crawlApi (DG-ON-002)', () => {
  beforeEach(() => {
    vi.mocked(api.get).mockReset();
    vi.mocked(api.post).mockReset();
    vi.mocked(api.put).mockReset();
  });

  it('startCrawl sends the selected sources in the body', async () => {
    vi.mocked(api.post).mockResolvedValue({ data: { payload: { id: 'j3' } } });
    const sources = { homepage: true, sitemap: false, seedUrls: true };
    await startCrawl('w1', 'key-2', { sources });
    expect(api.post).toHaveBeenCalledWith('/v1/websites/w1/crawl/jobs', { sources }, { headers: { 'Idempotency-Key': 'key-2' } });
  });

  it('getCrawlConfiguration reads the website configurations route', async () => {
    vi.mocked(api.get).mockResolvedValue({ data: { payload: { configurationId: 'c1' } } });
    await expect(getCrawlConfiguration('w1')).resolves.toEqual({ configurationId: 'c1' });
    expect(api.get).toHaveBeenCalledWith('/v1/websites/w1/crawl/configurations');
  });

  it('saveCrawlConfiguration updates by id, or creates when the website has no saved configuration', async () => {
    vi.mocked(api.put).mockResolvedValue({ data: { payload: { configurationId: 'c1' } } });
    const body = { limits: { maxPages: 100, maxDepth: 3, timeLimitSeconds: 1800, maxPageSizeBytes: 5242880, maxConcurrency: 4, requestsPerHostSecond: 1 } };
    await saveCrawlConfiguration('w1', 'c1', body);
    expect(api.put).toHaveBeenLastCalledWith('/v1/websites/w1/crawl/configurations/c1', body);
    await saveCrawlConfiguration('w1', null, body);
    expect(api.put).toHaveBeenLastCalledWith('/v1/websites/w1/crawl/configurations', body);
  });

  it('getCrawlJob and getCrawlHistory use the job detail and paged history routes', async () => {
    vi.mocked(api.get).mockResolvedValue({ data: { payload: { jobId: 'j1' } } });
    await getCrawlJob('w1', 'j1');
    expect(api.get).toHaveBeenLastCalledWith('/v1/websites/w1/crawl/jobs/j1');
    await getCrawlHistory('w1', 1, 6);
    expect(api.get).toHaveBeenLastCalledWith('/v1/websites/w1/crawl/jobs', { params: { page: 1, pageSize: 6 } });
  });

  // GAP-08
  it('getCrawlPostRuns unwraps the post-crawl analyses from the job route', async () => {
    vi.mocked(api.get).mockResolvedValue({ data: { payload: { crawlJobId: 'j1', modules: [] } } });
    await expect(getCrawlPostRuns('w1', 'j1')).resolves.toEqual({ crawlJobId: 'j1', modules: [] });
    expect(api.get).toHaveBeenCalledWith('/v1/websites/w1/crawl/jobs/j1/post-runs');
  });
});
