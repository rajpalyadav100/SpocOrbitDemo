import { useState } from 'react';
import { Link } from 'react-router-dom';
import { Button } from '../../../components/Button';
import { Card } from '../../../components/Card';
import { Check, EyeOff, ListChecks, RefreshCw, Wrench } from '../../../components/icons';
import type { SdAffected, SdIssueDetail, SdListParams } from '../../../types/structuredData';
import { formatDateTimeLong, formatNumber } from '../lib';
import { Facts, dash } from '../contentQuality/IssueDetailPanels';
import { Clip, MdTable } from '../metadata/MdTable';
import { ExternalUrl } from '../sitemap/SitemapTabs';
import { IgnoreIssueDialog } from './IgnoreIssueDialog';
import { CopyButton } from './EntityDetailPanels';
import { IssueStatusBadge, SeverityBadge } from './StatusBadges';
import type { IssueStatusApi } from './useStructuredDataActions';
import { pageAffected } from './lib';
import { ACTION_LABEL, statusActions } from '../linksImages/lib';

// FE-ON-009: the Structured Data Issue Detail panels. Everything shown is backend data; evidence the backend did not send is not shown.

/** The backend's source snippet for the issue (JSON or HTML); no error position is provided, so none is highlighted. */
export function EvidencePanel({ d }: { d: SdIssueDetail }) {
  const affected = d.affectedPages ?? [];
  const sample = affected.slice(0, 10);
  if (!d.sourceSnippet && sample.length === 0) {
    return <div className="so-empty"><div className="so-empty__title">No evidence available</div><div className="so-text-muted">The backend returned no evidence for this issue.</div></div>;
  }
  return (
    <div>
      <Facts
        rows={[
          ['Schema type', dash(d.issue.schemaType)],
          ['Validation source', dash(d.validationSource)],
          ['Snippet', d.sourceSnippet ? <pre key="s" className="so-sd__source" tabIndex={0} aria-label="Evidence snippet"><code>{d.sourceSnippet}</code></pre> : dash(null)],
        ]}
      />
      {d.sourceSnippet && <CopyButton text={d.sourceSnippet} what="Snippet" label="Copy snippet" />}
      {sample.length > 0 && (
        <>
          <h4 className="so-small so-li__section mt-3">Examples</h4>
          <ul className="so-cq-evidence-list" aria-label="Evidence examples">
            {sample.map((e) => (
              <li key={`${e.crawlPageId}|${e.property ?? ''}|${e.message}`} className="so-cq-evidence">
                <Facts rows={[['Source page', <ExternalUrl key="u" url={e.url} />], ['Error message', e.message], ['Property', dash(e.property)], ['Evidence', dash(e.evidence)]]} />
              </li>
            ))}
          </ul>
        </>
      )}
    </div>
  );
}

/** Detection (what the rule finds, and in which audit) and recommendation (what to do) are separate sections, as the backend keeps them separate. */
export function RuleDetailsTab({ d }: { d: SdIssueDetail }) {
  const i = d.issue;
  return (
    <div>
      <section aria-labelledby="sd-rule-detection">
        <h4 id="sd-rule-detection" className="so-small so-li__section">Detection rule</h4>
        <Facts
          rows={[
            ['Rule code', i.ruleCode],
            ['Rule name', i.ruleName],
            ['Rule description', d.description],
            ['Category', i.category],
            ['Severity', <SeverityBadge key="s" value={i.severity} />],
            ['Rule version', i.ruleVersion],
            ['Validator version', dash(d.validatorVersion)],
            ['Validation source', dash(d.validationSource)],
            ['Evaluated', d.evaluatedAt ? formatDateTimeLong(d.evaluatedAt) : dash(null)],
          ]}
        />
      </section>
      <section aria-labelledby="sd-rule-recommendation" className="so-li__recommendation">
        <h4 id="sd-rule-recommendation" className="so-small so-li__section">Recommended correction</h4>
        <p className="mb-0">{d.recommendation}</p>
      </section>
    </div>
  );
}

