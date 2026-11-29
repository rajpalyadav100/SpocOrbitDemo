// DG-ON-014 (FE, Flow 2): On-Page report exports (PDF / CSV), queue, history and secure download.
// Copied from the real backend contract (`Application/Models/OnPageReports/OnPageExportModels.cs`, `OnPageExportsController`). Edit this file and `api/onPageExportApi.ts` together with the backend.

import type { OprFormat } from './onPageReport';

export type OprExportStatus = 'Queued' | 'Processing' | 'Finalizing' | 'Completed' | 'Failed' | 'Cancelled' | 'Archived';

export interface OprExport {
  id: string;
  reportId: string;
  reportName: string;
  reportType: string;
  websiteId: string;
  auditRunId: string;
  format: OprFormat;
  /** Export jobs add Archived (file removed, record kept). */
  status: OprExportStatus;
  /** ExecutiveSummary (PDF) or a CSV dataset: IssuesAndPages, TechnicalIssues, Metadata, Content, Links, Sitemap, Performance, PageData. */
  dataset: string;
  name: string;
  attempts: number;
  progressPercent: number | null;
  requestedAt: string;
  startedAt: string | null;
  completedAt: string | null;
  /** After this the file cannot be downloaded (retention). */
  expiresAt: string | null;
  sizeBytes: number | null;
  requestedByName: string | null;
  error: string | null;
  /** Server-decided: Completed, file present, not expired, and the caller may download. */
  downloadAvailable: boolean;
  /** While pending: the average size of recent similar exports and a rough duration. */
  estimatedSizeBytes?: number | null;
  estimatedSeconds?: number | null;
}

export interface OprExportStatusInfo {
  id: string;
  status: OprExportStatus;
  progressPercent: number;
  requestedAt: string;
  startedAt: string | null;
  completedAt: string | null;
  sizeBytes: number | null;
  error: string | null;
  attempts: number;
  history: Array<{ status: OprExportStatus; at: string; note: string | null }>;
  estimatedSizeBytes?: number | null;
  estimatedSeconds?: number | null;
}

export interface OprExportListParams {
  pageNumber: number;
  pageSize: number;
  websiteId?: string;
  /** The history view also lists archived exports. */
  history?: boolean;
  search?: string;
  status?: string;
  format?: string;
  rangeDays?: number;
  sortBy?: string;
  sortDirection?: 'asc' | 'desc';
}
