// DG-ON-015 (FE-ON-015): CMS change application. These are the UI-facing shapes; `src/api/cmsMappers.ts` maps the BE-ON-015 backend contract
// (`/v1/websites/{websiteId}/cms/...`, SpocOrbit.Platform.Application/Models/Cms) onto them. Statuses and capabilities come from the backend. Role-based
// gating of the admin actions mirrors the backend policies (OrgAdmin) and is only a convenience: the server enforces every permission.

export interface CmsAccess {
  enabled: boolean;
  canConnect: boolean;
  canManage: boolean;
  canApprove: boolean;
  canPublish: boolean;
  canViewAudit: boolean;
  canRollback: boolean;
}

export interface CmsCredentialField { key: string; label: string; secret: boolean; hint?: string }

export interface CmsProvider {
  key: string;
  name: string;
  description: string;
  logoUrl: string | null;
  available: boolean;
  unavailableReason: string | null;
  supportedOperations: string[];
  authMethods: Array<{ key: string; label: string }>;
  requiresSiteIdentifier: boolean;
  credentialFields: CmsCredentialField[];
}

export interface CmsProvidersResult { access: CmsAccess; providers: CmsProvider[] }

export type CmsConnectionStatus = 'Connected' | 'NotConnected' | 'Disabled' | 'Error';

export interface CmsConnection {
  id: string;
  websiteId: string;
  name: string;
  providerKey: string;
  providerName: string;
  status: CmsConnectionStatus;
  siteIdentifier: string | null;
  authMethod: string | null;
  /** The backend never returns credentials or references, so this is always null. */
  maskedCredential: string | null;
  supportedOperations: string[];
  supportedFields: string[];
  lastTestedAt: string | null;
  lastSuccessAt: string | null;
  lastTestResult: string | null;
  createdAt: string;
  createdBy: string | null;
  updatedAt: string | null;
}

export interface CmsPagedParams { pageNumber: number; pageSize: number }

export interface CmsConnectionListParams extends CmsPagedParams {
  websiteId?: string;
  providerKey?: string;
  status?: string;
  search?: string;
}

export interface CmsConnectionInput {
  name: string;
  websiteId: string;
  providerKey: string;
  siteIdentifier?: string;
  authMethod: string;
  /**
   * `credentialRef` only: the NAME of a credential held in the server's secret store (user-secrets, environment or Key Vault). The CMS secret itself
   * is never entered in the UI, sent to the API, kept in state, or put in a URL, storage or log.
   */
  credentials: Record<string, string>;
}

export interface CmsConnectionUpdate { name: string; siteIdentifier?: string }

export type CmsTestFailure = 'AuthFailed' | 'PermissionDenied' | 'ProviderUnavailable' | 'Unknown';

export interface CmsTestResult { success: boolean; failure: CmsTestFailure | null; message: string | null; testedAt: string }

export type CmsChangeStatus =
  | 'Pending' | 'Approved' | 'Queued' | 'Processing' | 'Applied' | 'PartiallyApplied' | 'Failed' | 'ConflictDetected' | 'RolledBack';

export interface CmsSummary { connected: number; pending: number; applied: number; failed: number; rollbacks: number }

export interface CmsChange {
  id: string;
  websiteId: string;
  connectionId: string;
  providerName: string;
  pageUrl: string;
  recommendationTitle: string;
  changeType: string;
  status: CmsChangeStatus;
  requestedBy: string;
  updatedAt: string;
}

export interface CmsChangeListParams extends CmsPagedParams { websiteId?: string; status?: string }

