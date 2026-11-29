import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, screen, waitFor } from '@testing-library/react';
import { CmsApprovalPage } from './CmsApprovalPage';
import { renderAt } from '../auditSchedule/testRender';
import { WID, access, preview, provider, site } from './cms.fixtures';

vi.mock('../../../api/websitesApi', () => ({ listWebsites: vi.fn() }));
vi.mock('../../../api/verificationApi', () => ({ newIdempotencyKey: vi.fn(() => 'test-key') }));
vi.mock('../../../api/cmsApi', () => ({ listCmsProviders: vi.fn(), getCmsPreview: vi.fn(), validateCmsChanges: vi.fn(), approveCmsChanges: vi.fn(), applyCmsChanges: vi.fn() }));

import { listWebsites } from '../../../api/websitesApi';
import { applyCmsChanges, approveCmsChanges, getCmsPreview, listCmsProviders, validateCmsChanges } from '../../../api/cmsApi';

const open = () => renderAt(<CmsApprovalPage />, '/on-page-seo/cms/changes/:changeId/approval', `/on-page-seo/cms/changes/c1/approval?websiteId=${WID}`);
const CONSENT = /I have reviewed the before-and-after changes/;

describe('CmsApprovalPage', () => {
  beforeEach(() => {
    vi.mocked(listWebsites).mockReset().mockResolvedValue([site]);
    vi.mocked(listCmsProviders).mockReset().mockResolvedValue({ access, providers: [provider] });
    vi.mocked(getCmsPreview).mockReset().mockResolvedValue(preview());
    vi.mocked(validateCmsChanges).mockReset().mockResolvedValue({ valid: true, conflict: false, checks: [] });
    vi.mocked(approveCmsChanges).mockReset().mockResolvedValue({ id: 'c1' } as never);
    vi.mocked(applyCmsChanges).mockReset().mockResolvedValue({ id: 'c1' } as never);
  });

  it('needs the confirmation checkbox, then approves the exact preview version once and applies', async () => {
    open();
    const approve = await screen.findByRole('button', { name: 'Approve Changes' });
    expect(approve).toBeDisabled();
    fireEvent.click(screen.getByLabelText(CONSENT));
    expect(approve).toBeEnabled();
    fireEvent.click(approve);
    fireEvent.click(approve);
    await waitFor(() => expect(applyCmsChanges).toHaveBeenCalledWith(WID, { changeId: 'c1' }, 'test-key'));
    expect(approveCmsChanges).toHaveBeenCalledTimes(1);
    expect(approveCmsChanges).toHaveBeenCalledWith(WID, { changeId: 'c1', previewVersion: 'v3', confirmed: true }, 'test-key');
    expect(await screen.findByText('navigated')).toBeInTheDocument();
  });

  it('keeps approval disabled for a conflicting preview even when confirmed', async () => {
    vi.mocked(getCmsPreview).mockResolvedValue(preview({ conflict: true }));
    open();
    fireEvent.click(await screen.findByLabelText(CONSENT));
    expect(screen.getByRole('button', { name: 'Approve Changes' })).toBeDisabled();
    expect(screen.getByText(/Conflict detected/)).toBeInTheDocument();
  });
});
