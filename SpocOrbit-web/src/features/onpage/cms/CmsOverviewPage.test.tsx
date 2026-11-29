import { describe, it, expect, vi, beforeEach } from 'vitest';
import { screen } from '@testing-library/react';
import { CmsOverviewPage } from './CmsOverviewPage';
import { renderAt } from '../auditSchedule/testRender';
import { WID, access, site } from './cms.fixtures';

vi.mock('../../../api/websitesApi', () => ({ listWebsites: vi.fn() }));
vi.mock('../../../api/cmsApi', () => ({ listCmsProviders: vi.fn(), listCmsChanges: vi.fn(), listCmsConnections: vi.fn() }));

import { listWebsites } from '../../../api/websitesApi';
import { listCmsChanges, listCmsConnections, listCmsProviders } from '../../../api/cmsApi';

const empty = { items: [], page: 1, pageSize: 5, totalCount: 0, totalPages: 0 };
const open = () => renderAt(<CmsOverviewPage />, '/on-page-seo/cms', `/on-page-seo/cms?websiteId=${WID}`);

describe('CmsOverviewPage', () => {
  beforeEach(() => {
    vi.mocked(listWebsites).mockReset().mockResolvedValue([site]);
    vi.mocked(listCmsProviders).mockReset();
    vi.mocked(listCmsChanges).mockReset().mockResolvedValue({ ...empty, summary: null });
    vi.mocked(listCmsConnections).mockReset().mockResolvedValue(empty);
  });

  it('shows the feature-unavailable state and requests nothing else when CMS is disabled', async () => {
    vi.mocked(listCmsProviders).mockResolvedValue({ access: { ...access, enabled: false }, providers: [] });
    open();
    expect(await screen.findByText('CMS integration is not available')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Go to Recommendations' })).toBeInTheDocument();
    expect(listCmsChanges).not.toHaveBeenCalled();
    expect(listCmsConnections).not.toHaveBeenCalled();
  });

  it('does not invent counts when the backend sends none, and hides Connect CMS without permission', async () => {
    vi.mocked(listCmsProviders).mockResolvedValue({ access: { ...access, canConnect: false }, providers: [] });
    open();
    expect(await screen.findByText('No CMS connections')).toBeInTheDocument();
    expect(screen.getAllByText('—')).toHaveLength(5);
    expect(screen.queryByRole('link', { name: 'Connect CMS' })).not.toBeInTheDocument();
  });
});
