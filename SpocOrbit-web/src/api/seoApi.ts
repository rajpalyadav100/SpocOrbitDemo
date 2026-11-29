import { api } from './client';
import type { ApiResponse } from '../types';
import type { SeoFinding, SeoFindingsResponse, SeoFilters, FindingStatus, SeoCopySuggestion, SeoOverview } from '../types/seo';

/// DG-ON-001: one call for the On-Page SEO overview (summary counts, top issues/pages, recent issues).
export async function getSeoOverview(websiteId: string): Promise<SeoOverview> {
  const { data } = await api.get<ApiResponse<SeoOverview>>(`/v1/websites/${websiteId}/seo/overview`);
  return data.payload!;
}

export async function getSeoFindings(websiteId: string, filters: SeoFilters = {}): Promise<SeoFindingsResponse> {
  const { data } = await api.get<ApiResponse<SeoFindingsResponse>>(`/v1/websites/${websiteId}/seo/findings`, {
    params: filters,
  });
  return data.payload!;
}

/// GAP-18: sets the unified issue status of a finding (Open, InReview, Accepted, Ignored, Fixed); it shows the same in Issue Lifecycle.
/// Resolved answers 409 (only a passed verification resolves). Re-opens automatically if the crawler detects the same issue again on a later scan.
export async function updateSeoFindingStatus(
  websiteId: string,
  findingId: string,
  status: FindingStatus,
): Promise<SeoFinding> {
  const { data } = await api.patch<ApiResponse<SeoFinding>>(
    `/v1/websites/${websiteId}/seo/findings/${findingId}/status`,
    { status },
  );
  return data.payload!;
}

/// Asks the AI copy assistant for a page-specific title/meta description, based on the
/// finding's live page content (not a generic rule-level tip).
export async function generateSeoCopySuggestion(
  websiteId: string,
  findingId: string,
): Promise<SeoCopySuggestion> {
  const { data } = await api.post<ApiResponse<SeoCopySuggestion>>(
    `/v1/websites/${websiteId}/seo/findings/${findingId}/suggestion`,
  );
  return data.payload!;
}
