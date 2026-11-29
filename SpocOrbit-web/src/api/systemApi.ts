import { api } from './client';
import type {
  ApiResponse,
  MaintenanceSubscribeRequest,
  MaintenanceSubscribeResponse,
  SystemStatus,
} from '../types';

/** FE-MNT-001: anonymous status check; the backend keeps it reachable while maintenance is active. */
export async function getSystemStatus(): Promise<SystemStatus> {
  const { data } = await api.get<ApiResponse<SystemStatus>>('/v1/system/status');
  return data.payload!;
}

/** FE-MNT-001: registers an email for the "we're back" notification. The backend stores it and sends the email. */
export async function subscribeToMaintenanceNotification(email: string): Promise<MaintenanceSubscribeResponse> {
  const body: MaintenanceSubscribeRequest = { email };
  const { data } = await api.post<ApiResponse<MaintenanceSubscribeResponse>>('/v1/system/maintenance/subscribers', body);
  return { message: data.payload?.message ?? data.message ?? null };
}
