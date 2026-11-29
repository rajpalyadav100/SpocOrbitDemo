import { api } from './client';
import { clean, paging } from './dateRange';
import type { ApiResponse, PagedResult } from '../types';
import type { AsExecution, AsExecutionParams, AsListParams, AuditSchedule } from '../types/auditSchedule';

// DG-ON-013-F2: recurring audit schedules (BE-ON-013-F2: AuditSchedulesController). One schedule per website.
// GAP-09: read-only here. Schedules are written only through PUT crawl-settings (api/crawlSettingsApi.ts); the audit-schedules write routes are deprecated.
const base = (websiteId: string) => `/v1/websites/${websiteId}/audit-schedules`;

const withSignal = (signal?: AbortSignal) => (signal ? { signal } : {});

export async function listAuditSchedules(websiteId: string, p: AsListParams, signal?: AbortSignal): Promise<PagedResult<AuditSchedule>> {
  const { data } = await api.get<ApiResponse<PagedResult<AuditSchedule>>>(base(websiteId), { params: clean(paging(p)), ...withSignal(signal) });
  return data.payload!;
}

export async function getAuditSchedule(websiteId: string, scheduleId: string, signal?: AbortSignal): Promise<AuditSchedule> {
  const { data } = await api.get<ApiResponse<AuditSchedule>>(`${base(websiteId)}/${scheduleId}`, withSignal(signal));
  return data.payload!;
}

export async function listScheduleExecutions(websiteId: string, scheduleId: string, p: AsExecutionParams, signal?: AbortSignal): Promise<PagedResult<AsExecution>> {
  const { data } = await api.get<ApiResponse<PagedResult<AsExecution>>>(`${base(websiteId)}/${scheduleId}/executions`, { params: paging(p), ...withSignal(signal) });
  return data.payload!;
}
