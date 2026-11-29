import { useCallback, useRef, type KeyboardEvent, type ReactNode } from 'react';
import { Link, useParams, useSearchParams } from 'react-router-dom';
import { useAppSelector } from '../../app/hooks';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { Card } from '../../components/Card';
import { ArrowLeft, CircleX, Eye, Info, Lightbulb, TriangleAlert } from '../../components/icons';
import { getCrawlHistory } from '../../api/crawlApi';
import { getMetadataIssue, listMetadataIssuePages, updateMetadataIssueStatus } from '../../api/metadataAnalysisApi';
import type { UserRole } from '../../types';
import type { MdAffectedPage, MdIssueDetail, MdSeverity } from '../../types/metadataAnalysis';
import { isGuid } from '../problems/lib/problemSearch';
import { ONPAGE_PATH, formatDateTime, formatDateTimeLong, formatNumber, pagePath, withWebsite } from './lib';
import { useWebsiteData } from './hooks';
import { OnPageHeader } from './components/OnPageHeader';
import { RowActions } from './pageFacts/Controls';
import { useRequest } from './pageFacts/hooks';
import { auditLabel, pageDetailPath, safeHttpUrl } from './pageFacts/lib';
import { Chip, Clip, MdTable, UrlCell } from './metadata/MdTable';
import { INDEXABILITY, backToIssuesPath, fixTaskPath, kindLabel, severityClass } from './metadata/lib';
import { canChangeStatus } from './linksImages/lib';
import { QuickActions } from './linksImages/IssueDetailPanels';
import { useIssueStatus } from './linksImages/useIssueStatus';

const NO_ROLES: ReadonlyArray<UserRole> = [];

// DG-ON-005-FE: Action Detail for one metadata / heading finding, opened from the issue lists and Recommendations.
// The audit comes from the URL, so every panel shows that audit's snapshot.

const fetchAudits = (websiteId: string) => getCrawlHistory(websiteId, 1, 50);

type DetailTab = 'affected' | 'evidence' | 'rule' | 'history';
const DETAIL_TABS: ReadonlyArray<{ key: DetailTab; label: string }> = [
  { key: 'affected', label: 'Affected Pages' },
  { key: 'evidence', label: 'Example & Evidence' },
  { key: 'rule', label: 'Rule Details' },
  { key: 'history', label: 'History' },
];
const isDetailTab = (v: string | null): v is DetailTab => DETAIL_TABS.some((t) => t.key === v);
const opts = (values: ReadonlyArray<string>) => values.map((v) => ({ value: v, label: v }));

const dash = (v: ReactNode) => (v === null || v === undefined || v === '' ? <span className="so-text-muted" aria-label="Not available">—</span> : v);

const SEV_ICON = { Error: CircleX, Warning: TriangleAlert, Info } as const;

function Facts({ rows }: { rows: Array<[string, ReactNode]> }) {
  return (
    <dl className="so-crawl__dl so-md__facts">
      {rows.map(([label, value]) => <div key={label}><dt>{label}</dt><dd className="so-pf__dd">{value}</dd></div>)}
    </dl>
  );
}

const Sev = ({ value }: { value: MdSeverity }) => <span className={severityClass(value)}>{value}</span>;

/** An extracted value, or a "Missing" marker when the backend sent none. */
const valueOrMissing = (v: string | null | undefined): ReactNode =>
  v ? v : <span className="so-md-chip so-md-chip--missing">Missing</span>;