/** Page of changes plus the backend's overall counts (null when the backend does not send them). */
export interface CmsChangesResult {
  items: CmsChange[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
  summary: CmsSummary | null;
}

export interface CmsRecommendation {
  id: string;
  pageUrl: string;
  title: string;
  type: string;
  priority: string;
  currentValue: string | null;
  proposedValue: string | null;
  compatible: boolean;
  ineligibleReason: string | null;
  status: string;
}

export interface CmsRecommendationParams extends CmsPagedParams {
  websiteId: string;
  connectionId?: string;
  type?: string;
  priority?: string;
  status?: string;
  compatibility?: string;
  search?: string;
}

export interface CmsPreviewRequest { websiteId: string; connectionId: string; recommendationIds: string[] }

export type CmsCheckStatus = 'Valid' | 'Warning' | 'Invalid' | 'ConflictDetected' | 'Unsupported';

export interface CmsPreviewItem {
  recommendationId: string;
  pageUrl: string;
  fieldName: string;
  recommendationType: string;
  before: string | null;
  proposed: string | null;
  validation: CmsCheckStatus;
  validationMessage: string | null;
  compatibility: string;
  /** Filled when the CMS value changed since the recommendation was generated. */
  latestCmsValue: string | null;
}

export interface CmsPreview {
  previewId: string;
  changeId: string;
  /** The exact version approval must reference. */
  version: string;
  providerName: string;
  websiteId: string;
  connectionId: string;
  generatedAt: string;
  validUntil: string | null;
  stale: boolean;
  conflict: boolean;
  items: CmsPreviewItem[];
}

/** `changeId` and `previewVersion` can each hold several comma-separated values (one per field change of the preview, in the same order). */
export interface CmsValidateRequest { changeId: string; previewVersion: string }

export interface CmsValidationCheck { recommendationId: string | null; check: string; status: CmsCheckStatus; message: string | null }

export interface CmsValidation { valid: boolean; conflict: boolean; checks: CmsValidationCheck[] }

export interface CmsApproveRequest { changeId: string; previewVersion: string; confirmed: true }

export interface CmsApplyRequest { changeId: string }

export type CmsItemStatus = 'Pending' | 'Applied' | 'Failed' | 'Conflict' | 'Skipped' | 'RolledBack';

export interface CmsChangeItem {
  id: string;
  pageUrl: string;
  fieldName: string;
  recommendationTitle: string;
  previousValue: string | null;
  appliedValue: string | null;
  status: CmsItemStatus;
  cmsResponse: string | null;
  appliedAt: string | null;
  updatedAt: string | null;
  failureReason: string | null;
  failedField: string | null;
  retryAvailable: boolean;
  nextAction: string | null;
}

export interface CmsRollbackResult { status: string; cmsResponse: string | null; rolledBackAt: string | null; restoredValue: string | null; failureReason: string | null }

export interface CmsRollbackInfo {
  supported: boolean;
  permitted: boolean;
  conflict: boolean;
  conflictReason: string | null;
  pageUrl: string;
  originalValue: string | null;
  currentValue: string | null;
  rollbackValue: string | null;
  result: CmsRollbackResult | null;
}

export interface CmsChangeDetail extends CmsChange {
  providerName: string;
  approvedBy: string | null;
  approvedAt: string | null;
  items: CmsChangeItem[];
  rollback: CmsRollbackInfo | null;
}

export interface CmsPublishStatus {
  changeId: string;
  status: CmsChangeStatus;
  providerName: string;
  approvedBy: string | null;
  approvedAt: string | null;
  /** Null when the backend does not report it; the UI then shows "—" and no bar. */
  total: number | null;
  completed: number | null;
  failed: number | null;
  remaining: number | null;
  percent: number | null;
  updatedAt: string | null;
  items: CmsChangeItem[];
}

/** The backend filters by one exact action and one change id; it has no provider, result, date or text filter. */
export interface CmsAuditParams extends CmsPagedParams {
  websiteId: string;
  action?: string;
  /** One change id, or several comma-separated ones (the UI groups the field changes of one preview). */
  changeId?: string;
}

export interface CmsAuditEntry {
  id: string;
  timestamp: string;
  user: string;
  action: string;
  status: string;
  changeId: string | null;
  recommendation: string | null;
  before: string | null;
  after: string | null;
  cmsResponse: string | null;
  result: string | null;
}
