import { describe, it, expect } from 'vitest';
import { useState } from 'react';
import { fireEvent, render, screen, within } from '@testing-library/react';
import type { CrawlSettingsEmailReport } from '../../../types/crawlSettings';
import { EmailReportSettings } from './EmailReportSettings';
import { toDraft, type SettingsDraft } from './lib';
import { emailReport, settings } from './settings.fixtures';

// DG-ON-017-FE: email report events, recipients and states of the Notifications subsection.

function Harness({ report = emailReport(), readOnly = false, canEdit = true }: { report?: CrawlSettingsEmailReport; readOnly?: boolean; canEdit?: boolean }) {
  const [draft, setDraft] = useState<SettingsDraft>(() => toDraft(settings({ emailReport: report })));
  return (
    <>
      <EmailReportSettings emailReport={report} draft={draft} readOnly={readOnly} canEditRecipients={canEdit}
        onChange={(p) => setDraft((d) => ({ ...d, ...p }))} />
      <output data-testid="draft">{JSON.stringify({ events: draft.reportEvents, recipients: draft.reportRecipients })}</output>
    </>
  );
}
const draftOut = () => JSON.parse(screen.getByTestId('draft').textContent ?? '{}');
const addInput = () => screen.getByLabelText('Add recipient email');
const addRecipient = (v: string) => {
  fireEvent.change(addInput(), { target: { value: v } });
  fireEvent.click(screen.getByRole('button', { name: 'Add recipient' }));
};

describe('EmailReportSettings (DG-ON-017-FE)', () => {
  it('shows only the supported events with backend values and toggles each one independently', () => {
    render(<Harness />);
    const scheduled = screen.getByRole('switch', { name: 'After a scheduled crawl' });
    const manual = screen.getByRole('switch', { name: 'After a manual crawl' });
    expect(scheduled).toHaveAttribute('aria-checked', 'true');
    expect(manual).toHaveAttribute('aria-checked', 'false');
    expect(screen.queryByRole('switch', { name: 'Plan page limit reached' })).not.toBeInTheDocument();

    fireEvent.click(manual);
    fireEvent.click(scheduled);
    expect(draftOut().events).toMatchObject({ scheduledCompleted: false, manualCompleted: true, failed: true });
  });

  it('adds and removes recipients, rejecting invalid and duplicate addresses', () => {
    render(<Harness />);
    addRecipient('not-an-email');
    expect(screen.getByText(/Enter a valid email address/)).toBeInTheDocument();
    expect(addInput()).toHaveAttribute('aria-invalid', 'true');

    addRecipient('OWNER@spocorbit.com');
    expect(screen.getByText('OWNER@spocorbit.com is already a recipient.')).toBeInTheDocument();

    addRecipient('seo@spocorbit.com');
    const list = screen.getByRole('list', { name: 'Report recipients' });
    expect(within(list).getByText('seo@spocorbit.com')).toBeInTheDocument();
    expect(screen.getByTestId('report-recipient-summary')).toHaveTextContent('2 recipients will receive crawl reports');

    fireEvent.click(screen.getByRole('button', { name: 'Remove owner@spocorbit.com' }));
    expect(draftOut().recipients).toEqual(['seo@spocorbit.com']);
  });

  it('is read-only for users who cannot manage recipients and hides recipients they may not view', () => {
    const { unmount } = render(<Harness readOnly canEdit={false} />);
    expect(screen.getByText('Olivia Owner (owner@spocorbit.com)')).toBeInTheDocument();
    expect(screen.queryByLabelText('Add recipient email')).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /Remove/ })).not.toBeInTheDocument();
    expect(screen.getByRole('switch', { name: 'Crawl failed' })).toBeDisabled();
    unmount();

    render(<Harness readOnly canEdit={false} report={emailReport({ recipientsVisible: false, recipients: [] })} />);
    expect(screen.getByText(/managed by your organization owners and admins/)).toBeInTheDocument();
    expect(screen.queryByText('No recipients configured')).not.toBeInTheDocument();
  });

  it('shows the no-recipient and unavailable-email states and a preview without figures', () => {
    render(<Harness report={emailReport({
      recipients: [], emailAvailable: false, unavailableReason: 'Email delivery is not configured.',
      events: { scheduledCompleted: false, manualCompleted: false, partiallyCompleted: false, failed: false, pageLimitReached: false },
    })} />);
    expect(screen.getByText('No recipients configured')).toBeInTheDocument();
    expect(screen.getByText(/No one will receive crawl report emails/)).toBeInTheDocument();
    expect(screen.getByText(/Email reports are not available right now. Email delivery is not configured./)).toBeInTheDocument();
    expect(screen.getByRole('switch', { name: 'After a scheduled crawl' })).toBeDisabled();
    expect(screen.queryByLabelText('Add recipient email')).not.toBeInTheDocument();

    const preview = screen.getByRole('group', { name: 'What the report includes' });
    expect(within(preview).getByText('A View Crawl Report link')).toBeInTheDocument();
    expect(preview.textContent).not.toMatch(/\d/);
  });
});
