import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { MemoryRouter } from 'react-router-dom';
import { Provider } from 'react-redux';
import { ShareDialog } from './ShareDialog';
import { freePlan, planStore } from '../../billing/planFixtures';

vi.mock('../../../api/onPageReportApi', () => ({ shareOnPageReport: vi.fn() }));
import { shareOnPageReport } from '../../../api/onPageReportApi';

describe('ShareDialog', () => {
  beforeEach(() => vi.mocked(shareOnPageReport).mockReset());

  it('shares with the typed teammates and reports the result', async () => {
    vi.mocked(shareOnPageReport).mockResolvedValue({ sent: 2, skipped: 0 });
    const onShared = vi.fn();
    render(<ShareDialog reportId="r1" reportName="Nov report" onClose={vi.fn()} onShared={onShared} />);

    fireEvent.change(screen.getByLabelText('Teammate emails'), { target: { value: 'a@x.com, b@x.com' } });
    fireEvent.change(screen.getByLabelText(/Message/), { target: { value: 'Please review' } });
    fireEvent.click(screen.getByRole('button', { name: 'Share' }));

    await waitFor(() => expect(onShared).toHaveBeenCalledWith({ sent: 2, skipped: 0 }));
    expect(shareOnPageReport).toHaveBeenCalledWith('r1', ['a@x.com', 'b@x.com'], 'Please review');
  });

  it('PLAN-FREE-001: on the Free plan it shows an upgrade notice instead of the share form', () => {
    render(
      <Provider store={planStore(freePlan())}>
        <MemoryRouter><ShareDialog reportId="r1" reportName="Nov report" onClose={vi.fn()} onShared={vi.fn()} /></MemoryRouter>
      </Provider>,
    );

    expect(screen.getByRole('note', { name: 'Sharing reports by email is available on paid plans' })).toBeInTheDocument();
    expect(screen.queryByLabelText('Teammate emails')).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Share' })).not.toBeInTheDocument();
  });

  it('rejects an invalid address before calling the server', () => {
    render(<ShareDialog reportId="r1" reportName="Nov report" onClose={vi.fn()} onShared={vi.fn()} />);

    fireEvent.change(screen.getByLabelText('Teammate emails'), { target: { value: 'not-an-email' } });
    fireEvent.click(screen.getByRole('button', { name: 'Share' }));

    expect(screen.getByText(/valid email addresses/)).toBeInTheDocument();
    expect(shareOnPageReport).not.toHaveBeenCalled();
  });
});
