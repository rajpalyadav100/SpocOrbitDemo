// DG-ON-003: fixtures in the real BE-ON-003 shapes (PageFactsModels.cs). Imported by tests only; never by production components.
import type { CrawlHistoryPage } from '../../../types/crawl';
import type { ExtractionSummary, PageFactDetail, PageFactRow, PageFactsOverview } from '../../../types/pageFacts';

export const AUDIT = '22222222-2222-4222-8222-222222222222';
export const OLDER_AUDIT = '33333333-3333-4333-8333-333333333333';
export const PAGE_ID = '44444444-4444-4444-8444-444444444444';

export const history: CrawlHistoryPage = {
  items: [
    { jobId: AUDIT, requestedAt: '2026-11-12T09:24:00Z', startedAt: '2026-11-12T09:24:00Z', completedAt: '2026-11-12T10:00:00Z', pagesDiscovered: 2348, pagesCrawled: 2348, issuesFound: 10, status: 'Completed' },
    { jobId: OLDER_AUDIT, requestedAt: '2026-11-05T10:10:00Z', startedAt: '2026-11-05T10:11:00Z', completedAt: '2026-11-05T10:46:00Z', pagesDiscovered: 2000, pagesCrawled: 2000, issuesFound: 5, status: 'Completed' },
  ],
  page: 1, pageSize: 50, totalCount: 2, totalPages: 1, hasNext: false, hasPrevious: false,
};

export const summary: ExtractionSummary = {
  auditId: AUDIT, status: 'Completed', totalPages: 2348, extractedPages: 2155, partialPages: 68, failedPages: 57,
  pendingPages: 0, skippedPages: 68, htmlPages: 2223, totalImages: 8965, totalLinks: 13420, structuredDataPages: 326,
  coveragePercentage: 94.7,
};

const cp = (count: number, percentage: number) => ({ count, percentage });

export const overview: PageFactsOverview = {
  titles: cp(2348, 100), metaDescriptions: cp(2287, 97.4), canonicalUrls: cp(2286, 97.4), robotsDirectives: cp(2301, 98),
  headings: cp(2346, 99.9), languages: { en: 2286, hi: 42 }, viewports: cp(2341, 99.7), structuredData: cp(326, 13.9),
  openGraph: cp(1982, 84.4), hreflang: cp(54, 2.3),
};

export const row = (over: Partial<PageFactRow> = {}): PageFactRow => ({
  crawlPageId: PAGE_ID, url: 'https://demo.spocorbit.com/products', title: 'SpocOrbit Products | SEO, Crawl & Audit',
  metaDescription: 'Explore SpocOrbit products for SEO audit.', h1Count: 1, wordCount: 2106, imageCount: 18,
  internalLinks: 56, externalLinks: 14, extractionStatus: 'Completed', ...over,
});

export const pageList = (items: PageFactRow[] = [row()], totalCount = items.length) => ({
  items, page: 1, pageSize: 10, totalCount, totalPages: Math.max(1, Math.ceil(totalCount / 10)),
});

export const detail: PageFactDetail = {
  crawlPageId: PAGE_ID, auditId: AUDIT, url: 'https://demo.spocorbit.com/products', finalUrl: 'https://demo.spocorbit.com/products/',
  statusCode: 200, contentType: 'text/html', extractionStatus: 'Completed', extractionVersion: 'v1.0.0', contentHash: null,
  title: 'SpocOrbit Products', metaDescription: 'Explore products.', canonicalUrl: 'https://demo.spocorbit.com/products',
  robotsMeta: 'index,follow', xRobotsTag: null, language: 'en', viewport: 'width=device-width', wordCount: 2106,
  headings: [{ level: 1, text: 'Our products', order: 1, position: 10 }],
  images: [{ url: 'https://demo.spocorbit.com/a.png', alt: null, altMissing: true, width: 100, height: 50, loading: 'lazy' }],
  links: [{ url: 'https://demo.spocorbit.com/services', text: 'Services', type: 'internal', rel: '', nofollow: false }],
  structuredData: [{ format: 'json-ld', valid: true, types: ['Organization'], data: { '@type': 'Organization', name: 'SpocOrbit' } }],
  openGraph: { 'og:title': 'SpocOrbit Products' }, socialMetadata: null, hreflang: [{ hreflang: 'hi', url: 'https://demo.spocorbit.com/hi/products' }],
  responseHeaders: { 'content-type': 'text/html' }, errorCode: null, errorMessage: null, extractedAt: '2026-11-12T09:31:00Z',
};