/** The endpoint supports search by URL/evidence and an indexability filter; it has no status filter, sorting or export. */
function AffectedPages({ websiteId, auditId, issueId, params, update }: { websiteId: string; auditId: string; issueId: string; params: URLSearchParams; update: (p: Record<string, string | undefined>) => void }) {
  const indexability = INDEXABILITY.find((i) => i === params.get('indexability'));
  return (
    <MdTable<MdAffectedPage>
      name="Affected pages" noun="pages" scope={`${websiteId}|${auditId}|${issueId}`} params={params} update={update}
      searchLabel="Search affected pages" searchPlaceholder="Search by URL..." emptyTitle="No affected pages" emptyText="No pages are affected by this issue in this audit."
      listFilters={{ search: params.get('q')?.trim() || undefined, indexability }}
      filters={[{ param: 'indexability', label: 'Indexability', options: opts(INDEXABILITY) }]}
      rowKey={(r) => r.crawlPageId}
      load={(p) => listMetadataIssuePages(websiteId, auditId, issueId, p)}
      columns={[
        { header: 'Page URL', cell: (r) => <UrlCell to={pageDetailPath(r.crawlPageId, websiteId, auditId)} url={r.url} path={pagePath(r.url)} /> },
        { header: 'Title', cell: (r) => <Clip text={r.title} max={260} /> },
        { header: 'Indexability', cell: (r) => <Chip value={r.indexability} /> },
        { header: 'Word Count', cell: (r) => (r.wordCount === null ? dash(null) : formatNumber(r.wordCount)) },
        { header: 'Last Crawled', cell: (r) => formatDateTime(r.lastCrawledAt) },
        { header: 'Evidence', cell: (r) => <Clip text={r.evidence} max={260} /> },
        {
          header: 'Actions',
          cell: (r) => {
            const to = pageDetailPath(r.crawlPageId, websiteId, auditId);
            return (
              <span className="so-pf__actions">
                <Link to={to} className="so-pf__icon-link" aria-label={`View details for ${pagePath(r.url)}`}><Eye size={16} /></Link>
                <RowActions detailTo={to} pageUrl={r.url} label={pagePath(r.url)} />
              </span>
            );
          },
        },
      ]}
    />
  );
}

function Evidence({ d }: { d: MdIssueDetail }) {
  const e = d.example;
  if (!e) return <div className="so-empty"><div className="so-empty__title">No example available</div><div className="so-text-muted">This issue has no affected page in this audit.</div></div>;
  const href = safeHttpUrl(e.url);
  return (
    <Facts
      rows={[
        ['Example page URL', href ? <a href={href} target="_blank" rel="noopener noreferrer">{e.url}</a> : e.url],
        ['Extracted title', dash(e.title)],
        ['Extracted value', valueOrMissing(e.actual)],
        ['Expected', dash(e.expected)],
        ['Evidence', dash(e.evidence)],
      ]}
    />
  );
}

function RuleDetails({ d }: { d: MdIssueDetail }) {
  const i = d.issue;
  return (
    <div>
      <p>{d.description}</p>
      <Facts
        rows={[
          ['Rule code', i.ruleCode],
          ['Issue type', `${i.issueType} — ${kindLabel(i.issueKind)}`],
          ['Category', i.category],
          ['Rule version', d.ruleVersion],
          ['Guidance only', i.isGuidance ? 'Yes — this is guidance, not a ranking penalty' : 'No'],
        ]}
      />
      <h4 className="so-small mt-2">Recommended action</h4>
      <p className="mb-0">{d.recommendation.recommendedAction}</p>
    </div>
  );
}

