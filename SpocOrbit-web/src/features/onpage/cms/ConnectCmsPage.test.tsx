import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, screen, waitFor } from '@testing-library/react';
import { ConnectCmsPage } from './ConnectCmsPage';
import { renderAt } from '../auditSchedule/testRender';
import { WID, access, provider, site } from './cms.fixtures';

vi.mock('../../../api/websitesApi', () => ({ listWebsites: vi.fn() }));
vi.mock('../../../api/verificationApi', () => ({ newIdempotencyKey: vi.fn(() => 'test-key') }));
vi.mock('../../../api/cmsApi', () => ({ listCmsProviders: vi.fn(), createCmsConnection: vi.fn(), testCmsConnection: vi.fn(), deleteCmsConnection: vi.fn() }));

import { listWebsites } from '../../../api/websitesApi';
import { createCmsConnection, deleteCmsConnection, listCmsProviders, testCmsConnection } from '../../../api/cmsApi';

const open = () => renderAt(<ConnectCmsPage />, '/on-page-seo/cms/connect', `/on-page-seo/cms/connect?websiteId=${WID}`);

describe('ConnectCmsPage', () => {
  beforeEach(() => {
    vi.mocked(listWebsites).mockReset().mockResolvedValue([site]);
    vi.mocked(listCmsProviders).mockReset().mockResolvedValue({ access, providers: [provider, { ...provider, key: 'shop', name: 'Shopify', available: false, unavailableReason: 'Coming soon' }] });
    vi.mocked(createCmsConnection).mockReset().mockResolvedValue({ id: 'conn1' } as never);
    vi.mocked(testCmsConnection).mockReset().mockResolvedValue({ success: false, failure: 'AuthFailed', message: null, testedAt: '2026-11-12T09:00:00Z' });
    vi.mocked(deleteCmsConnection).mockReset().mockResolvedValue(undefined);
  });

  it('validates required fields, does not offer unavailable providers, and clears the secret after a failed test', async () => {
    open();
    expect(await screen.findByRole('button', { name: /Shopify/ })).toBeDisabled();
    fireEvent.click(screen.getByRole('button', { name: /WordPress/ }));
    fireEvent.click(screen.getByRole('button', { name: 'Continue' }));

    fireEvent.click(screen.getByRole('button', { name: 'Continue' }));
    expect(await screen.findByText('Connection name is required.')).toBeInTheDocument();
    expect(screen.getByText('Secret Key is required.')).toBeInTheDocument();

    fireEvent.change(screen.getByLabelText(/Connection Name/), { target: { value: 'My WordPress Site' } });
    fireEvent.change(screen.getByLabelText(/Secret Key/), { target: { value: 's3cret' } });
    fireEvent.click(screen.getByRole('button', { name: 'Continue' }));

    fireEvent.click(await screen.findByRole('button', { name: 'Test Connection' }));
    expect(await screen.findByText(/Authentication failed/)).toBeInTheDocument();
    expect(createCmsConnection).toHaveBeenCalledWith(
      { name: 'My WordPress Site', websiteId: WID, providerKey: 'wp', siteIdentifier: undefined, authMethod: 'app-password', credentials: { secret: 's3cret' } }, 'test-key',
    );
    await waitFor(() => expect(deleteCmsConnection).toHaveBeenCalledWith(WID, 'conn1'));
    expect(screen.getByRole('button', { name: 'Save Connection' })).toBeDisabled();

    fireEvent.click(screen.getByRole('button', { name: 'Back' }));
    expect(screen.getByLabelText(/Secret Key/)).toHaveValue('');
  });
});
