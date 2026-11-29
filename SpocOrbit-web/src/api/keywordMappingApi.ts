import { api } from './client';
import type { ApiResponse, PagedResult } from '../types';
import type {
  KmCandidate, KmCandidateDetail, KmCandidateListParams, KmEvidence, KmHistoryEntry, KmHistoryListParams, KmImpact, KmIntent, KmKeyword, KmKeywordMetrics,
  KmMapping, KmMappingDetail, KmMappingInput, KmMappingListParams, KmStatusResult, KmStatusUpdate, KmSummary, KmCandidateStatus, KmChangeType,
} from '../types/keywordMapping';

// FE-ON-010: Keyword Mapping & Cannibalization against the BE-ON-010 API:
//   /v1/websites/{websiteId}/keyword-mappings   (mappings, search, history, summary)
//   /v1/websites/{websiteId}/cannibalization    (candidates, evidence, status)
// The backend stores ONE ROW PER KEYWORD ASSIGNMENT; the screens work with one row per PAGE. This file is the only place that knows both shapes: it
// translates responses into the `Km*` view types and turns a whole-page save into the per-keyword calls. Nothing here changes website content, canonicals or pages.
// Not supported by the backend (so not called): CSV export, CSV import, mapping notes, history search/filters, listing pages that have no mapping yet.

const mappingsBase = (websiteId: string) => `/v1/websites/${websiteId}/keyword-mappings`;
const candidatesBase = (websiteId: string) => `/v1/websites/${websiteId}/cannibalization`;

const withSignal = (signal?: AbortSignal) => (signal ? { signal } : {});

/** Empty filter values are dropped so they are not sent as `search=`. This backend's paging parameter is `pageNumber`. */
const clean = <T extends object>(p: T): Partial<T> =>
  Object.fromEntries(Object.entries(p).filter(([, v]) => v !== undefined && v !== '')) as Partial<T>;

// ---- backend shapes (BE-ON-010) ----

interface BeMetrics {
  available: boolean;
  searchVolume: number | null;
  keywordDifficulty: number | null;
  currentPosition: number | null;
  rankingUrl: string | null;
}

interface BeKeywordRef {
  mappingId: string;
  keywordId: string;
  keyword: string;
  mappingType: 'Primary' | 'Secondary';
  searchIntent: string | null;
  metrics: BeMetrics;
}

interface BePageMapping {
  mappingId: string | null;
  pageUrl: string;
  primary: BeKeywordRef | null;
  secondary: BeKeywordRef[];
  searchIntent: string | null;
  updatedAt: string;
}

interface BeSummary {
  auditId: string | null;
  pagesAnalyzed: number;
  pagesMapped: number;
  totalKeywords: number;
  primaryKeywords: number;
  secondaryKeywords: number;
  cannibalizationCandidates: number;
  mappingStatusDistribution: Record<string, number>;
  candidatesByIntent: Record<string, number>;
  insights: Array<{ severity: string; text: string }>;
}

interface BeHistory {
  id: string;
  pageUrl: string;
  action: 'Created' | 'Updated' | 'Archived';
  previousKeyword: string | null;
  newKeyword: string | null;
  previousMappingType: string | null;
  newMappingType: string | null;
  changedBy: string | null;
  changedAt: string;
}

interface BeCandidate {
  id: string;
  keyword: string;
  competingPages: Array<{ url: string }>;
  searchIntent: string | null;
  contentSimilarity: number | null;
  impactLevel: string;
  status: string;
  detectionReason: string;
  limitations: string;
  firstDetectedAt: string;
  lastDetectedAt: string;
}

interface BeEvidence {
  signals: Array<{ code: string; detected: boolean; detail: string }>;
  pages: Array<{ url: string; mappingType: string; intent: string | null; title: string | null; h1: string | null; pageType: string | null; wordCount: number | null; canonicalUrl: string | null }>;
  pairs: Array<{ pageA: string; pageB: string; similarity: number | null }>;
  recommendations: Array<{ text: string }>;
}

// ---- translation ----

const percent = (fraction: number | null | undefined): number | null => (fraction === null || fraction === undefined ? null : Math.round(fraction * 1000) / 10);
const same = (a: string, b: string) => a.trim().toLowerCase() === b.trim().toLowerCase();

function toMapping(p: BePageMapping): KmMapping {
  return {
    id: p.mappingId,
    // The backend has no crawl-page id for a mapping; the page URL is unique per website and serves as the row key.
    crawlPageId: p.pageUrl,
    pageUrl: p.pageUrl,
    pageTitle: null,
    primaryKeyword: p.primary?.keyword ?? null,
    secondaryKeywords: (p.secondary ?? []).map((s) => s.keyword),
    intent: (p.searchIntent as KmIntent | null) ?? null,
    status: 'Mapped',
    updatedAt: p.updatedAt ?? null,
  };
}