function History({ d, label }: { d: MdIssueDetail; label: (auditId: string) => string }) {
  if (d.history.length === 0) return <div className="so-empty"><div className="so-empty__title">No history yet</div><div className="so-text-muted">This rule has not been evaluated in earlier audits.</div></div>;
  return (
    <div className="so-table-scroll">
      <table className="so-table so-md__table" aria-label="Issue history">
        <thead><tr><th scope="col">Audit Run</th><th scope="col">Evaluated</th><th scope="col">Status</th><th scope="col">Affected Pages</th></tr></thead>
        <tbody>
          {d.history.map((h) => (
            <tr key={h.auditId}><td>{label(h.auditId)}</td><td>{formatDateTime(h.evaluatedAt)}</td><td><Chip value={h.status} /></td><td>{formatNumber(h.affectedPages)}</td></tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

function Body({ d, websiteId, auditId, params, update, auditCode, roles, onStatusChanged }: {
  d: MdIssueDetail; websiteId: string; auditId: string; params: URLSearchParams; update: (p: Record<string, string | undefined>) => void;
  auditCode: (id: string) => string; roles: ReadonlyArray<UserRole>; onStatusChanged: () => void;
}) {
  const i = d.issue;
  // GAP-24: the shared GAP-18 status actions (unified status for the rule across the website, or Ignore This Run for this audit); the detail reloads after.
  const statusApi = useIssueStatus(websiteId, auditId, onStatusChanged, updateMetadataIssueStatus);
  const tabParam = params.get('dtab');
  const tab: DetailTab = isDetailTab(tabParam) ? tabParam : 'affected';
  const refs = useRef<Record<string, HTMLButtonElement | null>>({});
  const Icon = SEV_ICON[i.severity];

  const select = (t: DetailTab) => update({ dtab: t === 'affected' ? undefined : t, q: undefined, indexability: undefined, page: undefined, size: undefined });
  const onKeyDown = (e: KeyboardEvent) => {
    const n = DETAIL_TABS.findIndex((t) => t.key === tab);
    let next = -1;
    if (e.key === 'ArrowRight') next = (n + 1) % DETAIL_TABS.length;
    else if (e.key === 'ArrowLeft') next = (n - 1 + DETAIL_TABS.length) % DETAIL_TABS.length;
    else if (e.key === 'Home') next = 0;
    else if (e.key === 'End') next = DETAIL_TABS.length - 1;
    if (next < 0) return;
    e.preventDefault();
    select(DETAIL_TABS[next].key);
    refs.current[DETAIL_TABS[next].key]?.focus();
  };

  const example = d.example;
  const rec = d.recommendation;
  return (
    <div className="so-md__detail">
      <div className="so-md__detail-main">
        <Card>
          <div className="so-md__issue-head">
            <span className={`so-md__issue-icon so-md__issue-icon--${i.severity.toLowerCase()}`} aria-hidden="true"><Icon size={26} /></span>
            <div>
              <h3 className="so-md__issue-title">{i.ruleCode} — {i.ruleName}</h3>
              <p className="mb-1">{i.category} <span aria-hidden="true">•</span> <Sev value={i.severity} /></p>
            </div>
          </div>
          <p>{d.description}</p>
          <ul className="so-md__kpis" aria-label="Issue statistics">
            <li><span className="so-md__kpi-value">{formatNumber(i.affectedPages)}</span><span className="so-md__kpi-label">Affected Pages</span></li>
            <li><span className="so-md__kpi-value">{i.affectedPercentage.toFixed(1)}%</span><span className="so-md__kpi-label">of analyzed pages</span></li>
            <li><span className="so-md__kpi-value so-md__kpi-value--date">{formatDateTimeLong(i.firstDetectedAt)}</span><span className="so-md__kpi-label">First Detected</span></li>
            <li><span className="so-md__kpi-value so-md__kpi-value--date">{formatDateTimeLong(i.lastDetectedAt)}</span><span className="so-md__kpi-label">Last Detected</span></li>
          </ul>
        </Card>

        <div className="so-pf-tabs-card">
          <div className="so-pf-tabs" role="tablist" aria-label="Issue details" onKeyDown={onKeyDown}>
            {DETAIL_TABS.map((t) => (
              <button key={t.key} ref={(el) => { refs.current[t.key] = el; }} type="button" role="tab" id={`md-dtab-${t.key}`} aria-selected={t.key === tab}
                aria-controls="md-dtabpanel" tabIndex={t.key === tab ? 0 : -1} className="so-pf-tab" onClick={() => select(t.key)}>
                {t.label}{t.key === 'affected' ? ` (${formatNumber(i.affectedPages)})` : ''}
              </button>
            ))}
          </div>
          <div className="so-pf-tabpanel" role="tabpanel" id="md-dtabpanel" aria-labelledby={`md-dtab-${tab}`}>
            {tab === 'affected' && <AffectedPages key={`${auditId}|${i.id}`} websiteId={websiteId} auditId={auditId} issueId={i.id} params={params} update={update} />}
            {tab === 'evidence' && <Evidence d={d} />}
            {tab === 'rule' && <RuleDetails d={d} />}
            {tab === 'history' && <History d={d} label={auditCode} />}
          </div>
        </div>
      </div>

      <aside className="so-md__detail-side" aria-label="Issue summary">
        <Card>
          <h3 className="so-card__title">Issue Summary</h3>
          <Facts
            rows={[
              ['Rule Code', i.ruleCode],
              ['Rule Name', i.ruleName],
              ['Category', i.category],
              ['Severity', <Sev key="s" value={i.severity} />],
              ['Affected Pages', `${formatNumber(i.affectedPages)} (${i.affectedPercentage.toFixed(1)}%)`],
              ['Audit Run', <Link key="a" to={`${ONPAGE_PATH}/metadata-headings?websiteId=${encodeURIComponent(websiteId)}&auditId=${encodeURIComponent(auditId)}`}>{auditCode(auditId)}</Link>],
              ['Rule Version', d.ruleVersion],
            ]}
          />
        </Card>
        {example && (
          <Card>
            <h3 className="so-card__title">Example (Page with Issue)</h3>
            <Facts rows={[['Page URL', dash(example.url)], ['Title', dash(example.title)], ['Value', valueOrMissing(example.actual)]]} />
          </Card>
        )}
        <Card>
          <h3 className="so-card__title"><Lightbulb size={18} /> Recommendation</h3>
          <p className="mb-1">{rec.recommendation}</p>
          {rec.lengthGuidance && <p className="so-text-muted so-small mb-0">{rec.lengthGuidance}</p>}
        </Card>
        {statusApi.message && <Alert variant={statusApi.message.kind === 'success' ? 'success' : 'error'}>{statusApi.message.text}</Alert>}
        <QuickActions issue={i} canWrite={canChangeStatus(roles)} busy={statusApi.busyId === i.id} onStatus={(s) => void statusApi.change(i.id, s)}
          fixTo={fixTaskPath(i, websiteId, auditId)} />
      </aside>
    </div>
  );
}

export function MetadataIssueDetailPage() {
  const { issueId } = useParams();
  const [params, setParams] = useSearchParams();
  const roles = useAppSelector((s) => s.auth.user?.roles) ?? NO_ROLES;
  const websiteId = params.get('websiteId') ?? undefined;
  const auditId = params.get('auditId') ?? undefined;
  const valid = !!issueId && isGuid(issueId) && !!auditId && isGuid(auditId) && isGuid(websiteId);

  const update = useCallback(
    (patch: Record<string, string | undefined>) =>
      setParams((prev) => {
        const next = new URLSearchParams(prev);
        for (const [k, v] of Object.entries(patch)) {
          if (v === undefined) next.delete(k);
          else next.set(k, v);
        }
        return next;
      }),
    [setParams],
  );

  const detail = useRequest(valid ? `${websiteId}|${auditId}|${issueId}` : null, () => getMetadataIssue(websiteId!, auditId!, issueId!));
  const audits = useWebsiteData(valid ? websiteId : undefined, fetchAudits);
  const runs = audits.data?.items ?? [];
  const auditCode = (id: string) => {
    const run = runs.find((r) => r.jobId.toLowerCase() === id.toLowerCase());
    return run ? auditLabel(run, runs).split(' (')[0] : id;
  };
  const back = backToIssuesPath(params);
  const d = detail.data;
  const reload = detail.reload;
  const onStatusChanged = useCallback(() => reload(true), [reload]);

  return (
    <div className="so-onpage so-crawl so-pf so-tech so-md">
      <OnPageHeader
        websiteId={websiteId}
        crumbs={[
          { label: 'Monitoring' },
          { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) },
          { label: 'Metadata & Heading Analysis', to: back },
          { label: 'Action Detail' },
        ]}
      />
      <p><Link to={back} className="so-md__back"><ArrowLeft size={16} /> Back to Metadata Issues</Link></p>
      {!valid && <Alert variant="error">This issue link is incomplete. Return to Metadata &amp; Heading Analysis and open the issue again.</Alert>}
      {detail.loading && !d && <div className="so-skeleton" role="status" aria-label="Loading issue details" />}
      {detail.error && <Alert variant="error">{detail.error} <Button type="button" onClick={() => detail.reload()}>Retry</Button></Alert>}
      {d && websiteId && auditId && <Body d={d} websiteId={websiteId} auditId={auditId} params={params} update={update} auditCode={auditCode} roles={roles} onStatusChanged={onStatusChanged} />}
    </div>
  );
}
