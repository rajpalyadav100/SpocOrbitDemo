import { Alert } from '../../../components/Alert';
import { formatDateTime, formatNumber } from '../lib';
import { STATUS_GLYPH, statusLabel } from './lib';

// FE-ON-013-F2: shared pieces. Status is always glyph + text, never colour alone.

/** Enabled/Disabled, run, delivery and cleanup statuses share one badge look (classes from the Flow 1 `so-am__badge` set). */
export function StatusBadge({ value }: { value: string }) {
  const good = ['Completed', 'Success', 'Sent', 'Active', 'Enabled'];
  const tone = good.includes(value) ? 'res-improved' : value === 'Failed' ? 'res-declined' : ['Running', 'Pending', 'Skipped'].includes(value) ? 'res-notcomparable' : 'res-unchanged';
  return <span className={`so-am__badge so-am__badge--${tone}`}><span aria-hidden="true">{STATUS_GLYPH[value] ?? '•'}</span> {statusLabel(value)}</span>;
}

/** A value the backend did not return reads "Unavailable", never 0. */
export const Count = ({ value }: { value: number | null | undefined }) =>
  value == null ? <span className="so-am__na">Unavailable</span> : <>{formatNumber(value)}</>;

export const When = ({ value }: { value: string | null | undefined }) =>
  value ? <>{formatDateTime(value)}</> : <span className="so-am__na">—</span>;

/** Reusable permission note. */
export const ViewOnlyNote = ({ what }: { what: string }) => <Alert variant="info">You can view {what} but you do not have permission to change it.</Alert>;

/** Shown instead of an administrative screen to members; the backend also refuses them. */
export const AdminOnly = ({ what }: { what: string }) => <Alert variant="info">{what} is available to organization owners and administrators only.</Alert>;