/** Metrics exist only when an authorized provider supplied them; otherwise null so the UI says "Unavailable". */
function toMetrics(m: BeMetrics | undefined): KmKeywordMetrics | null {
  if (!m?.available) return null;
  return { searchVolume: m.searchVolume, difficulty: m.keywordDifficulty, rankingPosition: m.currentPosition, rankingUrl: m.rankingUrl };
}

const toDetail = (p: BePageMapping): KmMappingDetail => ({ ...toMapping(p), notes: null, primaryMetrics: toMetrics(p.primary?.metrics) });

function toCandidate(c: BeCandidate): KmCandidate {
  return {
    id: c.id,
    keyword: c.keyword,
    competingPages: c.competingPages?.length ?? 0,
    intent: (c.searchIntent as KmIntent | null) ?? null,
    similarity: percent(c.contentSimilarity),
    impact: (c.impactLevel as KmImpact | null) ?? null,
    status: c.status as KmCandidateStatus,
    firstDetectedAt: c.firstDetectedAt ?? null,
    lastDetectedAt: c.lastDetectedAt ?? null,
  };
}

const distribution = (d: Record<string, number> | undefined, labels: Record<string, string> = {}) =>
  Object.entries(d ?? {}).map(([key, count]) => ({ key, label: labels[key] ?? key, count }));

const emptyPage = <T>(pageNumber: number, pageSize: number): PagedResult<T> => ({ items: [], page: pageNumber, pageSize, totalCount: 0, totalPages: 0 });

// ---- summary ----

export async function getKeywordMappingSummary(websiteId: string, auditId: string, signal?: AbortSignal): Promise<KmSummary> {
  const { data } = await api.get<ApiResponse<BeSummary>>(`${mappingsBase(websiteId)}/summary`, { params: { auditId }, ...withSignal(signal) });
  const s = data.payload!;
  return {
    auditId: s.auditId ?? auditId,
    pagesAnalyzed: s.pagesAnalyzed,
    pagesMapped: s.pagesMapped,
    totalKeywords: s.totalKeywords,
    primaryKeywords: s.primaryKeywords,
    secondaryKeywords: s.secondaryKeywords,
    cannibalizationCandidates: s.cannibalizationCandidates,
    mappingStatus: distribution(s.mappingStatusDistribution, { NotMapped: 'Not Mapped' }),
    byIntent: distribution(s.candidatesByIntent),
    insights: (s.insights ?? []).map((i) => ({ level: i.severity, message: i.text })),
    evaluatedAt: null,
  };
}

// ---- mappings ----

export async function listKeywordMappings(websiteId: string, _auditId: string, p: KmMappingListParams, signal?: AbortSignal): Promise<PagedResult<KmMapping>> {
  // The backend lists mapped pages only, so "Not mapped" has nothing to show.
  if (p.status === 'NotMapped') return emptyPage(p.pageNumber, p.pageSize);
  const params = clean({ search: p.search, intent: p.intent, pageNumber: p.pageNumber, pageSize: p.pageSize });
  const { data } = await api.get<ApiResponse<PagedResult<BePageMapping>>>(mappingsBase(websiteId), { params, ...withSignal(signal) });
  const page = data.payload!;
  return { ...page, items: page.items.map(toMapping) };
}

async function getPage(websiteId: string, mappingId: string, signal?: AbortSignal): Promise<BePageMapping> {
  const { data } = await api.get<ApiResponse<BePageMapping>>(`${mappingsBase(websiteId)}/${mappingId}`, withSignal(signal));
  return data.payload!;
}

export async function getKeywordMapping(websiteId: string, _auditId: string, mappingId: string, signal?: AbortSignal): Promise<KmMappingDetail> {
  return toDetail(await getPage(websiteId, mappingId, signal));
}

/** Creates the page's primary keyword, then each secondary keyword. 409 = the page already has an active primary or that keyword. */
export async function createKeywordMapping(websiteId: string, _auditId: string, body: KmMappingInput): Promise<KmMappingDetail> {
  const intent = body.intent ?? undefined;
  const add = async (keyword: string, mappingType: 'Primary' | 'Secondary') => {
    const { data } = await api.post<ApiResponse<BePageMapping>>(mappingsBase(websiteId), { pageUrl: body.pageUrl, keyword, mappingType, searchIntent: intent });
    return data.payload!;
  };
  let page = await add(body.primaryKeyword, 'Primary');
  for (const k of body.secondaryKeywords) page = await add(k, 'Secondary');
  return toDetail(page);
}

