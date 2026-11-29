import { describe, it, expect, vi, beforeEach } from 'vitest';
import { screen, within } from '@testing-library/react';
import { CmsResultsPage } from './CmsResultsPage';
import { renderAt } from '../auditSchedule/testRender';
import { WID, access, change, provider, site } from './cms.fixtures';

vi.mock('../../../api/websitesApi', () => ({ listWebsites: vi.fn() }));
vi.mock('../../../api/cmsApi', () => ({ listCmsProviders: vi.fn(), getCmsChange: vi.fn() }));

import { listWebsites } from '../../../api/websitesApi';
import { getCmsChange, listCmsProviders } from '../../../api/cmsApi';

const open = () => renderAt(<CmsResultsPage />, '/on-page-seo/cms/changes/:changeId/results', `/on-page-seo/cms/changes/c1/results?websiteId=${WID}`);

describe('CmsResultsPage', () => {
  beforeEach(() => {
    vi.mocked(listWebsites).mockReset().mockResolvedValue([site]);
    vi.mocked(listCmsProviders).mockReset().mockResolvedValue({ access, providers: [provider] });
    vi.mocked(getCmsChange).mockReset().mockResolvedValue(change());
  });

  it('shows a partial batch accurately: the failed change is Failed, with its reason, and its value is not shown as applied', async () => {
    open();
    expect(await screen.findByText(/Partially applied\./)).toBeInTheDocument();
    const rows = within(screen.getByRole('table', { name: 'Publishing results' })).getAllByRole('row');
    expect(within(rows[1]).getByText('Applied')).toBeInTheDocument();
    expect(within(rows[2]).getByText('Failed')).toBeInTheDocument();
    expect(screen.queryByText('Never written')).not.toBeInTheDocument();
    expect(screen.getByText('CMS rejected the update')).toBeInTheDocument();
    expect(screen.getByText('Check the CMS user role')).toBeInTheDocument();
  });

  it('offers rollback only when the backend supports it and the user may request it', async () => {
    const { unmount } = open();
    expect(await screen.findByRole('link', { name: 'Request Rollback' })).toBeInTheDocument();
    unmount();

    vi.mocked(getCmsChange).mockResolvedValue(change({ rollback: { ...change().rollback!, supported: false } }));
    open();
    await screen.findByRole('table', { name: 'Publishing results' });
    expect(screen.queryByRole('link', { name: 'Request Rollback' })).not.toBeInTheDocument();
  });
});
