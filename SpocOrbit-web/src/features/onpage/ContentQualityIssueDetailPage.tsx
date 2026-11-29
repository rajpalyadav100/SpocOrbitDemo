import { useCallback, useRef, useState, type KeyboardEvent } from 'react';
import { Link, useParams, useSearchParams } from 'react-router-dom';
import { useAppSelector } from '../../app/hooks';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { Card } from '../../components/Card';
import { ArrowLeft, CircleX, Eye, Info, Lightbulb, TriangleAlert } from '../../components/icons';
import { getCrawlHistory } from '../../api/crawlApi';
import type { UserRole } from '../../types';
import type { IssueStatusChange } from './issueStatus';
import { getContentIssue, listContentIssuePages, updateContentIssueStatus } from '../../api/contentQualityApi';
import type { CqAffectedPage, CqIssueDetail, CqListParams } from '../../types/contentQuality';
import { isGuid } from '../problems/lib/problemSearch';
import { CONTENT_QUALITY_PATH, ONPAGE_PATH, formatDateTime, formatDateTimeLong, formatNumber, pagePath, withWebsite } from './lib';
import { useWebsiteData } from './hooks';
import { OnPageHeader } from './components/OnPageHeader';
import { RowActions } from './pageFacts/Controls';
import { useRequest } from './pageFacts/hooks';
import { auditLabel, pageDetailPath } from './pageFacts/lib';
import { Chip, Clip, MdTable, UrlCell } from './metadata/MdTable';
import { mdErrorMessage, severityClass } from './metadata/lib';
import { Evidence, Facts, History, QuickActions, dash } from './contentQuality/IssueDetailPanels';
import { backToIssuesPath, fixTaskPath, similarityText, spaced } from './contentQuality/lib';
import { canChangeStatus } from './linksImages/lib';

const NO_ROLES: ReadonlyArray<UserRole> = [];

// GAP-18: one notice per unified status; each applies to the rule for the whole website. GAP-34: IgnoredThisRun applies to this audit only.
const SET_NOTICE: Readonly<Record<IssueStatusChange, string>> = {
  Open: 'Rule reopened.',
  InReview: 'Rule marked in review for this website.',
  Accepted: 'Rule accepted for this website.',
  Fixed: 'Rule marked as fixed for this website. The next audit or a verification confirms it.',
  Ignored: 'Rule ignored for this website.',
  IgnoredThisRun: 'Issue ignored for this audit only.',
};

// DG-ON-006-FE: Action Detail for one content quality finding, opened from the issue, similarity and recommendation lists.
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
const SEV_ICON = { Error: CircleX, Warning: TriangleAlert, Info } as const;

type Update = (patch: Record<string, string | undefined>) => void;

