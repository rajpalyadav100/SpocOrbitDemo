import { describe, it, expect, vi, beforeEach } from 'vitest';

vi.mock('./client', () => ({ api: { get: vi.fn(), post: vi.fn(), put: vi.fn(), patch: vi.fn(), delete: vi.fn() } }));

import { api } from './client';
import {
  createKeywordMapping, deleteKeywordMapping, getKeywordCandidate, getKeywordMappingSummary, listKeywordCandidates, listKeywordMappingHistory,
  listKeywordMappings, updateKeywordCandidateStatus, updateKeywordMapping,
} from './keywordMappingApi';

const W = 'w1';
const A = 'a1';
const MAPPINGS = `/v1/websites/${W}/keyword-mappings`;
const CANDIDATES = `/v1/websites/${W}/cannibalization`;

const ref = (mappingId: string, keyword: string, mappingType: 'Primary' | 'Secondary', searchIntent: string | null = null) => ({
  mappingId, keywordId: `k-${mappingId}`, keyword, mappingType, searchIntent,
  metrics: { available: false, searchVolume: null, keywordDifficulty: null, currentPosition: null, rankingUrl: null },
});

const page = (primary: ReturnType<typeof ref> | null, secondary: Array<ReturnType<typeof ref>> = []) => ({
  mappingId: primary?.mappingId ?? secondary[0]?.mappingId ?? null, pageUrl: 'https://e.com/a', primary, secondary, searchIntent: null, updatedAt: '2026-11-01T00:00:00Z',
});

