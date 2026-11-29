import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Card } from '../../../components/Card';
import { Check, EyeOff, ListChecks, RefreshCw, Wrench } from '../../../components/icons';
import { getContentIssueEvidence, listContentIssueHistory } from '../../../api/contentQualityApi';
import type { CqEvidence, CqEvidenceItem, CqIssueStatus } from '../../../types/contentQuality';
import { ACTION_LABEL, statusActions, type IssueStatusChange } from '../issueStatus';
import { formatDateTime, formatNumber } from '../lib';
import { useRequest } from '../pageFacts/hooks';
import { safeHttpUrl } from '../pageFacts/lib';
import { Chip } from '../metadata/MdTable';
import { similarityText, spaced } from './lib';

// DG-ON-006: the lazily loaded detail panels (evidence, history) and the Quick Actions card. Everything shown is backend data.

export const dash = (v: ReactNode) => (v === null || v === undefined || v === '' ? <span className="so-text-muted" aria-label="Not available">—</span> : v);

export function Facts({ rows }: { rows: Array<[string, ReactNode]> }) {
  return (
    <dl className="so-crawl__dl so-md__facts">
      {rows.map(([label, value]) => <div key={label}><dt>{label}</dt><dd className="so-pf__dd">{value}</dd></div>)}
    </dl>
  );
}

interface Scope {
  websiteId: string;
  auditId: string;
  issueId: string;
  /** Bumped after a status change, so the panel reloads. */
  version: number;
}

const keyOf = (s: Scope, name: string) => `${s.websiteId}|${s.auditId}|${s.issueId}|${s.version}|${name}`;

function PageLink({ url }: { url: string }) {
  const href = safeHttpUrl(url);
  return href ? <a href={href} target="_blank" rel="noopener noreferrer">{url}</a> : <>{url}</>;
}

/** One evidence item: a similarity pair (with excerpts) or the rule's evidence for a page. Nothing is shown that the backend did not send. */
function EvidenceItem({ item }: { item: CqEvidenceItem }) {
  const pair = !!item.relatedUrl;
  return (
    <li className="so-cq-evidence">
      <Facts
        rows={[
          [pair ? 'Primary page URL' : 'Page URL', <PageLink key="u" url={item.url} />],
          ...(pair ? [['Similar page URL', <PageLink key="r" url={item.relatedUrl!} />] as [string, ReactNode]] : []),
          ...(item.similarity != null ? [['Similarity', <span key="s" className="so-cq-sim">{similarityText(item.similarity)}</span>] as [string, ReactNode]] : []),
          ['Evidence', dash(item.evidence)],
          ...(item.actual ? [['Actual', item.actual] as [string, ReactNode]] : []),
          ...(item.expected ? [['Expected', item.expected] as [string, ReactNode]] : []),
        ]}
      />
      {(item.primarySample || item.relatedSample) && (
        <div className="so-cq-excerpts">
          {item.primarySample && <div><h4 className="so-small">Primary Page (excerpt)</h4><p className="so-cq-excerpt">{item.primarySample}</p></div>}
          {item.relatedSample && <div><h4 className="so-small">Similar Page (excerpt)</h4><p className="so-cq-excerpt">{item.relatedSample}</p></div>}
        </div>
      )}
    </li>
  );
}

function EvidenceBody({ e }: { e: CqEvidence }) {
  if (e.items.length === 0) {
    return <div className="so-empty"><div className="so-empty__title">No evidence available</div><div className="so-text-muted">The backend returned no evidence for this issue.</div></div>;
  }
  return (
    <div>
      {e.note && <p className="so-text-muted so-small">{e.note}</p>}
      <ul className="so-cq-evidence-list" aria-label="Evidence">{e.items.map((i) => <EvidenceItem key={`${i.crawlPageId}|${i.relatedUrl ?? ''}`} item={i} />)}</ul>
    </div>
  );
}

export function Evidence(s: Scope) {
  const ev = useRequest(keyOf(s, 'evidence'), () => getContentIssueEvidence(s.websiteId, s.auditId, s.issueId));
  return (
    <>
      {ev.error && <Alert variant="error">{ev.error} <Button type="button" onClick={() => ev.reload()}>Retry</Button></Alert>}
      {ev.loading && !ev.data && <div className="so-skeleton" role="status" aria-label="Loading evidence" />}
      {ev.data && <EvidenceBody e={ev.data} />}
    </>
  );
}

