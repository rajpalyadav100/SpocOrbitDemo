import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { Button } from '../../../components/Button';
import { Card } from '../../../components/Card';
import { Check, EyeOff, ListChecks, RefreshCw, Wrench } from '../../../components/icons';
import type { LiAffectedPage, LiHistoryEntry, LiIssue, LiIssueDetail } from '../../../types/linksImages';
import { formatDateTime, formatDateTimeLong, formatNumber } from '../lib';
import { Chip } from '../metadata/MdTable';
import { severityClass } from '../metadata/lib';
import { safeHttpUrl } from '../pageFacts/lib';
import { Facts, dash } from '../contentQuality/IssueDetailPanels';
import { ACTION_LABEL, statusActions, statusLabel, type LiStatusChange, type StatusTarget } from './lib';
import type { StatusChange } from './useIssueStatus';

// DG-ON-007: the action-detail panels that render the detail payload (evidence, rule details, history) and the Quick Actions card.
// Everything shown is backend data; a field the backend does not send (dimensions, who changed a status) is not shown.

const EVIDENCE_LIMIT = 10;

function UrlText({ url }: { url: string | null | undefined }) {
  if (!url) return dash(null);
  const href = safeHttpUrl(url);
  return href ? <a href={href} target="_blank" rel="noopener noreferrer">{url}</a> : <>{url}</>;
}

function EvidenceItem({ item, image }: { item: LiAffectedPage; image: boolean }) {
  const rows: Array<[string, ReactNode]> = image
    ? [['Image URL', <UrlText key="i" url={item.imageUrl} />], ['Alt Text', dash(item.altText)], ['Referring Page', <UrlText key="r" url={item.url} />]]
    : [
      ['Referring Page URL', <UrlText key="r" url={item.url} />],
      ['Target URL', <UrlText key="t" url={item.targetUrl} />],
      ['Anchor Text', dash(item.anchorText)],
      ['HTTP Status', dash(item.httpStatus)],
      ['Final URL', <UrlText key="f" url={item.finalUrl} />],
      ['Redirect Hops', dash(item.redirectHops)],
    ];
  rows.push(['Validation Evidence', dash(item.evidence)]);
  return <li className="so-cq-evidence"><Facts rows={rows} /></li>;
}

/** The first occurrences the backend returned; the example stands in when there are none. */
export function Evidence({ d }: { d: LiIssueDetail }) {
  const image = d.issue.type === 'Image';
  const all = d.affectedPages.length > 0 ? d.affectedPages.slice(0, EVIDENCE_LIMIT) : d.example ? [d.example] : [];
  if (all.length === 0) {
    return <div className="so-empty"><div className="so-empty__title">No evidence available</div><div className="so-text-muted">The backend returned no evidence for this issue.</div></div>;
  }
  return (
    <div>
      <ul className="so-cq-evidence-list" aria-label="Evidence">
        {all.map((e, i) => <EvidenceItem key={`${e.crawlPageId}|${e.targetUrl ?? e.imageUrl ?? ''}|${i}`} item={e} image={image} />)}
      </ul>
      {d.totalOccurrences > all.length && <p className="so-text-muted so-small mt-2 mb-0">Showing {all.length} of {formatNumber(d.totalOccurrences)} occurrences.</p>}
    </div>
  );
}

/** Detection (what the rule finds, and in which audit) and recommendation (what to do) are separate sections, as the backend keeps them separate. */
export function RuleDetails({ d }: { d: LiIssueDetail }) {
  const i = d.issue;
  return (
    <div>
      <section aria-labelledby="li-rule-detection">
        <h4 id="li-rule-detection" className="so-small so-li__section">Detection rule</h4>
        <Facts
          rows={[
            ['Rule code', i.ruleCode],
            ['Rule name', i.ruleName],
            ['Rule description', d.description],
            ['Severity', <span key="s" className={severityClass(i.severity)}>{i.severity}</span>],
            ['Category', i.category],
            ['Rule version', d.ruleVersion],
            ['Evaluated', formatDateTimeLong(d.evaluatedAt)],
            ...(d.coverage ? [['Crawl coverage', `${formatNumber(d.coverage.pagesExtracted)} of ${formatNumber(d.coverage.pagesDiscovered)} discovered pages extracted (${d.coverage.coveragePercent.toFixed(1)}%)`] as [string, ReactNode]] : []),
          ]}
        />
      </section>
      <section aria-labelledby="li-rule-recommendation" className="so-li__recommendation">
        <h4 id="li-rule-recommendation" className="so-small so-li__section">Recommended remediation</h4>
        <p className="mb-1">{d.recommendation}</p>
        <p className="so-text-muted so-small mb-0">{d.recommendedAction}</p>
      </section>
    </div>
  );
}

