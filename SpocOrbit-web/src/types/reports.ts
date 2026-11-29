export interface NotificationPreference {
  weeklyReportEnabled: boolean;
  criticalAlertsEnabled: boolean;
}

export interface WeeklyReport {
  id: string;
  websiteId: string;
  comparisonId: string | null;
  periodStart: string;
  periodEnd: string;
  newCount: number;
  resolvedCount: number;
  regressedCount: number;
  unchangedCount: number;
  hasCriticalIssues: boolean;
  summary: string;
  generatedAt: string;
}

export interface DeliveryStatus {
  userId: string;
  email: string;
  reportType: string;
  status: 'Pending' | 'Sent' | 'Failed';
  error: string | null;
  sentAt: string | null;
}

export interface WeeklyReportDetail {
  report: WeeklyReport;
  deliveries: DeliveryStatus[];
}
