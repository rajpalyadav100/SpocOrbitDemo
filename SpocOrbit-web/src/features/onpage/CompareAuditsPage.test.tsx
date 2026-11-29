import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen } from '@testing-library/react';
import { Provider } from 'react-redux';
import { MemoryRouter } from 'react-router-dom';
import { configureStore } from '@reduxjs/toolkit';
import websitesReducer from '../websites/websitesSlice';
import authReducer from '../auth/authSlice';
import { CompareAuditsPage } from './CompareAuditsPage';
import { WID, website } from './crawlDiscovery.fixtures';
import type { AmHistoryItem } from '../../types/auditMonitoring';

vi.mock('../../api/websitesApi', () => ({ listWebsites: vi.fn() }));
vi.mock('../../api/auditMonitoringApi', () => ({ listAuditHistory: vi.fn(), compareAuditSnapshots: vi.fn() }));

import { listWebsites } from '../../api/websitesApi';
import { compareAuditSnapshots, listAuditHistory } from '../../api/auditMonitoringApi';

const A = '22222222-2222-4222-8222-222222222222';
const B = '33333333-3333-4333-8333-333333333333';
const audit = (id: string, over: Partial<AmHistoryItem> = {}): AmHistoryItem => ({
  snapshotId: id, auditId: `job-${id}`, websiteId: WID, name: `AUD-${id.slice(0, 2)}`, auditType: 'Manual', auditStatus: 'Completed', startedAt: null,
  completedAt: '2026-11-01T00:00:00Z', pagesScanned: 10, totalIssues: 5, newIssues: 1, resolvedIssues: 2, persistentIssues: 2, regressedIssues: 0,
  overallScore: 80, ruleSetVersion: 'v3.2', createdAt: '2026-11-01T00:00:00Z', ...over,
});

function renderPage(query = '') {
  const store = configureStore({ reducer: { websites: websitesReducer, auth: authReducer } });
  return render(
    <Provider store={store}>
      <MemoryRouter initialEntries={[`/on-page-seo/audit-history/compare?websiteId=${WID}${query}`]}><CompareAuditsPage /></MemoryRouter>
    </Provider>,
  );
}

describe('CompareAuditsPage (FE-ON-013-F1.4)', () => {
  beforeEach(() => {
    vi.mocked(listWebsites).mockReset().mockResolvedValue([website()]);
    vi.mocked(compareAuditSnapshots).mockReset();
    vi.mocked(listAuditHistory).mockReset().mockResolvedValue({ items: [audit(A), audit(B, { overallScore: 90, ruleSetVersion: 'v3.3' })], page: 1, pageSize: 100, totalCount: 2, totalPages: 1 });
  });

  it('keeps Compare disabled until two different audits are chosen, then shows the summary and rule-set notice', async () => {
    renderPage();
    const compare = await screen.findByRole('button', { name: 'Compare Audits' });
    expect(compare).toBeDisabled();

    fireEvent.change(screen.getByLabelText(/Previous Audit/), { target: { value: A } });
    fireEvent.change(screen.getByLabelText(/Current Audit/), { target: { value: B } });

    expect(screen.getByRole('button', { name: 'Compare Audits' })).toBeEnabled();
    expect(screen.getByText(/different rule-set versions \(v3\.2 and v3\.3\)/)).toBeInTheDocument();
    expect(screen.getByText('Current Audit Score')).toBeInTheDocument();
  });

  it('rejects the same audit on both sides', async () => {
    renderPage(`&previousId=${A}&currentId=${A}`);

    expect(await screen.findByText('Previous and current audits must be different.')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Compare Audits' })).toBeDisabled();
    expect(compareAuditSnapshots).not.toHaveBeenCalled();
  });
});