/** One row per audit run. The backend keeps no per-change trail, so there is no previous status, change time or user. */
export function History({ issue, entries, auditCode }: { issue: LiIssue; entries: LiHistoryEntry[]; auditCode: (auditId: string) => string }) {
  return (
    <div>
      <Facts rows={[['First detected', formatDateTimeLong(issue.firstDetectedAt)], ['Last detected', formatDateTimeLong(issue.lastDetectedAt)], ['Current status', <Chip key="s" value={issue.status} label={statusLabel(issue.status)} />]]} />
      {entries.length === 0 ? (
        <div className="so-empty"><div className="so-empty__title">No history yet</div><div className="so-text-muted">This rule has not been evaluated in earlier audits.</div></div>
      ) : (
        <div className="so-table-scroll">
          <table className="so-table so-md__table" aria-label="Issue history">
            <thead>
              <tr><th scope="col">Audit Run</th><th scope="col">Evaluated</th><th scope="col">Status</th><th scope="col">Affected Pages</th></tr>
            </thead>
            <tbody>
              {entries.map((e) => (
                <tr key={e.auditId}>
                  <td>{auditCode(e.auditId)}</td>
                  <td>{formatDateTime(e.evaluatedAt)}</td>
                  <td><Chip value={e.status} label={statusLabel(e.status)} /></td>
                  <td>{formatNumber(e.affectedPages)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}

interface QuickProps {
  issue: StatusTarget;
  /** The user's role allows status changes and Fix Center tasks. */
  canWrite: boolean;
  busy: boolean;
  onStatus: (status: StatusChange) => void;
  /** Fix Center rule page carrying this issue's reference, or null when Fix Center cannot take its rule code. */
  fixTo: string | null;
}

const ACTION_ICON: Readonly<Record<LiStatusChange, ReactNode>> = {
  InReview: <ListChecks size={16} />,
  Accepted: <Check size={16} />,
  Fixed: <Check size={16} />,
  IgnoredThisRun: <EyeOff size={16} />,
  Ignored: <EyeOff size={16} />,
  Open: <RefreshCw size={16} />,
};

/** The scope of the offered actions, or of the status a Reopen undoes. */
function scopeNote(issue: StatusTarget): string {
  switch (issue.status) {
    case 'Open':
      return `Ignore This Run applies to this audit only. The other changes apply to ${issue.ruleCode} for this website, including future audits, and show the same in Issue Lifecycle.`;
    case 'InReview':
    case 'Accepted':
      return `This status applies to ${issue.ruleCode} for this website and shows the same in Issue Lifecycle.`;
    case 'Fixed':
      return 'Marked as fixed for this website; it is not verified yet. Reopen undoes it.';
    case 'IgnoredThisRun':
      return 'Ignored for this audit only. Reopen undoes it.';
    default:
      return `${issue.ruleCode} is ignored for this website, including future audits. Reopen undoes it.`;
  }
}

/**
 * GAP-10 (D3): Mark as Fixed (a user's claim, not a verified Resolved) and Ignore This Run apply to this audit only; Ignore Rule applies to the rule for
 * the whole website (so it also holds in later audits); the note under the buttons states the scope. Create Fix Task opens the existing Fix Center
 * rule page with the issue and audit context; no separate task workflow exists here.
 */
export function QuickActions({ issue, canWrite, busy, onStatus, fixTo }: QuickProps) {
  const actions = canWrite ? statusActions(issue) : [];
  const noteId = `li-status-scope-${issue.id}`;
  return (
    <Card>
      <h3 className="so-card__title"><Wrench size={18} /> Quick Actions</h3>
      {!canWrite && <p className="so-text-muted so-small">You do not have permission to change this issue.</p>}
      <div className="so-md__quick">
        {actions.map((a) => (
          <Button key={a} variant={a === 'Fixed' ? 'primary' : 'default'} disabled={busy} aria-describedby={noteId} onClick={() => onStatus(a)}>
            {ACTION_ICON[a]}{busy ? 'Saving…' : ACTION_LABEL[a]}
          </Button>
        ))}
        {canWrite && fixTo && <Link to={fixTo} className="btn so-btn" title="Opens this rule in Fix Center"><ListChecks size={16} /> Create Fix Task</Link>}
      </div>
      {actions.length > 0 && <p id={noteId} className="so-text-muted so-small mt-2 mb-0">{scopeNote(issue)}</p>}
    </Card>
  );
}