export function IssueHistoryTab({ d, auditCode }: { d: SdIssueDetail; auditCode: (id: string) => string }) {
  const history = d.history ?? [];
  if (history.length === 0) {
    return <div className="so-empty"><div className="so-empty__title">No history available</div><div className="so-text-muted">The backend returned no earlier audit runs for this rule.</div></div>;
  }
  return (
    <div className="so-table-scroll">
      <table className="so-table so-md__table" aria-label="Issue history">
        <thead>
          <tr><th scope="col">Audit Run</th><th scope="col">Evaluated</th><th scope="col">Affected Pages</th><th scope="col">Status</th></tr>
        </thead>
        <tbody>
          {history.map((h) => (
            <tr key={h.auditId}>
              <td>{auditCode(h.auditId)}</td>
              <td>{h.evaluatedAt ? formatDateTimeLong(h.evaluatedAt) : dash(null)}</td>
              <td>{formatNumber(h.affectedPages)}</td>
              <td><IssueStatusBadge value={h.status} /></td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

/** The issue's first affected pages as one array (not paged), so search and paging run on that array through the same table. */
export function AffectedPagesTab({ d, scope, params, update }: { d: SdIssueDetail; scope: string; params: URLSearchParams; update: (patch: Record<string, string | undefined>) => void }) {
  const all = d.affectedPages ?? [];
  return (
    <div>
      <MdTable<SdAffected, SdListParams>
        name="Affected pages" noun="pages" scope={scope} params={params} update={update}
        searchLabel="Search affected pages" searchPlaceholder="Search by URL or keyword..." emptyTitle="No affected pages" emptyText="No pages are affected by this issue in this audit."
        listFilters={{ search: params.get('q')?.trim() || undefined }} filters={[]}
        rowKey={(r) => `${r.crawlPageId}|${r.property ?? ''}|${r.message}`}
        load={async (p) => pageAffected(all, p)}
        columns={[
          { header: 'Page URL', cell: (r) => <ExternalUrl url={r.url} /> },
          { header: 'Property', cell: (r) => dash(r.property) },
          { header: 'Message', cell: (r) => <Clip text={r.message} max={280} /> },
          { header: 'Evidence', cell: (r) => <Clip text={r.evidence} max={280} /> },
        ]}
      />
      {d.issue.affectedPages > all.length && (
        <p className="so-text-muted so-small mt-2 mb-0">Showing the first {formatNumber(all.length)} of {formatNumber(d.issue.affectedPages)} affected pages.</p>
      )}
    </div>
  );
}

interface QuickProps {
  detail: SdIssueDetail;
  canWrite: boolean;
  statusApi: IssueStatusApi;
  fixTo: string;
}

/** The scope of the offered actions, or of the status a Reopen undoes. */
function scopeNote(status: string, ruleCode: string): string {
  switch (status) {
    case 'Open':
      return `Ignore This Run applies to this audit only. The other changes apply to ${ruleCode} for this website, including future audits, and show the same in Issue Lifecycle.`;
    case 'InReview':
    case 'Accepted':
      return `This status applies to ${ruleCode} for this website and shows the same in Issue Lifecycle.`;
    case 'Fixed':
      return 'Marked as fixed for this website; it is not verified yet. Reopen undoes it.';
    case 'IgnoredThisRun':
      return 'Ignored for this audit only. Reopen undoes it.';
    default:
      return `${ruleCode} is ignored for this website, including future audits. Reopen undoes it.`;
  }
}

/**
 * GAP-10 (D3): Mark as Fixed (a user's claim, not a verified Resolved) and Ignore This Run apply to this audit only; Ignore Rule applies to the rule for the
 * whole website. Both ignores ask for confirmation first. Create Fix Task opens the existing Fix Center; no separate task workflow exists here. Nothing
 * changes on the website.
 */
export function IssueQuickActions({ detail, canWrite, statusApi, fixTo }: QuickProps) {
  const [confirming, setConfirming] = useState<'IgnoredThisRun' | 'Ignored' | null>(null);
  const i = detail.issue;
  const busy = statusApi.busyId === i.id;
  const actions = canWrite ? statusActions(i) : [];
  const noteId = `sd-status-scope-${i.id}`;
  const ignore = async () => {
    if (!confirming) return;
    await statusApi.change(i.id, confirming);
    setConfirming(null);
  };
  return (
    <Card>
      <h3 className="so-card__title"><Wrench size={18} /> Quick Actions</h3>
      {!canWrite && <p className="so-text-muted so-small">You do not have permission to change this issue.</p>}
      <div className="so-md__quick">
        {actions.map((a) => {
          const ignoring = a === 'IgnoredThisRun' || a === 'Ignored';
          return (
            <Button key={a} variant={a === 'Fixed' ? 'primary' : 'default'} disabled={busy} aria-describedby={noteId}
              onClick={() => (a === 'IgnoredThisRun' || a === 'Ignored' ? setConfirming(a) : void statusApi.change(i.id, a))}>
              {a === 'Fixed' ? <Check size={16} /> : a === 'Open' ? <RefreshCw size={16} /> : <EyeOff size={16} />}
              {busy && !ignoring ? 'Saving…' : ACTION_LABEL[a]}
            </Button>
          );
        })}
        {canWrite && <Link to={fixTo} className="btn so-btn" title="Opens Fix Center"><ListChecks size={16} /> Create Fix Task</Link>}
      </div>
      {actions.length > 0 && <p id={noteId} className="so-text-muted so-small mt-2 mb-0">{scopeNote(i.status, i.ruleCode)}</p>}
      {confirming && <IgnoreIssueDialog ruleCode={i.ruleCode} scope={confirming} busy={busy} onConfirm={() => void ignore()} onClose={() => setConfirming(null)} />}
    </Card>
  );
}
