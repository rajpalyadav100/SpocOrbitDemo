import { Chip } from '../metadata/MdTable';
import { severityClass } from '../metadata/lib';
import type { SdSeverity } from '../../../types/structuredData';
import { sdLabel } from './lib';

// FE-ON-009: one badge per concept, so the module shows each status the same way. Text plus colour, never colour alone.
// Parsing status, validation status and rich-result eligibility are separate badges with their own accessible prefix.

const Labelled = ({ prefix, value }: { prefix: string; value: string | null | undefined }) => (
  value ? <><span className="visually-hidden">{prefix}: </span><Chip value={value} label={sdLabel(value)} /></> : <span className="so-text-muted" aria-label={`${prefix} not available`}>—</span>
);

/** Could the markup be read (Valid / Invalid / Failed / Unsupported). */
export const ParsingBadge = ({ value }: { value: string | null | undefined }) => <Labelled prefix="Parsing" value={value} />;

/** Does it satisfy the schema definition (Valid / Invalid / Warning / Not validated). */
export const ValidationBadge = ({ value }: { value: string | null | undefined }) => <Labelled prefix="Validation" value={value} />;

/** Property result, as the backend sends it (Valid / Warning / Invalid / Error). */
export const PropertyBadge = ({ value }: { value: string }) => <Labelled prefix="Property" value={value} />;

export const IssueStatusBadge = ({ value }: { value: string | null | undefined }) => <Labelled prefix="Status" value={value} />;

/** Rich-result eligibility is advisory and separate from validity; it is never a guarantee that Google shows a rich result. */
export function EligibilityBadge({ value }: { value: string | null | undefined }) {
  if (!value) return <span className="so-text-muted" aria-label="Eligibility not available">Not available</span>;
  return (
    <span title="Eligibility is advisory and is not a guarantee that Google will show a rich result.">
      <span className="visually-hidden">Rich-result eligibility: </span><Chip value={value} label={sdLabel(value)} />
    </span>
  );
}

export const SeverityBadge = ({ value }: { value: SdSeverity }) => <span className={severityClass(value)}>{value}</span>;

export const FormatText = ({ values }: { values: ReadonlyArray<string> | string | null | undefined }) => {
  const list = typeof values === 'string' ? [values] : values ?? [];
  return list.length ? <>{list.map(sdLabel).join(', ')}</> : <span className="so-text-muted" aria-label="Not available">—</span>;
};