/** The backend records one row per audit (evaluation time, affected pages, status); it keeps no per-change "changed by" trail. */
export function History({ auditCode, ...s }: Scope & { auditCode: (auditId: string) => string }) {
  const h = useRequest(keyOf(s, 'history'), () => listContentIssueHistory(s.websiteId, s.auditId, s.issueId));
  return (
    <>
      {h.error && <Alert variant="error">{h.error} <Button type="button" onClick={() => h.reload()}>Retry</Button></Alert>}
      {h.loading && !h.data && <div className="so-skeleton" role="status" aria-label="Loading history" />}
      {h.data && h.data.length === 0 && <div className="so-empty"><div className="so-empty__title">No history yet</div><div className="so-text-muted">This rule has not been evaluated in earlier audits.</div></div>}
      {h.data && h.data.length > 0 && (
        <div className="so-table-scroll">
          <table className="so-table so-md__table" aria-label="Issue history">
            <thead>
              <tr><th scope="col">Audit Run</th><th scope="col">Evaluated</th><th scope="col">Status</th><th scope="col">Affected Pages</th></tr>
            </thead>
            <tbody>
              {h.data.map((e) => (
                <tr key={e.auditId}>
                  <td>{auditCode(e.auditId)}</td>
                  <td>{formatDateTime(e.evaluatedAt)}</td>
                  <td><Chip value={e.status} label={spaced(e.status)} /></td>
                  <td>{formatNumber(e.affectedPages)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </>
  );
}

interface QuickProps {
  ruleCode: string;
  status: CqIssueStatus;
  busy: boolean;
  onSet: (status: IssueStatusChange) => void;
  /** The user's role allows Fix Center tasks. */
  canWrite: boolean;
  /** Fix Center rule page carrying this issue's reference, or null when Fix Center cannot take its rule code. */
  fixTo: string | null;
}

const ACTION_ICON: Readonly<Record<IssueStatusChange, ReactNode>> = {
  Open: <RefreshCw size={16} />, InReview: <ListChecks size={16} />, Accepted: <Check size={16} />, Fixed: <Check size={16} />, Ignored: <EyeOff size={16} />,
  IgnoredThisRun: <EyeOff size={16} />,
};

/**
 * GAP-18 / GAP-34: the same status changes as every other On-Page tab (`statusActions`). Ignore This Run applies to this audit only; every other change
 * applies to the rule for the whole website (so it also holds in later audits); the notes say so. Mark as Fixed is the user's unverified claim; Resolved
 * is set only after a passed verification.
 * GAP-23: Create Fix Task opens the existing Fix Center rule page (GAP-04 guidance) with the issue and audit context, for users who can write;
 * no separate task workflow exists here.
 */
export function QuickActions({ ruleCode, status, busy, onSet, canWrite, fixTo }: QuickProps) {
  const actions = statusActions({ status });
  return (
    <Card>
      <h3 className="so-card__title"><Wrench size={18} /> Quick Actions</h3>
      <div className="so-md__quick">
        {actions.map((a) => (
          <Button key={a} variant={a === 'Fixed' ? 'primary' : undefined} disabled={busy} onClick={() => onSet(a)}>
            {ACTION_ICON[a]}{ACTION_LABEL[a]}
          </Button>
        ))}
        {canWrite && fixTo && <Link to={fixTo} className="btn so-btn" title="Opens this rule in Fix Center"><ListChecks size={16} /> Create Fix Task</Link>}
      </div>
      {actions.length > 0 && <p className="so-text-muted so-small mt-2 mb-0">Ignore This Run applies to this audit only. Every other change applies to {ruleCode} for this website, including future audits, and shows the same in Issue Lifecycle.</p>}
      {status === 'Resolved' && <p className="so-text-muted so-small mt-2 mb-0">This issue has no affected pages, so there is nothing to change.</p>}
      <p className="so-text-muted so-small mt-2 mb-0">Mark as Fixed is unverified until the next audit or a passed verification.</p>
    </Card>
  );
}
