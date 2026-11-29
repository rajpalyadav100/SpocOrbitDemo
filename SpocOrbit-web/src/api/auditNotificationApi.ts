import { api } from './client';
import { clean, paging } from './dateRange';
import type { ApiResponse, PagedResult } from '../types';
import type { AnHistoryItem, AnHistoryParams, AnPreferences } from '../types/auditNotification';

// DG-ON-013-F2: audit notification preferences (the caller's own) and delivery history (OrgAdmin) (BE-ON-013-F2: AuditNotificationsController).
const withSignal = (signal?: AbortSignal) => (signal ? { signal } : {});

export async function getAuditNotificationPreferences(signal?: AbortSignal): Promise<AnPreferences> {
  const { data } = await api.get<ApiResponse<AnPreferences>>('/v1/audit-notifications/preferences', withSignal(signal));
  return data.payload!;
}

export async function saveAuditNotificationPreferences(prefs: AnPreferences): Promise<AnPreferences> {
  const { data } = await api.put<ApiResponse<AnPreferences>>('/v1/audit-notifications/preferences', prefs);
  return data.payload!;
}

export async function listNotificationHistory(websiteId: string, p: AnHistoryParams, signal?: AbortSignal): Promise<PagedResult<AnHistoryItem>> {
  const { data } = await api.get<ApiResponse<PagedResult<AnHistoryItem>>>(`/v1/websites/${websiteId}/audit-notifications/history`, { params: clean(paging(p)), ...withSignal(signal) });
  return data.payload!;
}
