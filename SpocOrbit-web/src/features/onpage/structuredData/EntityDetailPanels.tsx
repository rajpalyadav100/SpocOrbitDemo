import { Button } from '../../../components/Button';
import { Copy } from '../../../components/icons';
import { showToast } from '../../../components/Toast';
import type { SdEntityDetail, SdProperty } from '../../../types/structuredData';
import { copyText } from '../../fixes/lib/code';
import { JsonViewer } from '../pageFacts/JsonViewer';
import { PropertyBadge } from './StatusBadges';

// FE-ON-009: the Entity Detail panels. Everything shown is backend data: the property statuses are the backend's validation results,
// and the frontend applies no schema rule of its own.

/** Copies `text` and always answers with a toast, so the user knows whether it worked. */
export async function copyWithFeedback(text: string, what: string): Promise<void> {
  showToast((await copyText(text)) === 'copied' ? `${what} copied` : 'Copy is not available in this browser');
}

export function CopyButton({ text, what, label }: { text: string; what: string; label: string }) {
  return <Button type="button" onClick={() => void copyWithFeedback(text, what)}><Copy size={14} />{label}</Button>;
}

/** The normalized JSON in the collapsible viewer, plus the original source when the backend kept it. Missing data and unavailable data read differently. */
export function PreviewPanel({ d }: { d: SdEntityDetail }) {
  const hasJson = d.normalizedData !== undefined && d.normalizedData !== null;
  const issues = d.parsingIssues ?? [];
  return (
    <div>
      <div className="so-sd__toolbar">
        <h4 className="so-small so-li__section mb-0">JSON (formatted)</h4>
        {hasJson && <CopyButton text={JSON.stringify(d.normalizedData, null, 2)} what="JSON" label="Copy JSON" />}
      </div>
      {issues.length > 0 && (
        <ul className="so-sd__parse-error" aria-label="Parsing issues">
          {issues.map((i) => <li key={`${i.code}|${i.property ?? ''}|${i.message}`}>{i.code}: {i.message}{i.property ? ` (${i.property})` : ''}</li>)}
        </ul>
      )}
      {hasJson
        ? <JsonViewer value={d.normalizedData} />
        : (
          <div className="so-empty">
            <div className="so-empty__title">Parsed JSON not available</div>
            <div className="so-text-muted">{issues.length > 0 ? 'The markup could not be parsed, so there is no normalized JSON.' : 'The backend returned no parsed data for this entity.'}</div>
          </div>
        )}
      <h4 className="so-small so-li__section mt-3">Original source</h4>
      {d.rawData
        ? <pre className="so-sd__source" tabIndex={0} aria-label="Original source markup"><code>{d.rawData}</code></pre>
        : <p className="so-text-muted mb-0">The original source is not available for this entity.</p>}
    </div>
  );
}

/** The backend sends no value for a property it reports as absent or unreadable; shown as "Not available" (the Message column says why). */
function ValueCell({ p }: { p: SdProperty }) {
  if (p.value === null || p.value === undefined) return <span className="so-text-muted" aria-label="Value not available">Not available</span>;
  return <span className="so-pf__trunc" title={p.value} tabIndex={0} style={{ maxWidth: 320 }}>{p.value}</span>;
}

export function PropertyValidationTable({ properties }: { properties: SdProperty[] }) {
  if (properties.length === 0) {
    return <div className="so-empty"><div className="so-empty__title">No property validation results</div><div className="so-text-muted">The backend returned no property-level results for this entity.</div></div>;
  }
  return (
    <div className="so-table-scroll">
      <table className="so-table so-md__table" aria-label="Property validation">
        <thead>
          <tr>
            <th scope="col">Property</th>
            <th scope="col">Value</th>
            <th scope="col">Validation Status</th>
            <th scope="col">Message</th>
          </tr>
        </thead>
        <tbody>
          {properties.map((p) => (
            <tr key={p.property}>
              <td>{p.property}</td>
              <td><ValueCell p={p} /></td>
              <td><PropertyBadge value={p.status} /></td>
              <td>{p.message ?? <span className="so-text-muted" aria-label="Not available">—</span>}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
