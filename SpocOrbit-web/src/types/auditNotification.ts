// DG-ON-013 (FE-ON-013-F2): audit notification preferences and delivery history. Hand-copied from SpocOrbit.Platform:
// Models/AuditNotifications/AuditNotificationModels.cs and AuditNotificationsController. Preferences are the caller's own; history is OrgAdmin only.

export interface AnPreferences {
  emailEnabled: boolean;
  inAppEnabled: boolean;
  auditCompleted: boolean;
  auditPartial: boolean;
  auditFailed: boolean;
  newIssues: boolean;
  resolvedIssues: boolean;
  regressedIssues: boolean;
  scheduledRun: boolean;
  weeklySummary: boolean;
}

export interface AnHistoryItem {
  id: string;
  websiteId: string;
  userId: string;
  eventType: string;
  status: string;
  attempts: number;
  error: string | null;
  retryPending: boolean;
  sentAt: string | null;
  createdAt: string;
}

export interface AnHistoryParams {
  pageNumber: number;
  pageSize: number;
  status?: string;
}
