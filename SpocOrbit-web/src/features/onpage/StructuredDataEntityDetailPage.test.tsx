import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { StructuredDataEntityDetailPage } from './StructuredDataEntityDetailPage';
import { WID } from './crawlDiscovery.fixtures';
import * as pf from './pageFacts/pageFacts.fixtures';
import * as fx from './structuredData/structuredData.fixtures';

vi.mock('../../api/crawlApi', () => ({ getCrawlHistory: vi.fn() }));
vi.mock('../../api/structuredDataApi', () => ({ getStructuredDataEntity: vi.fn() }));
vi.mock('../fixes/lib/code', () => ({ copyText: vi.fn().mockResolvedValue('copied') }));

import { getCrawlHistory } from '../../api/crawlApi';
import { getStructuredDataEntity } from '../../api/structuredDataApi';
import { copyText } from '../fixes/lib/code';

const url = `/on-page-seo/structured-data/entities/${fx.ENTITY}?websiteId=${WID}&auditId=${pf.AUDIT}`;

function renderPage(path = url) {
  return render(
    <MemoryRouter initialEntries={[path]}>
      <Routes><Route path="/on-page-seo/structured-data/entities/:entityId" element={<StructuredDataEntityDetailPage />} /></Routes>
    </MemoryRouter>,
  );
}

describe('StructuredDataEntityDetailPage (FE-ON-009)', () => {
  beforeEach(() => {
    vi.mocked(getCrawlHistory).mockReset().mockResolvedValue(pf.history);
    vi.mocked(getStructuredDataEntity).mockReset().mockResolvedValue(fx.entityDetail());
    vi.mocked(copyText).mockClear();
  });

  it('shows parsing and validation separately, the summary, the JSON, and copies the JSON and the URL', async () => {
    renderPage();

    expect(await screen.findByRole('heading', { name: 'Wireless Headphones' })).toBeInTheDocument();
    expect(getStructuredDataEntity).toHaveBeenCalledWith(WID, pf.AUDIT, fx.ENTITY, expect.anything());
    const statuses = within(screen.getByRole('list', { name: 'Entity statuses' }));
    expect(statuses.getByText('Parsing Status')).toBeInTheDocument();
    expect(statuses.getByText('Validation Status')).toBeInTheDocument();
    expect(statuses.getByText('Rich-result Eligibility')).toBeInTheDocument();
    // GAP-02: the server's disclaimer is shown when present (the built-in text is only a fallback).
    expect(screen.getByText(fx.entityDetail().disclaimer)).toBeInTheDocument();
    expect(screen.getByText('SpocOrbit validator')).toBeInTheDocument(); // validation source
    expect(screen.getByText('The original source is not available for this entity.')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Copy JSON' }));
    await waitFor(() => expect(copyText).toHaveBeenCalledWith(JSON.stringify({ '@type': 'Product', name: 'Wireless Headphones' }, null, 2)));
    fireEvent.click(screen.getByRole('button', { name: 'Copy URL' }));
    await waitFor(() => expect(copyText).toHaveBeenLastCalledWith('https://demo.spocorbit.com/products/wireless-headphones'));
  });

  it('lists the backend property results and shows an unavailable value as such', async () => {
    renderPage();
    fireEvent.click(await screen.findByRole('tab', { name: 'Property Validation (2)' }));

    const table = within(screen.getByRole('table', { name: 'Property validation' }));
    expect(table.getByText('Recommended property missing')).toBeInTheDocument();
    expect(table.getByText('Wireless Headphones')).toBeInTheDocument();
    expect(table.getByText('Not available')).toBeInTheDocument();
  });

  it('shows an error with Retry when the entity cannot be loaded, and rejects an incomplete link', async () => {
    vi.mocked(getStructuredDataEntity).mockRejectedValue(new Error('boom'));
    const first = renderPage();
    expect(await screen.findByRole('button', { name: 'Retry' })).toBeInTheDocument();
    first.unmount();

    renderPage(`/on-page-seo/structured-data/entities/${fx.ENTITY}`);
    expect(await screen.findByText(/This entity link is incomplete/)).toBeInTheDocument();
  });
});
