// DG-ON-013 (FE-ON-013-F2): audit retention policy and cleanup. Hand-copied from SpocOrbit.Platform: Models/AuditRetention/AuditRetentionModels.cs
// and AuditRetentionController (OrgAdmin only).

export interface ArPolicy {
  id: string | null;
  websiteId: string | null;
  /** Website | Organization | PlanDefault. */
  source: string;
  snapshotRetentionDays: number;
  pageDataRetentionDays: number;
  comparisonRetentionDays: number;
  autoCleanupEnabled: boolean;
  /** Plan maximum in days; null = no plan limit (the backend still caps at 3650). */
  planMaxDays: number | null;
  minSnapshotDays: number;
  minPageDataDays: number;
  minComparisonDays: number;
  updatedAt: string | null;
  updatedBy: string | null;
}

export interface ArSaveRequest {
  snapshotRetentionDays: number;
  pageDataRetentionDays: number;
  comparisonRetentionDays: number;
  autoCleanupEnabled: boolean;
}

export interface ArCleanupRun {
  id: string;
  websiteId: string | null;
  /** Running | Completed | Failed. */
  status: string;
  attempts: number;
  startedAt: string;
  completedAt: string | null;
  pagesPurged: number;
  comparisonsDeleted: number;
  snapshotsArchived: number;
  error: string | null;
}

export interface ArCleanupStatus {
  autoCleanupEnabled: boolean;
  lastRun: ArCleanupRun | null;
  nextRunAt: string | null;
  eligiblePages: number;
  eligibleComparisons: number;
  eligibleSnapshots: number;
}

export interface ArHistoryParams {
  pageNumber: number;
  pageSize: number;
}
