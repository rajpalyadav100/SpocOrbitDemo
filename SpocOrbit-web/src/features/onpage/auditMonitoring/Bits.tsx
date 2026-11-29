import { useState, type ReactNode } from 'react';
import { NavLink } from 'react-router-dom';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Download } from '../../../components/icons';
import { showToast } from '../../../components/Toast';
import { toErrorMessage } from '../../../api/client';
import type { AmExportResult } from '../../../types/auditMonitoring';
import { saveBlob } from '../metadata/lib';
import type { AmAuditStatus, AmClassification, AmDataState } from '../../../types/auditMonitoring';
import { AUDIT_HISTORY_PATH, AUDIT_MONITORING_PATH, AUDIT_NOTIFICATIONS_PATH, AUDIT_RETENTION_PATH, AUDIT_SCHEDULES_PATH, ISSUE_LIFECYCLE_PATH, withWebsite } from '../lib';
import { CLASSIFICATION_GLYPH, comparePath, scoreText } from './lib';

// DG-ON-013-F1: small shared pieces. Status and classification are always glyph + text, never colour alone.

/**
 * Design gap 6: downloads a backend-generated CSV. One request at a time; a failure is shown as a toast with the server's message.
 */
export function CsvDownloadButton({ label, run }: { label: string; run: () => Promise<AmExportResult> }) {
  const [busy, setBusy] = useState(false);
  const download = async () => {
    if (busy) return;
    setBusy(true);
    try {
      const file = await run();
      saveBlob(file.blob, file.filename);
    } catch (e) {
      showToast(`The download failed. ${toErrorMessage(e)}`, 8000, 'error');
    } finally {
      setBusy(false);
    }
  };
  return <Button type="button" className="so-onpage__btn" disabled={busy} onClick={() => void download()}><Download size={16} />{busy ? 'Preparing…' : label}</Button>;
}

export function LifecycleBadge({ value }: { value: AmClassification }) {
  return <span className={`so-am__badge so-am__badge--${value.toLowerCase()}`}><span aria-hidden="true">{CLASSIFICATION_GLYPH[value]}</span> {value}</span>;
}

export function AuditStatusBadge({ status }: { status: AmAuditStatus }) {
  return <span className={`so-am__badge so-am__badge--st-${status.toLowerCase()}`}>{status}</span>;
}

/** A score that is missing reads "Unavailable", never 0. */
export function Score({ value }: { value: number | null | undefined }) {
  return value == null ? <span className="so-am__na">Unavailable</span> : <>{scoreText(value)}</>;
}

/** Sub-navigation of the audit monitoring area; website context is carried in every link. */
export function AuditMonitoringNav({ websiteId }: { websiteId?: string }) {
  return (
    <nav className="so-am__nav" aria-label="Audit monitoring sections">
      <NavLink end to={withWebsite(AUDIT_MONITORING_PATH, websiteId)} className="so-am__navlink">Overview</NavLink>
      <NavLink end to={withWebsite(AUDIT_HISTORY_PATH, websiteId)} className="so-am__navlink">Audit History</NavLink>
      <NavLink end to={withWebsite(ISSUE_LIFECYCLE_PATH, websiteId)} className="so-am__navlink">Issue Lifecycle</NavLink>
      <NavLink end to={comparePath(websiteId)} className="so-am__navlink">Compare</NavLink>
      {/* FE-ON-013-F2: scheduling, notifications and retention. */}
      <NavLink to={withWebsite(AUDIT_SCHEDULES_PATH, websiteId)} className="so-am__navlink">Schedule</NavLink>
      <NavLink to={withWebsite(AUDIT_NOTIFICATIONS_PATH, websiteId)} className="so-am__navlink">Notifications</NavLink>
      <NavLink to={withWebsite(AUDIT_RETENTION_PATH, websiteId)} className="so-am__navlink">Retention</NavLink>
    </nav>
  );
}

export function Kpi({ label, value, note }: { label: string; value: ReactNode; note?: ReactNode }) {
  return (
    <div className="so-am__metric">
      <span className="so-am__metric-label">{label}</span>
      <span className="so-am__metric-value">{value}</span>
      {note && <span className="so-am__metric-note">{note}</span>}
    </div>
  );
}

/** Visible warning when rule sets differ or the data is partial. The backend supplies the explanation in `warning`. */
export function CompatibilityWarning({ differ, from, to, warning, dataState }: { differ: boolean; from: string | null; to: string | null; warning: string | null; dataState: AmDataState }) {
  if (!differ && !warning && dataState === 'Available') return null;
  return (
    <div className="so-am__warn" role="status">
      <strong>{differ ? 'These audits are not directly comparable.' : 'Comparison data is incomplete.'}</strong>
      <p className="mb-1">
        {warning ?? (differ ? `The audits used different rule-set versions (${from ?? 'unknown'} and ${to ?? 'unknown'}).` : 'Some historical data is missing, so the values below may be partial.')}
      </p>
      {differ && <p className="mb-0">Score and category differences are shown as not comparable. Issue classifications are still listed.</p>}
    </div>
  );
}

/** Loading, empty and error for one request, plus an optional partial-data notice, in the repo's usual markup. */
export function RequestState({ loading, error, onRetry, children }: { loading: boolean; error: string | null; onRetry: () => void; children: ReactNode }) {
  if (loading) return <div className="so-skeleton so-pf__skeleton" role="status" aria-label="Loading" />;
  if (error) return <Alert variant="error">{error} <button type="button" className="btn so-btn" onClick={onRetry}>Retry</button></Alert>;
  return <>{children}</>;
}
