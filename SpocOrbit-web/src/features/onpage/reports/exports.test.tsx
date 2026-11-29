import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { ExportDialog } from './ExportDialog';
import { DownloadDialog } from './DownloadDialog';
import type { OprExport } from '../../../types/onPageExport';

vi.mock('../../../api/onPageExportApi', () => ({ createOnPageExport: vi.fn(), downloadOnPageExport: vi.fn() }));
vi.mock('../../../api/verificationApi', () => ({ newIdempotencyKey: vi.fn(() => 'test-key') }));
vi.mock('../metadata/lib', async (original) => ({ ...(await original<typeof import('../metadata/lib')>()), saveBlob: vi.fn() }));

import { createOnPageExport, downloadOnPageExport } from '../../../api/onPageExportApi';
import { saveBlob } from '../metadata/lib';

const item: OprExport = {
  id: 'e1', reportId: 'r1', reportName: 'Nov 2026 audit report', reportType: 'FullOnPage', websiteId: 'w1', auditRunId: 'abcdef12-0000-0000-0000-000000000000', format: 'Pdf',
  status: 'Completed', progressPercent: 100, requestedAt: '2026-11-12T09:24:00Z', startedAt: null, completedAt: '2026-11-12T09:30:00Z', expiresAt: '2099-01-01T00:00:00Z',
  sizeBytes: 2_516_582, requestedByName: 'Sam', error: null, downloadAvailable: true, dataset: 'ExecutiveSummary', name: 'Nov 2026 audit report - Executive Summary', attempts: 1,
};

describe('ExportDialog', () => {
  // GAP-22: block body — a function returned from beforeEach is run by Vitest as teardown, which called the rejecting mock and failed the test.
  beforeEach(() => {
    vi.mocked(createOnPageExport).mockReset();
  });

  it('requests the chosen format with an idempotency key', async () => {
    vi.mocked(createOnPageExport).mockResolvedValue(item);
    const onRequested = vi.fn();
    render(<ExportDialog reportId="r1" reportName="Nov report" formats={['Pdf', 'Csv']} initialFormat="Pdf" onClose={vi.fn()} onRequested={onRequested} />);

    fireEvent.click(screen.getByLabelText(/CSV/));
    fireEvent.click(screen.getByRole('button', { name: 'Export' }));

    await waitFor(() => expect(onRequested).toHaveBeenCalledWith(item));
    expect(createOnPageExport).toHaveBeenCalledWith('r1', 'Csv', 'test-key');
  });

  it('shows the server problem in the dialog and keeps it open', async () => {
    vi.mocked(createOnPageExport).mockRejectedValue({ response: { status: 409, data: { message: 'Duplicate.' } } });
    const onRequested = vi.fn();
    render(<ExportDialog reportId="r1" reportName="Nov report" formats={['Pdf']} initialFormat="Pdf" onClose={vi.fn()} onRequested={onRequested} />);

    fireEvent.click(screen.getByRole('button', { name: 'Export' }));

    expect(await screen.findByText(/Duplicate./)).toBeInTheDocument();
    expect(onRequested).not.toHaveBeenCalled();
  });
});

describe('DownloadDialog', () => {
  beforeEach(() => {
    vi.mocked(downloadOnPageExport).mockReset();
    vi.mocked(saveBlob).mockReset();
  });

  it('downloads through the authorized endpoint and saves the file', async () => {
    const blob = new Blob(['x']);
    vi.mocked(downloadOnPageExport).mockResolvedValue({ blob, filename: 'report.pdf' });
    const onClose = vi.fn();
    render(<DownloadDialog item={item} websiteName="demo.spocorbit.com" onClose={onClose} />);

    fireEvent.click(screen.getByRole('button', { name: 'Confirm download' }));

    await waitFor(() => expect(saveBlob).toHaveBeenCalledWith(blob, 'report.pdf'));
    expect(downloadOnPageExport).toHaveBeenCalledWith('e1');
    expect(onClose).toHaveBeenCalled();
  });

  it('does not offer the download of an expired export', () => {
    render(<DownloadDialog item={{ ...item, expiresAt: '2020-01-01T00:00:00Z' }} onClose={vi.fn()} />);

    expect(screen.getByRole('button', { name: 'Confirm download' })).toBeDisabled();
    expect(screen.getByText(/has expired/)).toBeInTheDocument();
  });
});
