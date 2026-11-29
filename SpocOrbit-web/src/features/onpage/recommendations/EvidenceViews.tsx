import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import type { RecEvidence, RecFinding } from '../../../types/recommendations';
import { formatDateTime } from '../lib';
import { Chip } from '../metadata/MdTable';
import { safeHttpUrl } from '../pageFacts/lib';
import { PerformanceMetrics } from './PerformanceMetrics';

// FE-ON-011: evidence and related-issue views shared by the detail page and the create/edit form. Everything shown is what the backend returned;
// text is rendered as text only (page content is untrusted input).

export interface Linking {
  linked: string[];
  onToggle: (id: string) => void;
  disabled?: boolean;
  /** Names the checkbox, e.g. "Link evidence" or "Link issue". */
  noun: string;
}

interface Req<T> {
  data: T | null;
  loading: boolean;
  error: string | null;
  reload: () => void;
}

const dash = <span className="so-text-muted" aria-label="Not available">—</span>;

function State<T>({ req, noun, children }: { req: Req<T>; noun: string; children: (d: T) => ReactNode }) {
  if (req.loading && !req.data) return <div className="so-skeleton" role="status" aria-label={`Loading ${noun}`} />;
  if (req.error) return <Alert variant="error">{req.error} <Button type="button" onClick={() => req.reload()}>Retry</Button></Alert>;
  if (!req.data) return null;
  return <>{children(req.data)}</>;
}

export function FindingsTable({ findings, linking, withPage }: { findings: RecFinding[]; linking?: Linking; withPage?: boolean }) {
  return (
    <div className="so-table-scroll">
      <table className="so-table" aria-label="SEO findings">
        <thead>
          <tr>
            {linking && <th scope="col"><span className="visually-hidden">{linking.noun}</span></th>}
            <th scope="col">Issue</th><th scope="col">Rule code</th><th scope="col">Severity</th>
            {withPage && <th scope="col">Affected page</th>}
            <th scope="col">Status</th><th scope="col">Last detected</th><th scope="col"><span className="visually-hidden">Actions</span></th>
          </tr>
        </thead>
        <tbody>
          {findings.map((f) => (
            <tr key={f.id}>
              {linking && (
                <td>
                  <input type="checkbox" aria-label={`${linking.noun}: ${f.title}`} checked={linking.linked.includes(f.id)} disabled={linking.disabled} onChange={() => linking.onToggle(f.id)} />
                </td>
              )}
              <td>{f.title}{f.description && <div className="so-text-muted so-small">{f.description}</div>}{f.value && <div className="so-small">Value: {f.value}</div>}</td>
              <td><code>{f.ruleCode}</code></td>
              <td><Chip value={f.severity} /></td>
              {withPage && <td>{safeHttpUrl(f.pageUrl) ? <span title={f.pageUrl}>{f.pageUrl}</span> : f.pageUrl}</td>}
              <td>{f.status}</td>
              <td>{f.lastDetectedAt ? formatDateTime(f.lastDetectedAt) : dash}</td>
              <td>{f.issuePath ? <Link to={f.issuePath} aria-label={`View issue ${f.title}`}>View Issue</Link> : <span className="so-text-muted so-small">Issue page unavailable</span>}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

export function EvidenceView({ req, linking }: { req: Req<RecEvidence>; linking?: Linking }) {
  return (
    <State req={req} noun="evidence">
      {(e) => {
        const empty = e.pageFacts.length === 0 && e.findings.length === 0 && e.headings.length === 0;
        if (empty && e.performanceMetrics.length === 0) {
          return <div className="so-empty"><div className="so-empty__title">No evidence available</div><div className="so-text-muted">No page facts or SEO findings were returned for this page.</div></div>;
        }
        return (
          <>
            <dl className="so-rec__facts">
              <dt>Page URL</dt><dd>{e.pageUrl}</dd>
              <dt>Crawled</dt><dd>{e.crawledAt ? formatDateTime(e.crawledAt) : 'Unavailable'}</dd>
              {e.pageFacts.map((f) => <div key={f.label} className="so-rec__fact"><dt>{f.label}</dt><dd>{f.value ?? 'Unavailable'}</dd></div>)}
            </dl>
            {e.headings.length > 0 && (
              <>
                <h4 className="so-card__title">Heading structure</h4>
                <ul className="so-rec__headings" aria-label="Heading structure">
                  {e.headings.map((h, i) => <li key={`${h.level}-${i}`}><strong>{h.level.toUpperCase()}</strong> {h.text}</li>)}
                </ul>
              </>
            )}
            <h4 className="so-card__title">Related SEO findings</h4>
            {e.findings.length === 0 ? <p className="so-text-muted">No related findings.</p> : <FindingsTable findings={e.findings} linking={linking} />}
            <PerformanceMetrics metrics={e.performanceMetrics} />
          </>
        );
      }}
    </State>
  );
}

export function IssuesView({ req, linking }: { req: Req<RecFinding[]>; linking?: Linking }) {
  return (
    <State req={req} noun="related issues">
      {(list) => (list.length === 0
        ? <div className="so-empty"><div className="so-empty__title">No related issues</div><div className="so-text-muted">No SEO issues are linked to this page.</div></div>
        : <FindingsTable findings={list} linking={linking} withPage />)}
    </State>
  );
}