describe('keywordMappingApi (FE-ON-010 against BE-ON-010)', () => {
  beforeEach(() => {
    for (const fn of [api.get, api.post, api.put, api.patch, api.delete]) vi.mocked(fn).mockReset();
  });

  it('reads the website-level summary with the audit as a query value and translates it', async () => {
    vi.mocked(api.get).mockResolvedValueOnce({
      data: {
        payload: {
          auditId: null, pagesAnalyzed: 10, pagesMapped: 4, totalKeywords: 6, primaryKeywords: 4, secondaryKeywords: 2, cannibalizationCandidates: 1,
          mappingStatusDistribution: { Mapped: 4, NotMapped: 6 }, candidatesByIntent: { Informational: 1 }, insights: [{ severity: 'Warning', text: 'One candidate.' }],
        },
      },
    });

    const s = await getKeywordMappingSummary(W, A);

    expect(api.get).toHaveBeenCalledWith(`${MAPPINGS}/summary`, { params: { auditId: A } });
    expect(s.auditId).toBe(A);
    expect(s.mappingStatus).toEqual([{ key: 'Mapped', label: 'Mapped', count: 4 }, { key: 'NotMapped', label: 'Not Mapped', count: 6 }]);
    expect(s.byIntent).toEqual([{ key: 'Informational', label: 'Informational', count: 1 }]);
    expect(s.insights).toEqual([{ level: 'Warning', message: 'One candidate.' }]);
  });

  it('lists one row per page and never asks the backend for unmapped pages', async () => {
    vi.mocked(api.get).mockResolvedValueOnce({
      data: { payload: { items: [page(ref('m1', 'seo audit', 'Primary'), [ref('m2', 'seo tool', 'Secondary')])], page: 1, pageSize: 10, totalCount: 1, totalPages: 1 } },
    });

    const result = await listKeywordMappings(W, A, { pageNumber: 1, pageSize: 10, search: '', intent: 'Commercial' });

    expect(api.get).toHaveBeenCalledWith(MAPPINGS, { params: { pageNumber: 1, pageSize: 10, intent: 'Commercial' } });
    expect(result.items[0]).toMatchObject({ id: 'm1', primaryKeyword: 'seo audit', secondaryKeywords: ['seo tool'], status: 'Mapped' });

    vi.mocked(api.get).mockClear();
    const none = await listKeywordMappings(W, A, { pageNumber: 2, pageSize: 10, status: 'NotMapped' });
    expect(api.get).not.toHaveBeenCalled();
    expect(none).toMatchObject({ items: [], page: 2, totalCount: 0 });
  });

  it('creates the primary keyword first and then each secondary keyword', async () => {
    vi.mocked(api.post).mockResolvedValue({ data: { payload: page(ref('m1', 'seo audit', 'Primary')) } });

    await createKeywordMapping(W, A, { pageUrl: 'https://e.com/a', primaryKeyword: 'seo audit', secondaryKeywords: ['seo tool'], intent: 'Informational' });

    expect(api.post).toHaveBeenNthCalledWith(1, MAPPINGS, { pageUrl: 'https://e.com/a', keyword: 'seo audit', mappingType: 'Primary', searchIntent: 'Informational' });
    expect(api.post).toHaveBeenNthCalledWith(2, MAPPINGS, { pageUrl: 'https://e.com/a', keyword: 'seo tool', mappingType: 'Secondary', searchIntent: 'Informational' });
  });

  it('updates a page by removing dropped secondaries, changing the primary and adding new secondaries', async () => {
    const before = page(ref('p', 'seo audit', 'Primary'), [ref('s1', 'old tool', 'Secondary')]);
    vi.mocked(api.get).mockResolvedValueOnce({ data: { payload: before } }).mockResolvedValueOnce({ data: { payload: before } });
    vi.mocked(api.delete).mockResolvedValue({ data: {} });
    vi.mocked(api.put).mockResolvedValue({ data: {} });
    vi.mocked(api.post).mockResolvedValue({ data: {} });

    await updateKeywordMapping(W, A, 'p', { pageUrl: 'https://e.com/a', primaryKeyword: 'site audit', secondaryKeywords: ['new tool'], intent: null });

    expect(api.delete).toHaveBeenCalledWith(`${MAPPINGS}/s1`);
    expect(api.put).toHaveBeenCalledWith(`${MAPPINGS}/p`, { keyword: 'site audit', searchIntent: '' });
    expect(api.post).toHaveBeenCalledWith(MAPPINGS, { pageUrl: 'https://e.com/a', keyword: 'new tool', mappingType: 'Secondary', searchIntent: undefined });
  });

  it('removes every keyword of the page', async () => {
    vi.mocked(api.get).mockResolvedValueOnce({ data: { payload: page(ref('p', 'seo audit', 'Primary'), [ref('s1', 'seo tool', 'Secondary')]) } });
    vi.mocked(api.delete).mockResolvedValue({ data: {} });

    await deleteKeywordMapping(W, A, 'p');

    expect(api.delete).toHaveBeenCalledWith(`${MAPPINGS}/p`);
    expect(api.delete).toHaveBeenCalledWith(`${MAPPINGS}/s1`);
  });

  it('sends similarity as a fraction and returns candidates in the list shape', async () => {
    vi.mocked(api.get).mockResolvedValueOnce({
      data: {
        payload: {
          items: [{
            id: 'c1', keyword: 'seo audit', competingPages: [{ url: 'u1' }, { url: 'u2' }], searchIntent: 'Informational', contentSimilarity: 0.923, impactLevel: 'High',
            status: 'Open', firstDetectedAt: 'f', lastDetectedAt: 'l',
          }],
          page: 1, pageSize: 25, totalCount: 1, totalPages: 1,
        },
      },
    });

    const result = await listKeywordCandidates(W, A, { pageNumber: 2, pageSize: 25, search: '', impact: 'High', minSimilarity: 80 });

    expect(api.get).toHaveBeenCalledWith(CANDIDATES, { params: { pageNumber: 2, pageSize: 25, impact: 'High', minSimilarity: 0.8 } });
    expect(result.items[0]).toMatchObject({ id: 'c1', competingPages: 2, similarity: 92.3, impact: 'High', intent: 'Informational' });
  });

  it('builds the candidate detail from the backend evidence without inventing ranking data', async () => {
    vi.mocked(api.get).mockResolvedValueOnce({
      data: {
        payload: {
          candidate: {
            id: 'c1', keyword: 'seo audit', competingPages: [], searchIntent: null, contentSimilarity: null, impactLevel: 'Low', status: 'Open',
            detectionReason: 'Two pages.', limitations: 'Heuristic.', firstDetectedAt: 'f', lastDetectedAt: 'l',
          },
          evidence: {
            pages: [{ url: 'u1', mappingType: 'Primary', wordCount: 100 }, { url: 'u2', mappingType: 'Secondary', wordCount: null }],
            pairs: [{ pageA: 'u1', pageB: 'u2', similarity: 0.5 }],
            recommendations: [{ text: 'Keep one page.' }],
          },
        },
      },
    });

    const d = await getKeywordCandidate(W, A, 'c1');

    expect(api.get).toHaveBeenCalledWith(`${CANDIDATES}/c1`, {});
    expect(d.explanation).toBe('Two pages. Heuristic.');
    expect(d.competingPages).toEqual([
      { crawlPageId: 'u1', url: 'u1', mapping: 'Primary', wordCount: 100, similarity: 50, rankingPosition: null },
      { crawlPageId: 'u2', url: 'u2', mapping: 'Secondary', wordCount: null, similarity: 50, rankingPosition: null },
    ]);
    expect(d.recommendations).toEqual(['Keep one page.']);
  });

  it('patches the candidate status and reads history newest first with paging only', async () => {
    vi.mocked(api.patch).mockResolvedValueOnce({ data: { payload: { candidateId: 'c1', status: 'Dismissed', reviewNotes: null } } });
    expect(await updateKeywordCandidateStatus(W, A, 'c1', { status: 'Dismissed' })).toEqual({ candidateId: 'c1', status: 'Dismissed' });
    expect(api.patch).toHaveBeenCalledWith(`${CANDIDATES}/c1/status`, { status: 'Dismissed' });

    vi.mocked(api.get).mockResolvedValueOnce({
      data: {
        payload: {
          items: [{
            id: 'h1', pageUrl: 'u', action: 'Archived', previousKeyword: 'seo audit', newKeyword: 'seo audit', previousMappingType: 'Primary',
            newMappingType: 'Primary', changedBy: 'u1', changedAt: 't',
          }],
          page: 1, pageSize: 10, totalCount: 1, totalPages: 1,
        },
      },
    });
    const history = await listKeywordMappingHistory(W, A, { pageNumber: 1, pageSize: 10, changeType: 'Removed' });
    expect(api.get).toHaveBeenCalledWith(`${MAPPINGS}/history`, { params: { pageNumber: 1, pageSize: 10 } });
    expect(history.items[0]).toMatchObject({ changeType: 'Removed', previousPrimaryKeyword: 'seo audit', newPrimaryKeyword: null });
  });
});