/** The endpoint supports search by URL or title and paging only: no status or indexability filter, no sorting, and no CSV export. */
function AffectedPages({ websiteId, auditId, issueId, version, params, update }: { websiteId: string; auditId: string; issueId: string; version: number; params: URLSearchParams; update: Update }) {
  return (
    <MdTable<CqAffectedPage, CqListParams>
      name="Affected pages" noun="pages" scope={`${websiteId}|${auditId}|${issueId}|${version}`} params={params} update={update}
      searchLabel="Search affected pages" searchPlaceholder="Search by URL or title..." emptyTitle="No affected pages" emptyText="No pages are affected by this issue in this audit."
      listFilters={{ search: params.get('q')?.trim() || undefined }}
      filters={[]}
      rowKey={(r) => r.crawlPageId}
      load={(p) => listContentIssuePages(websiteId, auditId, issueId, p)}
      columns={[
        { header: 'Page URL', cell: (r) => <UrlCell to={pageDetailPath(r.crawlPageId, websiteId, auditId)} url={r.url} path={pagePath(r.url)} /> },
        { header: 'Title', cell: (r) => <Clip text={r.title} max={260} /> },
        { header: 'Similarity', cell: (r) => (r.similarity == null ? dash(null) : <span className="so-cq-sim">{similarityText(r.similarity)}</span>) },
        { header: 'Content Type', cell: (r) => r.pageType },
        { header: 'Word Count', cell: (r) => (r.wordCount == null ? dash(null) : formatNumber(r.wordCount)) },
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

/** Shows what the backend provides. It sends no detection criteria, thresholds or known limitations, so none are shown. */
function RuleDetails({ d }: { d: CqIssueDetail }) {
  const i = d.issue;
  return (
    <div>
      <p>{d.description}</p>
      <Facts
        rows={[
          ['Rule code', i.ruleCode],
          ['Rule name', i.ruleName],
          ['Category', i.category],
          ['Severity', <span key="s" className={severityClass(i.severity)}>{i.severity}</span>],
          ['Rule type', spaced(i.issueKind)],
          ['Rule version', d.ruleVersion],
          ['Guidance only', i.isGuidance ? 'Yes — this is guidance, not a ranking penalty' : 'No'],
        ]}
      />
      <h4 className="so-small mt-2">Recommended action</h4>
      <p className="mb-0">{d.recommendation.recommendedAction}</p>
    </div>
  );
}

interface BodyProps {
  d: CqIssueDetail;
  websiteId: string;
  auditId: string;
  params: URLSearchParams;
  update: Update;
  auditCode: (id: string) => string;
  version: number;
  busy: boolean;
  onSet: (status: IssueStatusChange) => void;
  roles: ReadonlyArray<UserRole>;
}

function Body({ d, websiteId, auditId, params, update, auditCode, version, busy, onSet, roles }: BodyProps) {
  const i = d.issue;
  const tabParam = params.get('dtab');
  const tab: DetailTab = isDetailTab(tabParam) ? tabParam : 'affected';
  const refs = useRef<Record<string, HTMLButtonElement | null>>({});
  const Icon = SEV_ICON[i.severity];

  const select = (t: DetailTab) => update({ dtab: t === 'affected' ? undefined : t, q: undefined, status: undefined, indexability: undefined, page: undefined, size: undefined });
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

  const scope = { websiteId, auditId, issueId: i.id, version };
  return (
    <div className="so-md__detail">
      <div className="so-md__detail-main">
        <Card>
          <div className="so-md__issue-head">
            <span className={`so-md__issue-icon so-md__issue-icon--${i.severity.toLowerCase()}`} aria-hidden="true"><Icon size={26} /></span>
            <div>
              <h3 className="so-md__issue-title">{i.ruleCode} — {i.ruleName}</h3>
              <p className="mb-1">{i.category} <span aria-hidden="true">•</span> <span className={severityClass(i.severity)}>{i.severity}</span></p>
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
              <button key={t.key} ref={(el) => { refs.current[t.key] = el; }} type="button" role="tab" id={`cq-dtab-${t.key}`} aria-selected={t.key === tab}
                aria-controls="cq-dtabpanel" tabIndex={t.key === tab ? 0 : -1} className="so-pf-tab" onClick={() => select(t.key)}>
                {t.label}{t.key === 'affected' ? ` (${formatNumber(i.affectedPages)})` : ''}
              </button>
            ))}
          </div>
          <div className="so-pf-tabpanel" role="tabpanel" id="cq-dtabpanel" aria-labelledby={`cq-dtab-${tab}`}>
            {tab === 'affected' && <AffectedPages key={`${auditId}|${i.id}`} websiteId={websiteId} auditId={auditId} issueId={i.id} version={version} params={params} update={update} />}
            {tab === 'evidence' && <Evidence {...scope} />}
            {tab === 'rule' && <RuleDetails d={d} />}
            {tab === 'history' && <History {...scope} auditCode={auditCode} />}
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
              ['Severity', <span key="s" className={severityClass(i.severity)}>{i.severity}</span>],
              ['Status', <Chip key="st" value={i.status} label={spaced(i.status)} />],
              ['Affected Pages', `${formatNumber(i.affectedPages)} (${i.affectedPercentage.toFixed(1)}%)`],
              ['Audit Run', <Link key="a" to={`${CONTENT_QUALITY_PATH}?websiteId=${encodeURIComponent(websiteId)}&auditId=${encodeURIComponent(auditId)}`}>{auditCode(auditId)}</Link>],
              ['Rule Version', d.ruleVersion],
            ]}
          />
        </Card>
        <Card>
          <h3 className="so-card__title"><Lightbulb size={18} /> Recommendation</h3>
          <p className="mb-1">{d.recommendation.recommendation}</p>
          <p className="so-text-muted so-small mb-0">{d.recommendation.recommendedAction}</p>
        </Card>
        <QuickActions ruleCode={i.ruleCode} status={i.status} busy={busy} onSet={onSet} canWrite={canChangeStatus(roles)} fixTo={fixTaskPath(i, websiteId, auditId)} />
      </aside>
    </div>
  );
}

export function ContentQualityIssueDetailPage() {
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

  // `version` reloads the detail and its panels after a successful status change.
  const [version, setVersion] = useState(0);
  const detail = useRequest(valid ? `${websiteId}|${auditId}|${issueId}|${version}` : null, () => getContentIssue(websiteId!, auditId!, issueId!));
  const audits = useWebsiteData(valid ? websiteId : undefined, fetchAudits);
  const runs = audits.data?.items ?? [];
  const auditCode = (id: string) => {
    const run = runs.find((r) => r.jobId.toLowerCase() === id.toLowerCase());
    return run ? auditLabel(run, runs).split(' (')[0] : id;
  };
  const back = backToIssuesPath(params);
  const d = detail.data;

  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);
  const inFlight = useRef(false);

  // The backend decides whether the change is allowed (403 when it is not); the ref blocks a second click before the re-render.
  const onSet = async (status: IssueStatusChange) => {
    if (!valid || inFlight.current) return;
    inFlight.current = true;
    setBusy(true);
    setNotice(null);
    setActionError(null);
    try {
      await updateContentIssueStatus(websiteId!, auditId!, issueId!, { status });
      setNotice(SET_NOTICE[status]);
      setVersion((v) => v + 1);
    } catch (e) {
      setActionError(mdErrorMessage(e));
    } finally {
      inFlight.current = false;
      setBusy(false);
    }
  };

  return (
    <div className="so-onpage so-crawl so-pf so-tech so-md so-cq">
      <OnPageHeader
        websiteId={websiteId}
        crumbs={[
          { label: 'Monitoring' },
          { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) },
          { label: 'Content Quality & Page Relevance', to: back },
          { label: 'Action Detail' },
        ]}
      />
      <p><Link to={back} className="so-md__back"><ArrowLeft size={16} /> Back to Content Quality Issues</Link></p>
      {!valid && <Alert variant="error">This issue link is incomplete. Return to Content Quality and open the issue again.</Alert>}
      {notice && <Alert variant="success">{notice}</Alert>}
      {actionError && <Alert variant="error">{actionError}</Alert>}
      {detail.loading && !d && <div className="so-skeleton" role="status" aria-label="Loading issue details" />}
      {detail.error && <Alert variant="error">{detail.error} <Button type="button" onClick={() => detail.reload()}>Retry</Button></Alert>}
      {d && websiteId && auditId && (
        <Body d={d} websiteId={websiteId} auditId={auditId} params={params} update={update} auditCode={auditCode} version={version} busy={busy} onSet={(s) => void onSet(s)} roles={roles} />
      )}
    </div>
  );
}