/** Brings the page to the requested keywords: removes dropped secondaries, changes or adds the primary, then adds new secondaries (so a keyword moving between roles never collides). */
export async function updateKeywordMapping(websiteId: string, _auditId: string, mappingId: string, body: KmMappingInput): Promise<KmMappingDetail> {
  const page = await getPage(websiteId, mappingId);
  const wantedSecondary = body.secondaryKeywords;

  for (const s of page.secondary.filter((e) => !wantedSecondary.some((w) => same(w, e.keyword)))) {
    await api.delete(`${mappingsBase(websiteId)}/${s.mappingId}`);
  }

  const intent = body.intent ?? '';
  if (page.primary) {
    const keywordChanged = !same(page.primary.keyword, body.primaryKeyword);
    const intentChanged = (page.primary.searchIntent ?? '') !== intent;
    if (keywordChanged || intentChanged) {
      await api.put(`${mappingsBase(websiteId)}/${page.primary.mappingId}`, { ...(keywordChanged ? { keyword: body.primaryKeyword } : {}), searchIntent: intent });
    }
  } else {
    await api.post(mappingsBase(websiteId), { pageUrl: page.pageUrl, keyword: body.primaryKeyword, mappingType: 'Primary', searchIntent: body.intent ?? undefined });
  }

  for (const k of wantedSecondary.filter((w) => !page.secondary.some((e) => same(e.keyword, w)))) {
    await api.post(mappingsBase(websiteId), { pageUrl: page.pageUrl, keyword: k, mappingType: 'Secondary', searchIntent: body.intent ?? undefined });
  }

  return toDetail(await getPage(websiteId, page.primary?.mappingId ?? page.mappingId ?? mappingId));
}

/** Removes (archives) every keyword assigned to the page. The page and its content are not touched; each removal is recorded in the history. */
export async function deleteKeywordMapping(websiteId: string, _auditId: string, mappingId: string): Promise<void> {
  const page = await getPage(websiteId, mappingId);
  const ids = [page.primary?.mappingId, ...page.secondary.map((s) => s.mappingId)].filter((id): id is string => !!id);
  for (const id of ids.length > 0 ? ids : [mappingId]) await api.delete(`${mappingsBase(websiteId)}/${id}`);
}

/** Keyword suggestions from the organization's shared library. Metrics are never sent by this endpoint, so they read "Unavailable". */
export async function searchKeywords(websiteId: string, _auditId: string, q: string, signal?: AbortSignal): Promise<KmKeyword[]> {
  const { data } = await api.get<ApiResponse<Array<{ keyword: string }>>>(`${mappingsBase(websiteId)}/search`, { params: { q }, ...withSignal(signal) });
  return (data.payload ?? []).map((k) => ({ keyword: k.keyword, searchVolume: null, difficulty: null, rankingPosition: null, rankingUrl: null }));
}

// ---- cannibalization candidates ----

/** Candidates cover the whole website (the same population the summary counts), so the audit is not sent as a filter. */
export async function listKeywordCandidates(websiteId: string, _auditId: string, p: KmCandidateListParams, signal?: AbortSignal): Promise<PagedResult<KmCandidate>> {
  const { minSimilarity, maxSimilarity, ...rest } = p;
  const params = clean({
    ...rest,
    minSimilarity: minSimilarity === undefined ? undefined : minSimilarity / 100,
    maxSimilarity: maxSimilarity === undefined ? undefined : maxSimilarity / 100,
  });
  const { data } = await api.get<ApiResponse<PagedResult<BeCandidate>>>(candidatesBase(websiteId), { params, ...withSignal(signal) });
  const page = data.payload!;
  return { ...page, items: page.items.map(toCandidate) };
}

const maxSimilarityOf = (url: string, pairs: BeEvidence['pairs']): number | null => {
  const values = pairs.filter((x) => x.pageA === url || x.pageB === url).map((x) => x.similarity).filter((v): v is number => v !== null);
  return values.length > 0 ? percent(Math.max(...values)) : null;
};

