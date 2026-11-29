import { useState } from 'react';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Dialog } from '../../../components/Dialog';
import { PaidFeatureNotice } from '../../../components/PaidFeatureNotice';
import { PAID_FEATURE, usePlanFeature } from '../../billing/usePlanFeature';
import { shareOnPageReport } from '../../../api/onPageReportApi';
import type { OprShareResult } from '../../../types/onPageReport';
import { reportErrorMessage } from './lib';

interface Props {
  reportId: string;
  reportName: string;
  onClose: () => void;
  onShared: (result: OprShareResult) => void;
}

const EMAIL = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

/**
 * DG-ON-014: share a completed report with teammates. The server emails a link to organization members only (there is no public link); an address
 * outside the organization is rejected with a message. Closing is blocked while the request runs.
 */
export function ShareDialog({ reportId, reportName, onClose, onShared }: Props) {
  const [emails, setEmails] = useState('');
  const [message, setMessage] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  // PLAN-FREE-001: sharing sends emails through a paid email provider.
  const emailLocked = usePlanFeature(PAID_FEATURE.email).locked;

  const submit = async () => {
    if (busy) return;
    const recipients = emails.split(/[\s,;]+/).map((e) => e.trim()).filter(Boolean);
    if (recipients.length === 0) return setError('Enter at least one teammate email address.');
    if (recipients.some((e) => !EMAIL.test(e))) return setError('Enter valid email addresses, separated by commas.');
    setBusy(true);
    setError(null);
    try {
      onShared(await shareOnPageReport(reportId, recipients, message.trim() || undefined));
    } catch (e) {
      setError(reportErrorMessage(e));
    } finally {
      setBusy(false);
    }
  };

  if (emailLocked) {
    return (
      <Dialog title="Share report" onClose={onClose}>
        <PaidFeatureNotice title="Sharing reports by email">
          Sharing emails a link through a paid email provider, so it is not included in the Free plan. You can still open and download the report.
        </PaidFeatureNotice>
        <div className="so-am__links mt-3"><Button type="button" onClick={onClose}>Close</Button></div>
      </Dialog>
    );
  }

  return (
    <Dialog title="Share report" onClose={busy ? () => undefined : onClose}>
      <p>Email a link to <strong>{reportName}</strong> to teammates in your organization.</p>
      {error && <Alert variant="error">{error}</Alert>}
      <label className="so-label" htmlFor="opr-share-emails">Teammate emails</label>
      <input id="opr-share-emails" className="form-control" value={emails} onChange={(e) => setEmails(e.target.value)} placeholder="name@company.com, other@company.com" disabled={busy} />
      <label className="so-label mt-2" htmlFor="opr-share-note">Message (optional)</label>
      <textarea id="opr-share-note" className="form-control" rows={3} maxLength={500} value={message} onChange={(e) => setMessage(e.target.value)} disabled={busy} />
      <div className="so-am__links mt-3">
        <Button type="button" onClick={onClose} disabled={busy}>Cancel</Button>
        <Button type="button" variant="primary" onClick={() => void submit()} disabled={busy}>{busy ? 'Sharing…' : 'Share'}</Button>
      </div>
    </Dialog>
  );
}
