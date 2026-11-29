// DG-ON-003 (FE-ON-003): hand-copied from SpocOrbit.Platform.Application/Models/PageFacts/PageFactsModels.cs.
// An "audit" is a crawl job (auditId = crawl job id). JSON is camelCase with string enums.

/** Page-level extraction status. */
export type ExtractionStatus = 'Pending' | 'Completed' | 'Failed' | 'Skipped';

/** Run-level status in the summary. */
export type ExtractionRunStatus = 'NotStarted' | 'InProgress' | 'Completed';

/** POST extractions (202). `NothingToExtract` = no eligible pages. */
export interface StartExtractionResponse {
  auditId: string;
  status: 'Queued' | 'NothingToExtract';
  totalPages: number;
  eligiblePages: number;
  message: string;
}

/** GET extractions/summary. All values are computed from persisted rows. */
export interface ExtractionSummary {
  auditId: string;
  status: ExtractionRunStatus;
  totalPages: number;
  /** Completed with title, meta description and H1 all present. */
  extractedPages: number;
  /** Completed but missing one of them (not a failure). */
  partialPages: number;
  failedPages: number;
  pendingPages: number;
  skippedPages: number;
  /** Completed pages. */
  htmlPages: number;
  totalImages: number;
  totalLinks: number;
  structuredDataPages: number;
  coveragePercentage: number;
}

export interface CountPercent { count: number; percentage: number }

/** GET page-facts/overview. Percentages are over completed pages. */
export interface PageFactsOverview {
  titles: CountPercent;
  metaDescriptions: CountPercent;
  canonicalUrls: CountPercent;
  robotsDirectives: CountPercent;
  headings: CountPercent;
  /** Language code -> pages. */
  languages: Record<string, number>;
  viewports: CountPercent;
  structuredData: CountPercent;
  openGraph: CountPercent;
  hreflang: CountPercent;
}

/** One row of GET page-facts */
export interface PageFactRow {
  crawlPageId: string;
  url: string;
  title: string | null;
  metaDescription: string | null;
  h1Count: number;
  wordCount: number;
  imageCount: number;
  internalLinks: number;
  externalLinks: number;
  extractionStatus: ExtractionStatus;
}

export type PageFactStatusFilter = 'Completed' | 'Failed' | 'Pending' | 'Skipped';
export type PageFactType = 'HTML' | 'NonHtml';
export type PageFactIssues = 'HasIssues' | 'NoIssues';
/** Allowed `sortBy` values. */
export type PageFactSortField = 'url' | 'title' | 'wordCount' | 'imageCount' | 'h1Count' | 'internalLinks' | 'externalLinks' | 'status';

export interface PageFactListParams {
  pageNumber: number;
  pageSize: number;
  search?: string;
  status?: PageFactStatusFilter;
  type?: PageFactType;
  issues?: PageFactIssues;
  sortBy?: PageFactSortField;
  sortDirection?: 'asc' | 'desc';
}

// ---- GET page-facts/{crawlPageId}: JSON collections are structured JSON (or null when absent) ----

export interface HeadingFact { level: number; text: string; order: number; position: number }
export interface ImageFact { url: string | null; alt: string | null; altMissing: boolean; width: number | null; height: number | null; loading: string | null }
export interface LinkFact { url: string; text: string; type: 'internal' | 'external'; rel: string; nofollow: boolean }
/** One JSON-LD block. `data` is absent when the block was too large (`truncated`). */
export interface StructuredDataFact { format: string; valid: boolean; types: string[]; data?: unknown; truncated?: boolean; error?: string }
export interface HreflangFact { hreflang: string; url: string }

export interface PageFactDetail {
  crawlPageId: string;
  auditId: string;
  url: string;
  finalUrl: string | null;
  statusCode: number | null;
  contentType: string | null;
  extractionStatus: ExtractionStatus;
  extractionVersion: string;
  contentHash: string | null;
  title: string | null;
  metaDescription: string | null;
  canonicalUrl: string | null;
  robotsMeta: string | null;
  xRobotsTag: string | null;
  language: string | null;
  viewport: string | null;
  wordCount: number | null;
  headings: HeadingFact[] | null;
  images: ImageFact[] | null;
  links: LinkFact[] | null;
  structuredData: StructuredDataFact[] | null;
  openGraph: Record<string, string> | null;
  socialMetadata: Record<string, string> | null;
  hreflang: HreflangFact[] | null;
  /** Allow-listed response headers only. */
  responseHeaders: Record<string, string> | null;
  errorCode: string | null;
  errorMessage: string | null;
  extractedAt: string | null;
}

// ---- GET page-facts/elements?type= ----

export type ElementType = 'headings' | 'images' | 'links' | 'structuredData' | 'response';

/**
 * One extracted element with its source page. The meaning of name/value/detail depends on the tab:
 * headings: "H2" / text / order; images: alt / url / "altMissing"; links: internal|external / url / anchor text;
 * structuredData: types / valid|invalid / error; response: header / value / null.
 */
export interface PageFactElement {
  crawlPageId: string;
  pageUrl: string;
  type: ElementType;
  name: string | null;
  value: string | null;
  detail: string | null;
}

export interface ElementListParams {
  pageNumber: number;
  pageSize: number;
  search?: string;
}