export async function getKeywordCandidate(websiteId: string, _auditId: string, candidateId: string, signal?: AbortSignal): Promise<KmCandidateDetail> {
  const { data } = await api.get<ApiResponse<{ candidate: BeCandidate; evidence: BeEvidence }>>(`${candidatesBase(websiteId)}/${candidateId}`, withSignal(signal));
  const { candidate, evidence } = data.payload!;
  return {
    candidate: toCandidate(candidate),
    explanation: [candidate.detectionReason, candidate.limitations].filter(Boolean).join(' ') || null,
    competingPages: (evidence?.pages ?? []).map((p) => ({
      crawlPageId: p.url,
      url: p.url,
      mapping: p.mappingType === 'Secondary' ? 'Secondary' : 'Primary',
      wordCount: p.wordCount,
      similarity: maxSimilarityOf(p.url, evidence.pairs ?? []),
      rankingPosition: null,
    })),
    recommendations: (evidence?.recommendations ?? []).map((r) => r.text),
  };
}

/** Whether the backend could evaluate a signal at all (as opposed to evaluating it and finding nothing). */
function signalAvailable(code: string, detail: string, e: BeEvidence): boolean {
  if (code === 'CONTENT_OVERLAP') return (e.pairs ?? []).some((p) => p.similarity !== null);
  if (code === 'MULTIPLE_RANKING_URLS') return !detail.startsWith('No ranking data');
  if (code === 'SHARED_INTENT') return (e.pages ?? []).some((p) => !!p.intent);
  return true;
}

/** Signals and the content comparison. Kept separate from the detail so missing evidence never hides the candidate. */
export async function getKeywordCandidateEvidence(websiteId: string, _auditId: string, candidateId: string, signal?: AbortSignal): Promise<KmEvidence> {
  const { data } = await api.get<ApiResponse<BeEvidence>>(`${candidatesBase(websiteId)}/${candidateId}/evidence`, withSignal(signal));
  const e = data.payload!;
  const pages = e.pages ?? [];
  const sims = (e.pairs ?? []).map((p) => p.similarity).filter((v): v is number => v !== null);
  const row = (section: string, pick: (p: BeEvidence['pages'][number]) => string | number | null | undefined) =>
    ({ section, values: pages.map((p) => { const v = pick(p); return v === null || v === undefined || v === '' ? null : String(v); }) });
  return {
    signals: (e.signals ?? []).map((s) => ({ key: s.code, level: s.detected ? 'Warning' : 'Info', message: s.detail, available: signalAvailable(s.code, s.detail, e) })),
    comparison: pages.length === 0 ? null : {
      pages: pages.map((p) => p.url),
      rows: [
        row('Title', (p) => p.title), row('Heading (H1)', (p) => p.h1), row('Page type', (p) => p.pageType), row('Word count', (p) => p.wordCount),
        row('Search intent', (p) => p.intent), row('Canonical URL', (p) => p.canonicalUrl),
      ],
      similarity: sims.length > 0 ? percent(Math.max(...sims)) : null,
    },
  };
}

export async function updateKeywordCandidateStatus(websiteId: string, _auditId: string, candidateId: string, body: KmStatusUpdate): Promise<KmStatusResult> {
  const { data } = await api.patch<ApiResponse<{ candidateId: string; status: string }>>(`${candidatesBase(websiteId)}/${candidateId}/status`, body);
  return { candidateId: data.payload!.candidateId, status: data.payload!.status as KmCandidateStatus };
}

// ---- history ----

/** Newest first. Read-only. The backend history has no search, change-type, date or user filters, so only paging is sent. */
export async function listKeywordMappingHistory(websiteId: string, _auditId: string, p: KmHistoryListParams, signal?: AbortSignal): Promise<PagedResult<KmHistoryEntry>> {
  const { data } = await api.get<ApiResponse<PagedResult<BeHistory>>>(`${mappingsBase(websiteId)}/history`, {
    params: { pageNumber: p.pageNumber, pageSize: p.pageSize }, ...withSignal(signal),
  });
  const page = data.payload!;
  const items = page.items.map((h): KmHistoryEntry => {
    const prevSecondary = h.previousMappingType === 'Secondary' && h.previousKeyword ? [h.previousKeyword] : [];
    const newSecondary = h.newMappingType === 'Secondary' && h.newKeyword ? [h.newKeyword] : [];
    return {
      id: h.id,
      crawlPageId: null,
      pageUrl: h.pageUrl,
      previousPrimaryKeyword: h.previousMappingType === 'Primary' ? h.previousKeyword : null,
      newPrimaryKeyword: h.newMappingType === 'Primary' && h.action !== 'Archived' ? h.newKeyword : null,
      previousSecondaryKeywords: prevSecondary,
      newSecondaryKeywords: h.action === 'Archived' ? [] : newSecondary,
      changeType: (h.action === 'Archived' ? 'Removed' : h.action) as KmChangeType,
      changedBy: h.changedBy,
      changedAt: h.changedAt,
    };
  });
  return { ...page, items };
}
