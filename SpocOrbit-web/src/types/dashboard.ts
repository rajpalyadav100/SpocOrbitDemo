// FE-DASH-001: view-model types for the main dashboard. The repo has no BE-DASH-001 contract yet, so
// each widget is built from an existing module API and these shapes are what the widgets render.
// Every number that can be unknown is `number | null`: null means "unavailable" and is never drawn as 0.

export type DashboardRange = 7 | 30 | 90;

export type WidgetStatus = 'loading' | 'ready' | 'error' | 'forbidden' | 'upgrade';

export interface WidgetState<T> {
  status: WidgetStatus;
  data: T | null;
  error: string | null;
}

export interface DashboardActivityItem {
  id: string;
  kind: 'scan-completed' | 'scan-failed' | 'scan-started';
  text: string;
  at: string;
}

export interface DashboardScans {
  /** Scans requested in the last 7 days across the organization's websites. */
  weeklyScans: number;
  recent: DashboardActivityItem[];
}

export interface DashboardWebsiteHealth {
  websiteId: string;
  /** null = no eligible scan or score. */
  score: number | null;
  lastScanAt: string | null;
}

export interface DashboardTrendPoint {
  date: string;
  total: number;
}

