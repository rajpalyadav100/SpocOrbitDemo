// FE-ON-010: fixtures in the ASSUMED BE-ON-010 shapes (types/keywordMapping.ts). Imported by tests only.
import type { KmCandidate, KmCandidateDetail, KmEvidence, KmHistoryEntry, KmMapping, KmSummary } from '../../../types/keywordMapping';
import { AUDIT } from '../pageFacts/pageFacts.fixtures';

export { paged } from '../metadata/metadata.fixtures';

export const CANDIDATE = '77777777-7777-4777-8777-777777777777';
export const CPAGE = '55555555-5555-4555-8555-555555555555';
export const CPAGE2 = '66666666-6666-4666-8666-666666666666';

export const summary = (over: Partial<KmSummary> = {}): KmSummary => ({
  auditId: AUDIT, pagesAnalyzed: 10248, pagesMapped: 1842, totalKeywords: 2357, primaryKeywords: 1402, secondaryKeywords: 955, cannibalizationCandidates: 28,
  mappingStatus: [{ key: 'Mapped', label: 'Mapped', count: 1842 }, { key: 'NotMapped', label: 'Not Mapped', count: 8406 }],
  byIntent: [{ key: 'Informational', label: 'Informational', count: 12 }, { key: 'Transactional', label: 'Transactional', count: 7 }],
  insights: [{ level: 'Success', message: '1,842 pages have target keyword mappings.' }, { level: 'Warning', message: '28 keyword cannibalization candidates detected.' }],
  evaluatedAt: '2026-11-12T09:24:00Z',
  ...over,
});

export const mapping = (over: Partial<KmMapping> = {}): KmMapping => ({
  id: 'm1', crawlPageId: CPAGE, pageUrl: 'https://demo.spocorbit.com/products/', pageTitle: 'Products', primaryKeyword: 'seo software',
  secondaryKeywords: ['seo platform', 'seo monitoring'], intent: 'Commercial', status: 'Mapped', updatedAt: '2026-11-12T09:20:00Z',
  ...over,
});

export const candidate = (over: Partial<KmCandidate> = {}): KmCandidate => ({
  id: CANDIDATE, keyword: 'seo audit', competingPages: 2, intent: 'Informational', similarity: 92, impact: 'High', status: 'Open',
  firstDetectedAt: '2026-11-10T09:00:00Z', lastDetectedAt: '2026-11-12T09:24:00Z',
  ...over,
});

export const candidateDetail = (over: Partial<KmCandidateDetail> = {}): KmCandidateDetail => ({
  candidate: candidate(),
  explanation: 'Multiple pages target the same keyword "seo audit" and have high content similarity.',
  competingPages: [
    { crawlPageId: CPAGE, url: 'https://demo.spocorbit.com/', mapping: 'Primary', wordCount: 2160, similarity: 92, rankingPosition: null },
    { crawlPageId: CPAGE2, url: 'https://demo.spocorbit.com/blog/seo-audit-guide/', mapping: 'Primary', wordCount: 2320, similarity: 92, rankingPosition: 8 },
  ],
  recommendations: ['Keep one page as the primary target for "seo audit".', 'Differentiate the other page with a related keyword.'],
  ...over,
});

export const evidence = (over: Partial<KmEvidence> = {}): KmEvidence => ({
  signals: [
    { key: 'same-primary', level: 'Success', message: 'Both pages are mapped to the same primary keyword.', available: true },
    { key: 'ranking', level: 'Info', message: 'Ranking data was not provided.', available: false },
  ],
  comparison: {
    pages: ['https://demo.spocorbit.com/', 'https://demo.spocorbit.com/blog/seo-audit-guide/'],
    rows: [{ section: 'Title (H1)', values: ['SEO Audit Tool', 'SEO Audit Guide'] }, { section: 'Meta title', values: ['SEO Audit - Free Tool', null] }],
    similarity: 92,
  },
  ...over,
});

export const historyEntry = (over: Partial<KmHistoryEntry> = {}): KmHistoryEntry => ({
  id: 'h1', crawlPageId: CPAGE, pageUrl: 'https://demo.spocorbit.com/products/', previousPrimaryKeyword: 'seo tools', newPrimaryKeyword: 'seo software',
  previousSecondaryKeywords: [], newSecondaryKeywords: ['seo platform'], changeType: 'Updated', changedBy: 'rajpal', changedAt: '2026-11-12T09:20:00Z',
  ...over,
});
