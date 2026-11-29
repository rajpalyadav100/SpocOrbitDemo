import { api } from './client';
import type { ApiResponse, PagedResult } from '../types';
import type {
  ElementListParams, ElementType, ExtractionSummary, PageFactDetail, PageFactElement, PageFactListParams, PageFactRow,
  PageFactsOverview, StartExtractionResponse,
} from '../types/pageFacts';

// DG-ON-003: PageFactsController, nested under the website. An audit id is a crawl job id.
const base = (websiteId: string, auditId: string) => `/v1/websites/${websiteId}/audits/${auditId}`;

/// `idempotencyKey` is sent as `Idempotency-Key`. 409 = already queued, or the audit is not completed.
export async function startExtraction(websiteId: string, auditId: string, idempotencyKey?: string, retryFailedOnly = false): Promise<StartExtractionResponse> {
  const { data } = await api.post<ApiResponse<StartExtractionResponse>>(
    `${base(websiteId, auditId)}/extractions`,
    { retryFailedOnly },
    idempotencyKey ? { headers: { 'Idempotency-Key': idempotencyKey } } : undefined,
  );
  return data.payload!;
}

export async function getExtractionSummary(websiteId: string, auditId: string): Promise<ExtractionSummary> {
  const { data } = await api.get<ApiResponse<ExtractionSummary>>(`${base(websiteId, auditId)}/extractions/summary`);
  return data.payload!;
}

export async function getPageFactsOverview(websiteId: string, auditId: string): Promise<PageFactsOverview> {
  const { data } = await api.get<ApiResponse<PageFactsOverview>>(`${base(websiteId, auditId)}/page-facts/overview`);
  return data.payload!;
}

/// Empty filter values are dropped so they are not sent as `search=`.
export async function listPageFacts(websiteId: string, auditId: string, p: PageFactListParams): Promise<PagedResult<PageFactRow>> {
  const { data } = await api.get<ApiResponse<PagedResult<PageFactRow>>>(`${base(websiteId, auditId)}/page-facts`, {
    params: {
      pageNumber: p.pageNumber, pageSize: p.pageSize, search: p.search || undefined, status: p.status, type: p.type,
      issues: p.issues, sortBy: p.sortBy, sortDirection: p.sortBy ? p.sortDirection : undefined,
    },
  });
  return data.payload!;
}

export async function getPageFacts(websiteId: string, auditId: string, crawlPageId: string): Promise<PageFactDetail> {
  const { data } = await api.get<ApiResponse<PageFactDetail>>(`${base(websiteId, auditId)}/page-facts/${crawlPageId}`);
  return data.payload!;
}

/// Headings, images, links, structured data and response rows share one endpoint, selected by `type`.
export async function listPageFactElements(websiteId: string, auditId: string, type: ElementType, p: ElementListParams): Promise<PagedResult<PageFactElement>> {
  const { data } = await api.get<ApiResponse<PagedResult<PageFactElement>>>(`${base(websiteId, auditId)}/page-facts/elements`, {
    params: { type, pageNumber: p.pageNumber, pageSize: p.pageSize, search: p.search || undefined },
  });
  return data.payload!;
}
