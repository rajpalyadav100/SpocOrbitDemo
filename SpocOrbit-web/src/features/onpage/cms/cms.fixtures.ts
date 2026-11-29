import type { CmsAccess, CmsChangeDetail, CmsPreview, CmsProvider } from '../../../types/cms';
import type { Website } from '../../../types/website';

export const WID = '11111111-1111-4111-8111-111111111111';

export const site: Website = {
  id: WID, name: 'demo.spocorbit.com', url: 'https://demo.spocorbit.com', status: 'Active', verificationStatus: 'Verified', renderMode: 'Http',
  createdAt: '2026-01-01T00:00:00Z', updatedAt: '2026-01-01T00:00:00Z',
};

export const access: CmsAccess = { enabled: true, canConnect: true, canManage: true, canApprove: true, canPublish: true, canViewAudit: true, canRollback: true };

export const provider: CmsProvider = {
  key: 'wp', name: 'WordPress', description: 'REST API', logoUrl: null, available: true, unavailableReason: null, supportedOperations: ['PageTitle'],
  authMethods: [{ key: 'app-password', label: 'Application Password' }], requiresSiteIdentifier: false,
  credentialFields: [{ key: 'secret', label: 'Secret Key', secret: true }],
};

export const preview = (over: Partial<CmsPreview> = {}): CmsPreview => ({
  previewId: 'c1', changeId: 'c1', version: 'v3', providerName: 'WordPress', websiteId: WID, connectionId: 'conn1',
  generatedAt: '2026-11-12T09:00:00Z', validUntil: null, stale: false, conflict: false,
  items: [{
    recommendationId: 'r1', pageUrl: 'https://demo.spocorbit.com/about-us', fieldName: 'PageTitle', recommendationType: 'PageTitle',
    before: 'About Us | Demo Company', proposed: 'About Us - Expert SEO Services | Demo Company', validation: 'Valid', validationMessage: null, compatibility: 'Compatible', latestCmsValue: null,
  }],
  ...over,
});

export const change = (over: Partial<CmsChangeDetail> = {}): CmsChangeDetail => ({
  id: 'c1', websiteId: WID, connectionId: 'conn1', providerName: 'WordPress', pageUrl: 'https://demo.spocorbit.com/about-us', recommendationTitle: 'Update page title',
  changeType: 'PageTitle', status: 'PartiallyApplied', requestedBy: 'John Doe', updatedAt: '2026-11-12T10:00:00Z', approvedBy: 'John Doe', approvedAt: '2026-11-12T09:30:00Z',
  items: [
    { id: 'i1', pageUrl: 'https://demo.spocorbit.com/about-us', fieldName: 'PageTitle', recommendationTitle: 'Update page title', previousValue: 'Old title', appliedValue: 'New title', status: 'Applied', cmsResponse: '200 OK', appliedAt: '2026-11-12T10:00:00Z', updatedAt: null, failureReason: null, failedField: null, retryAvailable: false, nextAction: null },
    { id: 'i2', pageUrl: 'https://demo.spocorbit.com/services', fieldName: 'MetaDescription', recommendationTitle: 'Add meta description', previousValue: 'Old desc', appliedValue: 'Never written', status: 'Failed', cmsResponse: '403 Forbidden', appliedAt: null, updatedAt: null, failureReason: 'CMS rejected the update', failedField: 'MetaDescription', retryAvailable: false, nextAction: 'Check the CMS user role' },
  ],
  rollback: { supported: true, permitted: true, conflict: false, conflictReason: null, pageUrl: 'https://demo.spocorbit.com/about-us', originalValue: 'Old title', currentValue: 'New title', rollbackValue: 'Old title', result: null },
  ...over,
});
