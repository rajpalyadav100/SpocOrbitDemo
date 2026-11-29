// DG-ON-013 (FE-ON-013-F2): audit schedules. Hand-copied from SpocOrbit.Platform: Models/AuditSchedule/AuditScheduleModels.cs and AuditSchedulesController.
// One schedule per website; Daily, Weekly or Monthly (GAP-30). Change these together with `api/auditScheduleApi.ts`.

export type AsFrequency = 'Daily' | 'Weekly' | 'Monthly';
export type AsScope = 'All' | 'Selected';
export type AsStatus = 'Active' | 'Disabled';

export interface AuditSchedule {
  id: string;
  websiteId: string;
  websiteName: string | null;
  name: string;
  frequency: AsFrequency;
  enabled: boolean;
  status: AsStatus;
  timezone: string;
  /** 0 = Sunday .. 6 = Saturday; set for Weekly. */
  dayOfWeek: number | null;
  /** GAP-30: 1 .. 28; set for Monthly. */
  dayOfMonth?: number | null;
  /** HH:mm in `timezone`. */
  timeOfDay: string | null;
  pageScope: AsScope;
  selectedPages: string[];
  nextRunAt: string | null;
  lastRunAt: string | null;
  /** Success | Skipped | Failed. */
  lastRunStatus: string | null;
  lastError: string | null;
  lastJobId: string | null;
  consecutiveFailures: number;
  planPageLimit: number | null;
  estimatedPages: number | null;
  createdBy: string | null;
  createdAt: string;
}

export interface AsListParams {
  pageNumber: number;
  pageSize: number;
  status?: string;
}

export interface AsExecution {
  jobId: string;
  status: string;
  requestedAt: string;
  startedAt: string | null;
  completedAt: string | null;
  pagesCrawled: number;
  error: string | null;
  snapshotId: string | null;
}

export interface AsExecutionParams {
  pageNumber: number;
  pageSize: number;
}
