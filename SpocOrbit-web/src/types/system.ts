/**
 * FE-MNT-001: system status and maintenance contracts. Hand-copied from the backend
 * (`SystemController`: GET /api/v1/system/status, POST /api/v1/system/maintenance/subscribers).
 */

/** The backend's maintenance window. Times are ISO-8601 UTC; `timeZone` is the IANA display zone (e.g. "Asia/Kolkata"). */
export interface MaintenanceInfo {
  active: boolean;
  startsAtUtc?: string | null;
  endsAtUtc?: string | null;
  timeZone?: string | null;
  message?: string | null;
}

export interface SystemStatus {
  maintenance: MaintenanceInfo;
  serverTimeUtc: string;
}

export interface MaintenanceSubscribeRequest {
  email: string;
}

/** The same generic confirmation for a new or an already-registered email (no subscriber enumeration). */
export interface MaintenanceSubscribeResponse {
  message?: string | null;
}
