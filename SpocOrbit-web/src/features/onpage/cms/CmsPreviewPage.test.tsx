import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, screen, waitFor } from '@testing-library/react';
import { CmsPreviewPage } from './CmsPreviewPage';
import { renderAt } from '../auditSchedule/testRender';
import { WID, access, preview, provider, site } from './cms.fixtures';

vi.mock('../../../api/websitesApi', () => ({ listWebsites: vi.fn() }));
vi.mock('../../../api/cmsApi', () => ({ listCmsProviders: vi.fn(), getCmsPreview: vi.fn(), validateCmsChanges: vi.fn(), createCmsPreview: vi.fn() }));

import { listWebsites } from '../../../api/websitesApi';
import { getCmsPreview, listCmsProviders, validateCmsChanges } from '../../../api/cmsApi';

const open = () => renderAt(<CmsPreviewPage />, '/on-page-seo/cms/preview/:previewId', `/on-page-seo/cms/preview/c1?websiteId=${WID}`);

describe('CmsPreviewPage', () => {
  beforeEach(() => {
    vi.mocked(listWebsites).mockReset().mockResolvedValue([site]);
    vi.mocked(listCmsProviders).mockReset().mockResolvedValue({ access, providers: [provider] });
    vi.mocked(getCmsPreview).mockReset();
    vi.mocked(validateCmsChanges).mockReset();
  });

  it('shows the conflict, the latest CMS value, and blocks validation and approval', async () => {
    const p = preview({ conflict: true });
    p.items[0].latestCmsValue = 'Changed in CMS';
    vi.mocked(getCmsPreview).mockResolvedValue(p);
    open();
    expect(await screen.findByText('Conflict Detected')).toBeInTheDocument();
    expect(screen.getByText('Changed in CMS')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Continue to Approval' })).toBeDisabled();
    expect(screen.getByRole('button', { name: 'Validate Changes' })).toBeDisabled();
    expect(screen.getByRole('button', { name: 'Refresh Preview' })).toBeEnabled();
  });

  it('allows continuing to approval only after validation passes', async () => {
    vi.mocked(getCmsPreview).mockResolvedValue(preview());
    vi.mocked(validateCmsChanges).mockResolvedValue({ valid: true, conflict: false, checks: [{ recommendationId: 'r1', check: 'ContentLength', status: 'Valid', message: null }] });
    open();
    const next = await screen.findByRole('button', { name: 'Continue to Approval' });
    expect(next).toBeDisabled();
    fireEvent.click(screen.getByRole('button', { name: 'Validate Changes' }));
    await waitFor(() => expect(next).toBeEnabled());
    expect(validateCmsChanges).toHaveBeenCalledWith(WID, { changeId: 'c1', previewVersion: 'v3' });
  });
});
