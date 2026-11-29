import { api } from './client';
import type { ApiResponse } from '../types';
import type { NotificationPreference, WeeklyReport, WeeklyReportDetail } from '../types/reports';

export async function getNotificationPreference(): Promise<NotificationPreference> {
  const { data } = await api.get<ApiResponse<NotificationPreference>>('/v1/notification-preferences');
  return data.payload!;
}

export async function updateNotificationPreference(pref: NotificationPreference): Promise<NotificationPreference> {
  const { data } = await api.put<ApiResponse<NotificationPreference>>('/v1/notification-preferences', pref);
  return data.payload!;
}

export async function getWeeklyReports(websiteId: string, limit = 20): Promise<WeeklyReport[]> {
  const { data } = await api.get<ApiResponse<WeeklyReport[]>>(`/v1/websites/${websiteId}/reports`, { params: { limit } });
  return data.payload!;
}

export async function getWeeklyReportDetail(reportId: string): Promise<WeeklyReportDetail> {
  const { data } = await api.get<ApiResponse<WeeklyReportDetail>>(`/v1/reports/${reportId}`);
  return data.payload!;
}
