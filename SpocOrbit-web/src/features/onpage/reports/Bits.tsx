import type { OprSectionStatus, OprStatus } from '../../../types/onPageReport';
import type { OprExportStatus } from '../../../types/onPageExport';

// DG-ON-014: status and availability are always glyph + text, never colour alone.

const GLYPH: Record<OprExportStatus, string> = { Archived: '▫', Queued: '…', Processing: '↻', Finalizing: '↻', Completed: '✓', Failed: '✕', Cancelled: '–' };

export function ReportStatusBadge({ status }: { status: OprStatus | OprExportStatus }) {
  return <span className={`so-rp__badge so-rp__badge--${status.toLowerCase()}`}><span aria-hidden="true">{GLYPH[status]}</span> {status}</span>;
}

/** Shown above a section that is partly or wholly missing for the audit. The server's own message is used when it sends one. */
export function AvailabilityNotice({ availability, message, label }: { availability: OprSectionStatus; message: string | null; label: string }) {
  if (availability === 'Available') return null;
  const text = message ?? (availability === 'Partial'
    ? `Some ${label} data was not available for this audit, so the values below are partial.`
    : `${label} data is not available for this audit.`);
  return (
    <div className="so-am__warn" role="status">
      <strong>{availability === 'Partial' ? 'Partial data' : 'Section unavailable'}</strong>
      <p className="mb-0">{text}</p>
    </div>
  );
}
